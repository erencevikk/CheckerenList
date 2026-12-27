using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CheckerenList.Core;
using CheckerenList.Sim;

namespace CheckerenList.App;

public partial class MainWindow
{
    private AtcAudioService? atcAudio;
    private KneeboardServer? kneeboard;
    // Local co-pilot link: the same state/command API as the kneeboard, bound to 127.0.0.1 only, for a program on this
    // computer that flies the aircraft (e.g. Flightdeck One) to answer the checklist. Its port and key are written to
    // %LOCALAPPDATA%\CheckerenList\copilot-link.json (this user's own folder) and the file is removed on exit.
    private KneeboardServer? copilotLink;
    private static string CopilotLinkFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CheckerenList", "copilot-link.json");
    private volatile string latestKneeboardJson = "{}";

    private SimBriefPlan? simBriefPlan;
    private string simBriefStatus = "";
    private bool simBriefFetching;
    private string lastAutoFetchedSession = "";
    private DateTimeOffset lastSimBriefFetchUtc;

    private PmdgBroadcastReport pmdgReport = new(PmdgBroadcastState.NotApplicable, "", [], []);
    private string pmdgCheckedKey = "";
    private DateTimeOffset lastPmdgCheckUtc;
    private Task? pmdgCheck;
    private string pmdgEnabledNotice = "";
    private DateTimeOffset pmdgEnabledUntil;

    private readonly AutoTurnaroundDetector autoTurnaround = new();
    private string autoTurnaroundNotice = "";
    private DateTimeOffset autoTurnaroundUntil;
    private string efbNotice = "";

    private void InitExtensions()
    {
        // Import SimBrief ID from PilotPing once if user hasn't typed one yet (never in isolated test runs).
        if (!options.Isolated && string.IsNullOrWhiteSpace(Settings.SimBriefId) &&
            SimBriefClient.TryReadPilotPingId() is { Length: > 0 } importedId)
        {
            Settings.SimBriefId = importedId;
            store.Save();
        }

        atcAudio = new AtcAudioService(() => Settings);
        kneeboard = new KneeboardServer(() => latestKneeboardJson, (action, id, ct) =>
            Dispatcher.InvokeAsync(() => ExecuteKneeboardCommand(action, id), DispatcherPriority.Normal, ct).Task);

        KneeboardButton.Click += (_, _) => OpenKneeboardDialog();
        SimBriefRefresh.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(Settings.SimBriefId)) OpenSimBriefDialog();
            else _ = RefreshSimBriefAsync(manual: true);
        };
        SimBriefConfig.Click += (_, _) => OpenSimBriefDialog();
        SimBriefDismiss.Click += (_, _) =>
        {
            Settings.SimBriefPromptDismissed = true;
            store.Save();
            rendering = true;
        };
        PmdgEnableAuto.Click += (_, _) => EnablePmdgBroadcastFromUi(pmdgReport.MissingFiles);
        PmdgOpenIni.Click += (_, _) =>
        {
            if (pmdgReport.MissingFiles.FirstOrDefault() is { } file && File.Exists(file))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"") { UseShellExecute = true });
        };

        InitLogbook();

        if (!options.Isolated && options.Screenshot is null && Settings.KneeboardEnabled)
            StartKneeboardWithFallback();

        if (!options.Isolated && options.Screenshot is null)
            StartCopilotLink();

        if (!options.Isolated && options.Screenshot is null && Settings.AutoFetchSimBrief && !string.IsNullOrWhiteSpace(Settings.SimBriefId))
            _ = RefreshSimBriefAsync(manual: false);
    }

    private bool efbStartupOfferShown;
    private EfbOfferWindow? efbOffer;

    private bool CanShowStartupDialogs => !options.Isolated && options.Screenshot is null && !options.FromMsfs;

    private static bool IsMsfs2024Running()
    {
        try
        {
            var processes = Process.GetProcessesByName("FlightSimulator2024");
            try { return processes.Length > 0; }
            finally { foreach (var process in processes) process.Dispose(); }
        }
        catch { return true; } // cannot read the process list: do not write into Community while unsure
    }

    /// <summary>
    /// Silently updates an already installed EFB app package when MSFS 2024 is closed (started by MSFS or the
    /// startup offer is off). A newer installed version is never downgraded.
    /// </summary>
    private void SyncEfbPackageSilently()
    {
        if (IsMsfs2024Running()) { Log.Write("EFB app update skipped: MSFS 2024 is running"); return; }
        string? community = MsfsEfb.FindCommunityFolder(overridePath: Settings.EfbCommunityFolder);
        string? bundled = MsfsEfb.FindBundledPackageDir();
        if (community is null || bundled is null) return;
        string? installed = MsfsEfb.InstalledVersion(community);
        string? bundledVersion = MsfsEfb.ReadPackageVersion(bundled);
        if (installed is null || bundledVersion is null) return;
        bool incomplete = !MsfsEfb.IsPackageComplete(community);
        if (!incomplete && MsfsEfb.CompareVersions(bundledVersion, installed) <= 0) return;
        var result = MsfsEfb.Install(bundled, community);
        if (!result.Ok) Log.Write("EFB app update: " + result.Error);
    }

    /// <summary>
    /// Startup offer for the MSFS 2024 EFB app (like PilotPing's in-game package offer): when the MSFS 2024
    /// Community folder is found and checkerenlist-efb is missing or outdated, offer to install/update it.
    /// No dialog when MSFS 2024 is not installed or the user chose "Don't ask again".
    /// </summary>
    private void TryShowEfbStartupOffer()
    {
        if (efbStartupOfferShown || !CanShowStartupDialogs || closed || !IsLoaded) return;
        if (Settings.EfbStartupPromptDisabled) { SyncEfbPackageSilently(); return; }
        string? bundled = MsfsEfb.FindBundledPackageDir();
        string? bundledVersion = bundled is null ? null : MsfsEfb.ReadPackageVersion(bundled);
        string? community = MsfsEfb.FindCommunityFolder(overridePath: Settings.EfbCommunityFolder);
        if (bundled is null || bundledVersion is null || community is null) return; // no MSFS 2024 Community: do not nag
        if (!MsfsEfb.NeedsInstallOrUpdate(community, bundled)) return;
        string? installed = MsfsEfb.IsPackageComplete(community) ? MsfsEfb.InstalledVersion(community) : null;
        efbStartupOfferShown = true;
        card?.Close();
        var dialog = new EfbOfferWindow(this, Settings.Language, bundledVersion, installed, community, Settings.EfbCommunityFolder,
            dir => InstallEfbPackage(bundled, dir),
            manual =>
            {
                Settings.EfbCommunityFolder = manual;
                store.Save();
                efbNotice = "";
            },
            () =>
            {
                Settings.EfbStartupPromptDisabled = true;
                store.Save();
                efbNotice = "";
            });
        efbOffer = dialog;
        dialog.Closed += (_, _) => { if (ReferenceEquals(efbOffer, dialog)) efbOffer = null; };
        dialog.ShowDialog();
        if (!closed)
        {
            rendering = true;
            if (ReferenceEquals(Tabs.SelectedItem, TabSettings)) BuildSettings();
        }
    }

    /// <summary>Copies the EFB package first; only on success turns on the local checklist server and saves.</summary>
    private (bool Ok, string Error, string ServerError) InstallEfbPackage(string bundledDir, string communityDir)
    {
        var result = MsfsEfb.Install(bundledDir, communityDir);
        if (!result.Ok) return (false, result.Error, "");
        Settings.KneeboardEnabled = true;
        if (kneeboard?.Running != true) StartKneeboardWithFallback();
        store.Save();
        string serverError = kneeboard?.Running == true ? "" : (kneeboard?.LastError ?? "");
        return (true, "", serverError);
    }

    private void InstallEfbFromUi(string bundledDir)
    {
        string? community = MsfsEfb.FindCommunityFolder(overridePath: Settings.EfbCommunityFolder);
        if (community is null)
        {
            efbNotice = L("MSFS 2024 Community klasörü bulunamadı. MSFS 2024'ü bir kez açıp kapatınca burada görünür.",
                "MSFS 2024 Community folder not found. Open MSFS 2024 once and it will show up here.");
        }
        else
        {
            var result = InstallEfbPackage(bundledDir, community);
            if (!result.Ok)
                efbNotice = LF("EFB uygulaması kurulamadı: {0}", "Could not install the EFB app: {0}", result.Error);
            else if (result.ServerError.Length > 0)
                efbNotice = L("Mobil Checklist sunucusu başlatılamadı: ", "Could not start Mobile Checklist server: ") + result.ServerError;
            else
                efbNotice = L("✓ EFB uygulaması kuruldu. MSFS açıksa yeniden başlat; uçak içi EFB'de CheckerenList'i seç.",
                    "✓ EFB app installed. Restart MSFS if it is running, then pick CheckerenList in the in-cockpit EFB.");
        }
        rendering = true;
        BuildSettings();
    }

    /// <summary>Lets the user pick the MSFS 2024 Community folder; returns null on cancel or invalid selection.</summary>
    private string? PickEfbCommunityFolder(string? initial)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = L("Community klasörünü seç", "Choose Community folder")
        };
        if (!string.IsNullOrWhiteSpace(initial) && Directory.Exists(initial)) dialog.InitialDirectory = initial;
        if (dialog.ShowDialog(this) != true) return null;
        if (MsfsEfb.IsUsableCommunityFolder(dialog.FolderName)) return Path.GetFullPath(dialog.FolderName);
        efbNotice = L("Seçilen klasörün adı Community olmalı.", "The selected folder must be named Community.");
        return null;
    }

    /// <summary>Demo mode for screenshots only (--data-dir --tab efb-offer-demo); never used in normal runs.</summary>
    private void ShowEfbOfferDemo()
    {
        string? bundle = MsfsEfb.FindBundledPackageDir();
        string version = (bundle is null ? null : MsfsEfb.ReadPackageVersion(bundle)) ?? "0.0.0";
        var dialog = new EfbOfferWindow(this, Settings.Language, version, null, @"C:\MSFS2024\Packages\Community", "",
            _ => (true, "", ""), _ => { }, () => { });
        efbOffer = dialog;
        dialog.Closed += (_, _) => { if (ReferenceEquals(efbOffer, dialog)) efbOffer = null; };
        dialog.Show();
    }

    private void NotifySimBriefTurnaround()
    {
        lastSimBriefFetchUtc = default;
    }

    private void StartCopilotLink()
    {
        copilotLink = new KneeboardServer(() => latestKneeboardJson, (action, id, ct) =>
            Dispatcher.InvokeAsync(() => ExecuteKneeboardCommand(action, id), DispatcherPriority.Normal, ct).Task,
            allowEfbClients: false);
        if (!copilotLink.Start(0, IPAddress.Loopback)) { Log.Write("copilot link: " + copilotLink.LastError); return; }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CopilotLinkFile)!);
            File.WriteAllText(CopilotLinkFile, JsonSerializer.Serialize(new
            {
                port = copilotLink.Port,
                key = copilotLink.Token,
                pid = Environment.ProcessId
            }));
            latestKneeboardJson = BuildKneeboardSnapshotJson();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("copilot link file: " + e.Message); }
    }

    private void StopCopilotLink()
    {
        copilotLink?.Stop();
        copilotLink = null;
        try { if (File.Exists(CopilotLinkFile)) File.Delete(CopilotLinkFile); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void StartKneeboardWithFallback()
    {
        if (kneeboard is null) return;
        var address = IPAddress.TryParse(KneeboardServer.BestLanIp(), out var lan) ? lan : IPAddress.Loopback;
        if (!kneeboard.Start(Settings.KneeboardPort, address))
            kneeboard.Start(0, address); // bind a free port if the preferred port is occupied
    }

    private void TickExtensions(DateTimeOffset now)
    {
        // 1. Incoming ATC audio auto-hold / auto-resume
        bool atcActive = Settings.AtcListen != AtcListenMode.Off && atcAudio?.Active == true;
        bool autoResume = Settings.AtcListen == AtcListenMode.AutoResume;
        session.SetAtcTalking(Settings.AtcListen != AtcListenMode.Off && atcAudio?.HeardWithin(AtcQuiet) == true, autoResume);
        if (atcActive != session.AtcAudioActive)
        {
            session.SetAtcAudio(atcActive, autoResume);
            if (VoiceBlockedByAtc) voice.Stop();
            rendering = true;
        }

        // 2. Auto-refresh SimBrief on startup, new simulator session, turnaround, and every 10 minutes
        if (!options.Isolated && options.Screenshot is null &&
            SimBriefClient.ShouldAutoRefresh(
                Settings.AutoFetchSimBrief, Settings.SimBriefId, simBriefFetching,
                now, lastSimBriefFetchUtc, latest.Connected, latest.Replay, latest.Session, lastAutoFetchedSession))
        {
            if (latest.Connected && !latest.Replay && latest.Session.Length > 0)
                lastAutoFetchedSession = latest.Session;
            _ = RefreshSimBriefAsync(manual: false);
        }

        // 3. Cached read-only PMDG Options.ini check (every 12s or when profile/aircraft changes)
        string pmdgKey = $"{session.Profile?.Id}|{latest.Sim}|{latest.Aircraft.Path}";
        if (pmdgKey != pmdgCheckedKey && pmdgReport.State != PmdgBroadcastState.NotApplicable)
            pmdgReport = new(PmdgBroadcastState.NotApplicable, "", [], []);
        if (pmdgCheck?.IsCompleted != false &&
            (pmdgKey != pmdgCheckedKey || (session.Profile?.Id is "pmdg-737" or "pmdg-777" && now - lastPmdgCheckUtc > TimeSpan.FromSeconds(12))))
        {
            pmdgCheckedKey = pmdgKey;
            lastPmdgCheckUtc = now;
            pmdgCheck = RefreshPmdgReport(pmdgKey, session.Profile?.Id, latest.Sim, latest.Aircraft.Path);
        }

        // 4. Flight journal & high-rate landing analysis
        TickLogbook(now);
    }

    private async Task RefreshPmdgReport(string key, string? profile, SimKind sim, string aircraftPath)
    {
        try
        {
            var next = await Task.Run(() => PmdgOptionsCheck.Inspect(profile, sim, aircraftPath));
            if (closed || key != $"{session.Profile?.Id}|{latest.Sim}|{latest.Aircraft.Path}") return;
            pmdgReport = next;
            rendering = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write("PMDG broadcast check", e);
        }
    }

    private void ResetAutoTurnaround()
    {
        autoTurnaround.Reset();
        autoTurnaroundNotice = "";
    }

    private readonly TenThousandFlow tenThousandFlow = new();
    private DateTimeOffset tenThousandUntil;
    private readonly PendingAdvisory tenThousandAdvisory = new();

    private string? ExtensionStatusNote(DateTimeOffset now) =>
        journalWriteFailed ? JournalWriteWarning : now < autoTurnaroundUntil ? autoTurnaroundNotice
            : now < tenThousandUntil ? L("10.000 ft akışı", "Ten thousand flow") : null;

    /// <summary>Silence after which ATC counts as finished for anything but an open checklist.</summary>
    private static readonly TimeSpan AtcQuiet = TimeSpan.FromSeconds(8);
    private Task<SpeechPlayback>? tenThousandSpeech;

    private void TickTenThousandFlow(DateTimeOffset now)
    {
        var crossing = tenThousandFlow.Observe(latest, now);
        if (Settings.ObserveAutomaticTiming || !Settings.TenThousandFlowEnabled || latest.Read(Sig.OnGround, now) is > 0.5)
        {
            if (tenThousandAdvisory.Pending) Log.Flight("ten thousand flow: cancelled (on ground or switched off)");
            tenThousandAdvisory.Cancel();
            tenThousandSpeech = null;
            tenThousandUntil = default;
            return;
        }
        if (crossing != TenThousandCrossing.None)
        {
            tenThousandUntil = now.AddSeconds(35);
            tenThousandAdvisory.Arm(now);
            Log.Flight($"ten thousand flow: {crossing}");
            rendering = true;
        }
        if (tenThousandSpeech is { IsCompleted: true } said)
        {
            tenThousandSpeech = null;
            if (said.Result == SpeechPlayback.Interrupted)
            {
                Log.Flight("ten thousand flow: cut off; it is said again");
                tenThousandAdvisory.Arm(now);
            }
        }
        if (!tenThousandAdvisory.Pending) return;
        // It does not wait for the frequency: the crossing is now, ATC talking or not.
        string? blocker =
            !latest.Usable(now) || latest.SimRate != 1 || latest.Read(Sig.OnGround, now) is not <= 0.5 ? "no usable telemetry"
            : session.Engine.Active ? "checklist open"
            : speech.Busy ? "copilot speaking"
            : session.RadioPttHeld || PushDown() ? "push to talk held"
            : null;
        switch (tenThousandAdvisory.Tick(now, blocker))
        {
            case AdvisoryStep.Say:
                Log.Flight("ten thousand flow: announced" +
                    (tenThousandAdvisory.LastBlocker is { Length: > 0 } held ? $" after waiting ({held})" : ""));
                tenThousandSpeech = speech.SayTracked(TenThousandFlow.Announcement);
                break;
            case AdvisoryStep.Expired:
                Log.Flight($"ten thousand flow: not announced, gave up ({tenThousandAdvisory.LastBlocker})");
                break;
        }
    }

    private string? CurrentGroundAirportIcao()
    {
        if (bannerFlight?.Header.Arrival is { Length: 4 } arr) return arr;
        if (latest.Read(Sig.Latitude) is { } lat && latest.Read(Sig.Longitude) is { } lon &&
            (Math.Abs(lat) > 0.001 || Math.Abs(lon) > 0.001))
        {
            var near = latest.LandingRunways
                .Where(r => LandingAnalysis.DistanceNm(lat, lon, r.Latitude, r.Longitude) < 3.5)
                .Select(r => r.Airport)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(2)
                .ToArray();
            if (near.Length == 1) return near[0];
        }
        return null;
    }

    private void PostTickExtensions(DateTimeOffset now)
    {
        var reason = autoTurnaround.Observe(
            Settings.AutoTurnaround && !Settings.ObserveAutomaticTiming,
            session.Scheduler.Arrived,
            session.Phase.Phase,
            session.Engine.Active,
            session.RadioPttHeld || session.AtcAudioActive,
            session.PendingOffers,
            latest,
            simBriefPlan,
            CurrentGroundAirportIcao(),
            now);
        if (reason == TurnaroundReason.None) return;
        if (!session.StartNewLeg(preserveSeenOff: true, autoReason: reason.ToString())) return;

        notices.Clear();
        flightStore.Clear(replay is not null);
        heard = "";
        unsureUntil = default;
        NotifyLogbookNewLeg();
        if (reason != TurnaroundReason.SimBriefNewLeg)
            NotifySimBriefTurnaround();

        string desc = AutoTurnaroundDetector.Describe(reason, Settings.Language);
        autoTurnaroundNotice = LF("↻ Yeni bacak otomatik algılandı ({0})", "↻ New leg auto-detected ({0})", desc);
        autoTurnaroundUntil = now.AddSeconds(25);
        session.Tick(latest, now);
        rendering = true;
    }

    private string? ExtensionHoldingText()
    {
        if (!session.HeldByAtc) return null;
        string client = atcAudio?.ActiveClient is { Length: > 0 } c ? $" ({c})" : "";
        return session.AtcAudioActive && Settings.AtcListen == AtcListenMode.AutoResume
            ? LF("ATC dinleniyor{0} — konuşma bitince kendiliğinden devam edecek.",
                "Listening to ATC{0} — will resume automatically.", client)
            : LF("ATC konuştuğu için beklemeye alındı{0}. Devam et de veya düğmeye bas.",
                "Held for ATC{0}. Say Resume or press the button.", client);
    }

    private (string Text, bool Warn)? CurrentSimBriefHint() =>
        simBriefPlan?.ItemHint(session.Engine.Current?.Item, latest, session.Phase.Phase, Settings.Language);

    private void RenderExtensions()
    {
        KneeboardButton.Content = kneeboard?.Running == true ? L("📱 Mobil Checklist ●", "📱 Mobile Checklist ●") : L("📱 Mobil Checklist", "📱 Mobile Checklist");
        KneeboardButton.ToolTip = L("Telefon veya tabletten karekodla (QR) canlı checklist ve kart ekranını aç",
            "Open live checklist & card on your phone or tablet via QR code");
        bool hasSbId = !string.IsNullOrWhiteSpace(Settings.SimBriefId);
        SimBriefRefresh.Content = !hasSbId
            ? L("Pilot ID gir", "Set Pilot ID")
            : simBriefFetching ? "…" : L("OFP Yenile", "Refresh OFP");
        SimBriefRefresh.IsEnabled = !simBriefFetching;
        SimBriefConfig.Content = L("Pilot ID", "Pilot ID");
        SimBriefConfig.Visibility = hasSbId ? Visibility.Visible : Visibility.Collapsed;
        SimBriefDismiss.Visibility = !hasSbId ? Visibility.Visible : Visibility.Collapsed;
        PmdgEnableAuto.Content = L("Otomatik Aç", "Enable Automatically");
        PmdgOpenIni.Content = L("INI dosyasını göster", "Show INI file");

        // SimBrief bar
        if (simBriefPlan is not null)
        {
            SimBriefBar.Visibility = Visibility.Visible;
            SimBriefText.Text = "✈ SimBrief · " + simBriefPlan.SummaryLine(Settings.Language);
        }
        else if (simBriefStatus.Length > 0 && hasSbId)
        {
            SimBriefBar.Visibility = Visibility.Visible;
            SimBriefText.Text = "✈ SimBrief · " + simBriefStatus;
        }
        else if (!hasSbId && !Settings.SimBriefPromptDismissed && !options.Isolated)
        {
            SimBriefBar.Visibility = Visibility.Visible;
            SimBriefText.Text = L(
                "✈ SimBrief OFP bağlı değil — Pilot ID veya kullanıcı adını girerek yakıt, flap, V-hızları ve TA/TL kontrolünü açabilirsin.",
                "✈ SimBrief OFP not connected — enter your Pilot ID or username to enable fuel, flap, V-speed and TA/TL checks.");
        }
        else
        {
            SimBriefBar.Visibility = Visibility.Collapsed;
        }

        // PMDG EnableDataBroadcast warning / 1-click confirmation banner
        bool livePmdgFlowing = HasLivePmdgSignals();
        if (DateTimeOffset.UtcNow < pmdgEnabledUntil && pmdgEnabledNotice.Length > 0)
        {
            PmdgBanner.Visibility = Visibility.Visible;
            PmdgBanner.BorderBrush = (Brush)FindResource("Ok");
            PmdgBannerText.Foreground = (Brush)FindResource("Ok");
            PmdgBannerText.Text = pmdgEnabledNotice;
            PmdgEnableAuto.Visibility = Visibility.Collapsed;
            PmdgOpenIni.Visibility = Visibility.Collapsed;
        }
        else if (!livePmdgFlowing && pmdgReport.State == PmdgBroadcastState.MissingBroadcast && pmdgReport.MissingFiles.Count > 0)
        {
            PmdgBanner.Visibility = Visibility.Visible;
            PmdgBanner.BorderBrush = (Brush)FindResource("Warn");
            PmdgBannerText.Foreground = (Brush)FindResource("Warn");
            PmdgEnableAuto.Visibility = Visibility.Visible;
            PmdgOpenIni.Visibility = Visibility.Visible;
            string folders = string.Join(", ", pmdgReport.MissingFiles.Select(PmdgOptionsCheck.PackageFolderName));
            PmdgBannerText.Text = L(
                $"PMDG veri yayını kapalı ({folders} → {pmdgReport.ExpectedFileName}). Tek tıkla 'Otomatik Aç' düğmesine basabilirsin (.bak yedeği alınır; sim açıksa bir kez yeniden başlatman gerekir).",
                $"PMDG data broadcast is off ({folders} → {pmdgReport.ExpectedFileName}). Click 'Enable Automatically' to add [SDK] EnableDataBroadcast=1 (.bak backup saved; restart sim if currently running).");
        }
        else
        {
            PmdgBanner.Visibility = Visibility.Collapsed;
        }

        RenderLandingBanner();

        // Publish immutable JSON snapshot for phone/tablet kneeboard clients
        if (kneeboard?.Running == true || copilotLink?.Running == true)
            latestKneeboardJson = BuildKneeboardSnapshotJson();
    }

    private string BuildKneeboardSnapshotJson()
    {
        var engine = session.Engine;
        var item = engine.Current?.Item;
        var hint = CurrentSimBriefHint();
        string radioLabel = session.RadioPttHeld ? L("Telsiz PTT", "Radio PTT")
            : session.AtcAudioActive ? "ATC" + (atcAudio?.ActiveClient is { Length: > 0 } cl ? $" ({cl})" : "") : "";

        var payload = new
        {
            connected = latest.Connected,
            simText = SimText.Text,
            phase = PhaseName(session.Phase.Phase),
            aircraft = AircraftText.Text,
            radioBusy = session.RadioPttHeld || session.AtcAudioActive,
            radioLabel,
            ofpSummary = simBriefPlan?.SummaryLine(Settings.Language) ?? "",
            landingSummary = LatestLandingSummaryLine(),
            offer = session.Offer is { } off ? LF("{0} ({1}) hazır", "{1} ready", off.TitleTr, off.Title) : "",
            ui = new
            {
                title = L("CheckerenList · Mobil Checklist", "CheckerenList · Mobile Checklist"),
                tabLive = L("Canlı Checklist", "Live Checklist"),
                tabCard = L("Checklist Kartı", "Checklist Card"),
                start = L("Başlat", "Start"),
                confirm = L("✓ Onayla / Başlat", "✓ Confirm / Start"),
                hold = L("⏸ Bekle", "⏸ Hold"),
                resume = L("▶ Devam et", "▶ Resume"),
                repeat = L("↺ Tekrarla", "↺ Repeat"),
                undo = L("↶ Geri al", "↶ Undo"),
                skip = L("» Atla", "» Skip"),
                turnaround = L("Yeni bacak (Turnaround)", "New leg (Turnaround)"),
                empty = L("Açık checklist yok — yukarıdan seç veya otomatik tetiklenmesini bekle.", "No active checklist — pick one above or wait for auto-trigger."),
                errConflict = L("Bu işlem şu anda yapılamıyor. Açık checklisti bitir veya masaüstünden değiştir.", "Action unavailable right now. Finish the open checklist or switch on desktop."),
                errCmd = L("Komut gönderilemedi. QR kodunu yeniden okut.", "Command failed. Rescan the QR code."),
                errLost = L("Masaüstü bağlantısı kesildi.", "Desktop connection lost."),
                landingPrefix = L("🛬 İniş · ", "🛬 Landing · "),
                radioFallback = L("Telsiz / ATC", "Radio / ATC"),
                vrMode = L("VR Görünümü", "VR View"),
                normalMode = L("Normal Görünüm", "Normal View"),
                vrNext = L("Sıradaki maddeler", "Up next"),
                vrHolding = L("BEKLEMEDE", "HOLDING"),
                vrIdle = L("Açık checklist yok — sesle başlat veya otomatik tetiklenmesini bekle.", "No active checklist — start by voice or wait for auto-trigger.")
            },
            listTitle = ListTitle.Text,
            challenge = ChallengeText.Text,
            response = ResponseText.Text,
            reading = ReadingText.Text,
            holding = engine.State == RunState.Holding,
            itemHint = hint?.Text ?? "",
            itemHintWarn = hint?.Warn == true,
            lists = (session.Profile?.Checklists ?? []).Select(l => new
            {
                id = l.Id,
                title = l.Title,
                current = ReferenceEquals(l, engine.Checklist) && engine.State != RunState.Stopped,
                done = session.Scheduler.CompletedIds.Contains(l.Id)
            }),
            items = engine.State == RunState.Stopped ? [] : engine.Items.Select((r, idx) => new
            {
                mark = StatusLook(r).Mark,
                challenge = r.Item.Challenge,
                answer = r.Done ? r.Answer : r.Item.Options.Count > 0 ? string.Join(" / ", r.Item.Options.Select(o => o.Response)) : r.Item.Response,
                current = engine.Active && idx == engine.Index
            }),
            card = (session.Profile?.Checklists ?? []).Select(l => new
            {
                id = l.Id,
                title = l.Title,
                items = l.Items.Select(i => new
                {
                    c = i.Challenge.TrimEnd('?'),
                    r = i.Options.Count > 0 ? string.Join(" / ", i.Options.Select(o => o.Response)) : i.Response
                })
            })
        };
        return JsonSerializer.Serialize(payload);
    }

    private bool ExecuteKneeboardCommand(string action, string? id)
    {
        if (closed || session.RadioPttHeld) return false;
        if (action == "start")
        {
            if (session.Profile?.Checklists.FirstOrDefault(c => c.Id == id) is not { } target ||
                !session.StartFromCard(target)) return false;
        }
        else OnAction(action);
        Render();
        return true;
    }

    private async Task RefreshSimBriefAsync(bool manual)
    {
        if (simBriefFetching) return;
        string id = Settings.SimBriefId.Trim();
        if (id.Length == 0)
        {
            simBriefPlan = null;
            simBriefStatus = L("Pilot ID girilmedi.", "No Pilot ID set.");
            rendering = true;
            return;
        }
        simBriefFetching = true;
        lastSimBriefFetchUtc = DateTimeOffset.UtcNow;
        if (manual || simBriefPlan is null)
            simBriefStatus = L("OFP çekiliyor…", "Fetching OFP…");
        rendering = true;
        try
        {
            string prevKey = $"{simBriefPlan?.RequestId}|{simBriefPlan?.GeneratedUtc:O}";
            var fetched = await SimBriefClient.FetchAsync(id, lifetime.Token);
            string nextKey = $"{fetched.RequestId}|{fetched.GeneratedUtc:O}";
            simBriefPlan = fetched;
            simBriefStatus = L("OFP yüklendi: ", "OFP loaded: ") + simBriefPlan.SummaryLine(Settings.Language);
            if (manual || prevKey != nextKey)
                Log.Flight($"simbrief loaded: {simBriefPlan.Callsign} {simBriefPlan.Origin}->{simBriefPlan.Destination} block={simBriefPlan.BlockFuelKg}kg");
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e)
        {
            if (manual) simBriefPlan = null;
            if (manual || simBriefPlan is null)
                simBriefStatus = L("SimBrief alınamadı: ", "SimBrief error: ") + e.Message;
            Log.Write("simbrief: " + e.Message);
        }
        finally
        {
            simBriefFetching = false;
            if (!closed) { rendering = true; if (ReferenceEquals(Tabs.SelectedItem, TabSettings)) BuildSettings(); }
        }
    }

    private FrameworkElement BuildSimBriefIdEditor(Action? onSaved = null)
    {
        bool syncing = false;
        string currentVal = Settings.SimBriefId;

        var inputHost = new Grid();
        var plainBox = new TextBox
        {
            Text = currentVal,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(6, 4, 6, 4),
            Visibility = Settings.HideSimBriefId ? Visibility.Collapsed : Visibility.Visible
        };
        var maskBox = new PasswordBox
        {
            PasswordChar = '•',
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(6, 4, 6, 4),
            Visibility = Settings.HideSimBriefId ? Visibility.Visible : Visibility.Collapsed
        };
        maskBox.Password = currentVal;

        plainBox.TextChanged += (_, _) =>
        {
            if (syncing) return;
            syncing = true;
            currentVal = plainBox.Text;
            maskBox.Password = currentVal;
            syncing = false;
        };
        maskBox.PasswordChanged += (_, _) =>
        {
            if (syncing) return;
            syncing = true;
            currentVal = maskBox.Password;
            plainBox.Text = currentVal;
            syncing = false;
        };
        inputHost.Children.Add(plainBox);
        inputHost.Children.Add(maskBox);

        void SaveOnly()
        {
            string trimmed = currentVal.Trim();
            if (trimmed == Settings.SimBriefId) return;
            Settings.SimBriefId = trimmed;
            if (trimmed.Length == 0) { simBriefPlan = null; simBriefStatus = ""; }
            store.Save();
            rendering = true;
        }

        void SaveAndFetch()
        {
            Settings.SimBriefId = currentVal.Trim();
            Settings.SimBriefPromptDismissed = false;
            store.Save();
            if (Settings.SimBriefId.Length == 0)
            {
                simBriefPlan = null;
                simBriefStatus = "";
                rendering = true;
            }
            else
            {
                _ = RefreshSimBriefAsync(manual: true);
            }
            onSaved?.Invoke();
        }

        plainBox.LostFocus += (_, _) => SaveOnly();
        maskBox.LostFocus += (_, _) => SaveOnly();
        plainBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) SaveAndFetch(); };
        maskBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) SaveAndFetch(); };

        var toggleVisBtn = new Button
        {
            Content = Settings.HideSimBriefId ? L("Göster", "Show") : L("Gizle", "Hide"),
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(8, 3, 8, 3),
            ToolTip = L("Yayın / ekran paylaşımında Pilot ID'yi gizler veya gösterir", "Mask or reveal Pilot ID on screen")
        };
        toggleVisBtn.Click += (_, _) =>
        {
            Settings.HideSimBriefId = !Settings.HideSimBriefId;
            store.Save();
            plainBox.Visibility = Settings.HideSimBriefId ? Visibility.Collapsed : Visibility.Visible;
            maskBox.Visibility = Settings.HideSimBriefId ? Visibility.Visible : Visibility.Collapsed;
            toggleVisBtn.Content = Settings.HideSimBriefId ? L("Göster", "Show") : L("Gizle", "Hide");
        };

        var fetchBtn = new Button
        {
            Content = L("Kaydet & OFP getir", "Save & fetch OFP"),
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(10, 3, 10, 3),
            FontWeight = FontWeights.SemiBold
        };
        fetchBtn.Click += (_, _) => SaveAndFetch();

        var clearBtn = new Button
        {
            Content = L("Sil", "Clear"),
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(8, 3, 8, 3)
        };
        clearBtn.Click += (_, _) =>
        {
            syncing = true;
            currentVal = "";
            plainBox.Text = "";
            maskBox.Password = "";
            syncing = false;
            Settings.SimBriefId = "";
            simBriefPlan = null;
            simBriefStatus = "";
            store.Save();
            rendering = true;
            onSaved?.Invoke();
        };

        var dock = new DockPanel();
        if (SimBriefClient.TryReadPilotPingId() is { Length: > 0 } ppId)
        {
            var ppBtn = new Button
            {
                Content = L("PilotPing'den al", "From PilotPing"),
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(8, 3, 8, 3)
            };
            ppBtn.Click += (_, _) =>
            {
                syncing = true;
                currentVal = ppId;
                plainBox.Text = ppId;
                maskBox.Password = ppId;
                syncing = false;
                SaveAndFetch();
            };
            DockPanel.SetDock(ppBtn, Dock.Right);
            dock.Children.Add(ppBtn);
        }
        DockPanel.SetDock(clearBtn, Dock.Right);
        DockPanel.SetDock(fetchBtn, Dock.Right);
        DockPanel.SetDock(toggleVisBtn, Dock.Right);
        dock.Children.Add(clearBtn);
        dock.Children.Add(fetchBtn);
        dock.Children.Add(toggleVisBtn);
        dock.Children.Add(inputHost);
        return dock;
    }

    private void OpenSimBriefDialog()
    {
        var win = new Window
        {
            Owner = this,
            Title = L("SimBrief OFP Bağlantısı", "SimBrief OFP Connection"),
            Width = 520,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };
        win.SetResourceReference(Control.BackgroundProperty, "Bg");
        win.SetResourceReference(Control.ForegroundProperty, "Text");

        var stack = new StackPanel { Margin = new Thickness(20) };
        stack.Children.Add(Text(L("SimBrief Pilot ID veya Kullanıcı Adı", "SimBrief Pilot ID or Username"), 17, false, FontWeights.Bold));
        stack.Children.Add(Text(L(
            "Şifre veya başka uygulama gerekmez. SimBrief > Account Settings ekranındaki rakam Pilot ID'ni (ör. 123456) veya kullanıcı adını doğrudan yazıp Enter'a basabilirsin. Yayın ve ekran görüntülerinde görünmemesi için varsayılan olarak gizlidir (••••••).",
            "No password or external app needed. Enter your numeric SimBrief Pilot ID or username and press Enter. Masked by default for stream/screenshot privacy."), 12.5, true));
        var editor = BuildSimBriefIdEditor(() => { if (Settings.SimBriefId.Length > 0) win.Close(); });
        editor.Margin = new Thickness(0, 14, 0, 8);
        stack.Children.Add(editor);

        win.Content = stack;
        win.ShowDialog();
        if (ReferenceEquals(Tabs.SelectedItem, TabSettings)) BuildSettings();
        Render();
    }

    private void OpenKneeboardDialog()
    {
        if (kneeboard is null) return;
        if (!kneeboard.Running)
        {
            Settings.KneeboardEnabled = true;
            StartKneeboardWithFallback();
            store.Save();
            rendering = true;
            Render();
        }

        string url = kneeboard.PrimaryUrl();
        var win = new Window
        {
            Owner = this,
            Title = L("Mobil Checklist (Telefon / Tablet)", "Mobile Checklist (Phone / Tablet)"),
            Width = 440,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };
        win.SetResourceReference(Control.BackgroundProperty, "Bg");
        win.SetResourceReference(Control.ForegroundProperty, "Text");

        var stack = new StackPanel { Margin = new Thickness(20) };
        stack.Children.Add(Text(L("Telefon veya Tabletinden QR Kodu Okut", "Scan QR Code with Your Phone or Tablet"), 17, false, FontWeights.Bold));
        stack.Children.Add(Text(L(
            "Aynı ev Wi-Fi / yerel ağındaki telefon veya iPad kamerasıyla okuttuğunda canlı checklist ve kart ekranı açılır (internet gerekmez).",
            "Scan on the same Wi-Fi network to open the live checklist and card on your phone or iPad (no internet needed)."), 12.5, true));

        if (kneeboard.Running)
        {
            var qrBorder = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 14, 0, 12),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = new Image
                {
                    Source = KneeboardServer.RenderQrBitmap(url, scale: 6, quietZone: 3),
                    Width = 230,
                    Height = 230,
                    Stretch = Stretch.Uniform
                }
            };
            RenderOptions.SetBitmapScalingMode(qrBorder.Child, BitmapScalingMode.NearestNeighbor);
            stack.Children.Add(qrBorder);

            var urlBox = new TextBox { Text = url, IsReadOnly = true, FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5) };
            stack.Children.Add(urlBox);

            var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var copyBtn = new Button { Content = L("Adresi kopyala", "Copy URL"), Margin = new Thickness(0, 0, 8, 6) };
            copyBtn.Click += (_, _) => Clipboard.SetText(url);
            var openLocalBtn = new Button { Content = L("Bu bilgisayarda dene", "Preview in browser"), Margin = new Thickness(0, 0, 8, 6) };
            openLocalBtn.Click += (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            string vrUrl = kneeboard.LocalUrl(vr: true);
            var openVrBtn = new Button { Content = L("VR görünümünü aç", "Open VR view"), Margin = new Thickness(0, 0, 8, 6) };
            openVrBtn.Click += (_, _) => Process.Start(new ProcessStartInfo(vrUrl) { UseShellExecute = true });
            var stopBtn = new Button { Content = L("Sunucuyu kapat", "Stop server"), Margin = new Thickness(0, 0, 0, 6) };
            stopBtn.Click += (_, _) =>
            {
                kneeboard.Stop();
                Settings.KneeboardEnabled = false;
                store.Save();
                rendering = true;
                win.Close();
            };
            actions.Children.Add(copyBtn);
            actions.Children.Add(openLocalBtn);
            actions.Children.Add(openVrBtn);
            actions.Children.Add(stopBtn);
            stack.Children.Add(actions);
        }
        else
        {
            stack.Children.Add(Text(L("Mobil Checklist sunucusu başlatılamadı: ", "Could not start Mobile Checklist server: ") + kneeboard.LastError, 13));
        }

        win.Content = stack;
        win.ShowDialog();
        if (ReferenceEquals(Tabs.SelectedItem, TabSettings)) BuildSettings();
        Render();
    }

    private void AppendExtensionSettings(
        Action<string> Header,
        Action<string, FrameworkElement> Row,
        Func<IEnumerable<(string Value, string Label)>, string, Action<string>, ComboBox> Choice,
        Func<string, bool, Action<bool>, CheckBox> Toggle)
    {
        // 1. Automatic Turnaround + Electronic Checklist + ATC Auto-Listen
        Header(L("Otomatik yeni bacak ve elektronik checklist", "Automatic new leg & electronic checklist"));
        Row(L("İkinci bacağı algıla", "Detect next leg"), Toggle(
            L("İniş ve park sonrasında yakıt alımı (+300 kg), yeni SimBrief OFP'si veya kemer/beacon/pushback başladığında 2. bacağı kendiliğinden kur",
              "After landing and parking, automatically start the next leg on refueling (+300 kg), new SimBrief OFP, or departure prep"),
            Settings.AutoTurnaround, v => Settings.AutoTurnaround = v));
        Row(L("Elektronik checklist (777 / A350)", "Electronic checklist (777 / A350)"), Toggle(
            L("PMDG 777 ECL ve iniBuilds A350 C/L MENU için ekran ve tamamlanma durumuna göre sesli hatırlat",
              "Speak reminders based on the PMDG 777 ECL and iniBuilds A350 C/L MENU display and completion status"),
            Settings.AnnounceElectronicChecklist, v =>
            {
                Settings.AnnounceElectronicChecklist = v;
                session.Engine.AnnounceElectronicChecklist = v;
            }));
        Row(L("10.000 ft akışı (MSFS)", "Ten thousand flow (MSFS)"), Toggle(
            L("Gösterge irtifası tırmanışta 9.500 ft, alçalışta 10.500 ft geçince hatırlat",
              "Remind at 9,500 ft indicated in climb and 10,500 ft indicated in descent"),
            Settings.TenThousandFlowEnabled, v => Settings.TenThousandFlowEnabled = v));

        Header(L("Telsiz / ATC otomatik dinleme", "Automatic ATC radio listening"));
        Row(L("ATC konuşunca", "When ATC speaks"), Choice(
        [
            (nameof(AtcListenMode.AutoResume), L("Otomatik beklet, 40 sn sessizlikten sonra devam et (önerilen)", "Auto-hold, resume after 40 s of silence (recommended)")),
            (nameof(AtcListenMode.HoldUntilManual), L("Sessizce Bekle'ye al (ben devam ettireyim)", "Put on Hold (I will resume manually)")),
            (nameof(AtcListenMode.Off), L("Kapalı (yalnız telsiz PTT tuşu)", "Off (radio PTT key only)"))
        ], Settings.AtcListen.ToString(), v => Settings.AtcListen = Enum.Parse<AtcListenMode>(v)));
        var extraBox = new TextBox { Text = Settings.AtcExtraProcesses, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 3, 6, 3) };
        extraBox.LostFocus += (_, _) => { Settings.AtcExtraProcesses = extraBox.Text.Trim(); store.Save(); };
        Row(L("Ek telsiz programları", "Extra radio apps"), extraBox);
        Row("", Text(L(
            "vPilot, xPilot, TrackAudio, Altitude (PilotUI), BeyondATC, SayIntentions, FSHud ve Pilot2ATC seslerini kendiliğinden tanır. Başka bir uygulama (ör. TeamSpeak3) eklemek istersen adını virgülle yaz.",
            "Automatically detects vPilot, xPilot, TrackAudio, Altitude, BeyondATC, SayIntentions, FSHud and Pilot2ATC audio. Comma-separate any extra app names."), 12, true));

        // 2. SimBrief OFP
        Header("SimBrief OFP");
        Row(L("Pilot ID veya kullanıcı adı", "Pilot ID or username"), BuildSimBriefIdEditor());
        Row(L("Pilot ID gizliliği", "Pilot ID privacy"), Toggle(
            L("Yayın ve ekran görüntülerinde Pilot ID'yi gizle (••••••)", "Hide Pilot ID on screen for stream/screenshot privacy (••••••)"),
            Settings.HideSimBriefId, v => { Settings.HideSimBriefId = v; BuildSettings(); }));
        Row(L("Otomatik yenileme (10 dk)", "Auto refresh (every 10 min)"), Toggle(
            L("Açılışta, yeni uçuşta, yeni bacakta ve her 10 dakikada bir son SimBrief OFP'sini kendiliğinden çek", "Automatically fetch latest OFP on start, new flight, turnaround, and every 10 minutes"),
            Settings.AutoFetchSimBrief, v => { Settings.AutoFetchSimBrief = v; if (v) lastSimBriefFetchUtc = default; }));
        string sbInfo = simBriefPlan is not null ? simBriefPlan.SummaryLine(Settings.Language)
            : simBriefStatus.Length > 0 ? simBriefStatus
            : L("Şifre veya ek program gerekmez; SimBrief Pilot ID veya kullanıcı adını sıfırdan yazabilirsin. Blok yakıt, kalkış flapı, V1/VR/V2 ve geçiş irtifasını (TA/TL) checklist sırasında karşılaştırır.",
                "No password or extra app needed; enter your SimBrief Pilot ID or username directly. Compares block fuel, takeoff flaps, V-speeds and transition altitudes.");
        Row("", Text(sbInfo, 12, true));

        // 3. Mobile Checklist (Phone / Tablet)
        Header(L("Mobil Checklist (telefon / tablet)", "Mobile Checklist (phone / tablet)"));
        Row(L("Yerel Wi-Fi sunucusu", "Local Wi-Fi server"), Toggle(
            L("Açılışta Mobil Checklist sunucusunu başlat (üstteki 📱 Mobil Checklist düğmesinden QR kodu açılır)", "Start Mobile Checklist server on launch (use 📱 Mobile Checklist button for QR)"),
            Settings.KneeboardEnabled, v =>
            {
                Settings.KneeboardEnabled = v;
                if (v) StartKneeboardWithFallback();
                else kneeboard?.Stop();
                BuildSettings();
            }));
        var qrBtn = new Button { Content = L("QR kodu göster / Mobil Checklist aç", "Show QR code / Open Mobile Checklist"), HorizontalAlignment = HorizontalAlignment.Left };
        qrBtn.Click += (_, _) => OpenKneeboardDialog();
        Row("", qrBtn);

        // 3b. Use in VR (OpenKneeboard / OVR Toolkit / XSOverlay)
        Header(L("VR'da kullan (OpenKneeboard / OVR Toolkit / XSOverlay)", "Use in VR (OpenKneeboard / OVR Toolkit / XSOverlay)"));
        if (kneeboard?.Running == true)
        {
            string vrUrl = kneeboard.LocalUrl(vr: true);
            var vrUrlBox = new TextBox
            {
                Text = vrUrl,
                IsReadOnly = true,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(6, 4, 6, 4)
            };
            Row(L("VR adresi (127.0.0.1)", "VR URL (127.0.0.1)"), vrUrlBox);
            var vrActions = new WrapPanel();
            var copyVrBtn = new Button { Content = L("VR adresini kopyala", "Copy VR URL"), Margin = new Thickness(0, 0, 8, 0) };
            copyVrBtn.Click += (_, _) =>
            {
                Clipboard.SetText(vrUrl);
                copyVrBtn.Content = L("Kopyalandı", "Copied");
            };
            var openVrBtn = new Button { Content = L("VR görünümünü aç", "Open VR view") };
            openVrBtn.Click += (_, _) => Process.Start(new ProcessStartInfo(vrUrl) { UseShellExecute = true });
            vrActions.Children.Add(copyVrBtn);
            vrActions.Children.Add(openVrBtn);
            Row("", vrActions);
        }
        else
        {
            var startVrBtn = new Button
            {
                Content = L("Kneeboard'ı aç ve VR adresini al", "Start kneeboard & get VR URL"),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            startVrBtn.Click += (_, _) =>
            {
                Settings.KneeboardEnabled = true;
                StartKneeboardWithFallback();
                store.Save();
                rendering = true;
                BuildSettings();
            };
            Row(L("VR adresi (127.0.0.1)", "VR URL (127.0.0.1)"), startVrBtn);
        }
        Row("", Text(L(
            "OpenKneeboard: Web Dashboard sekmesi ekle ve yukarıdaki 127.0.0.1 adresini yapıştır.\nOVR Toolkit / XSOverlay: VR görünümünü bu bilgisayarda küçük bir tarayıcı penceresinde açıp VR'da sabitle (veya Sabit moddaki 'CheckerenList mini' penceresini yakala).\nSesli bas-konuş VR'da da aynı şekilde çalışır. Gerçek VR gözlüğüyle henüz denenmedi.",
            "OpenKneeboard: add a Web Dashboard tab and paste the 127.0.0.1 URL above.\nOVR Toolkit / XSOverlay: open the VR view in a small browser window on this PC and pin it in VR (or capture the 'CheckerenList mini' window in Fixed mode).\nVoice push-to-talk works in VR as usual. Not yet tested in a VR headset."), 12, true));

        // 3c. MSFS 2024 EFB tablet app
        Header(L("MSFS 2024 EFB tablet uygulaması", "MSFS 2024 EFB tablet app"));
        Row("", Text(L(
            "CheckerenList'i MSFS 2024'ün uçak içi EFB tabletine uygulama olarak ekler; VR'da kokpitteki EFB'den açılır. Mobil Checklist sunucusunu da açar. Kurduktan sonra MSFS'i yeniden başlat.",
            "Adds CheckerenList as an app on the MSFS 2024 in-cockpit EFB tablet; open it from the cockpit EFB in VR. Also starts the Mobile Checklist server. Restart MSFS after installing."), 12, true));
        string? efbBundle = MsfsEfb.FindBundledPackageDir();
        string? efbCommunity = MsfsEfb.FindCommunityFolder(overridePath: Settings.EfbCommunityFolder);
        var efbFolderActions = new WrapPanel();
        var pickCommunityBtn = new Button
        {
            Content = efbCommunity is null ? L("Community klasörünü seç", "Choose Community folder") : L("Klasör değiştir...", "Change folder..."),
            Padding = new Thickness(10, 2, 10, 2),
            Margin = new Thickness(0, 0, 8, 0)
        };
        pickCommunityBtn.Click += (_, _) =>
        {
            string? picked = PickEfbCommunityFolder(efbCommunity);
            if (picked is not null)
            {
                Settings.EfbCommunityFolder = picked;
                store.Save();
                efbNotice = "";
                rendering = true;
                BuildSettings();
            }
            else if (efbNotice.Length > 0) BuildSettings();
        };
        efbFolderActions.Children.Add(pickCommunityBtn);
        if (!string.IsNullOrWhiteSpace(Settings.EfbCommunityFolder))
        {
            var autoCommunityBtn = new Button { Content = L("Otomatik bul", "Detect automatically"), Padding = new Thickness(10, 2, 10, 2) };
            autoCommunityBtn.Click += (_, _) =>
            {
                Settings.EfbCommunityFolder = "";
                store.Save();
                efbNotice = "";
                rendering = true;
                BuildSettings();
            };
            efbFolderActions.Children.Add(autoCommunityBtn);
        }
        if (efbCommunity is null)
        {
            Row(L("Community klasörü", "Community folder"), efbFolderActions);
            Row("", Text(L("MSFS 2024 Community klasörü bulunamadı. MSFS 2024'ü bir kez açıp kapatınca burada görünür.",
                "MSFS 2024 Community folder not found. Open MSFS 2024 once and it will show up here."), 12, true));
        }
        else
        {
            var efbPathBox = new TextBox
            {
                Text = efbCommunity,
                IsReadOnly = true,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(6, 4, 6, 4)
            };
            Row(L("Community klasörü", "Community folder"), efbPathBox);
            Row("", efbFolderActions);
            if (efbBundle is null)
            {
                Row(L("EFB uygulaması", "EFB app"), Text(L("EFB paketi bu kurulumda bulunamadı.",
                    "EFB package was not found in this installation."), 12, true));
            }
            else
            {
                string? bundledVersion = MsfsEfb.ReadPackageVersion(efbBundle);
                bool needsInstall = MsfsEfb.NeedsInstallOrUpdate(efbCommunity, efbBundle);
                var efbPanel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                string? installed = MsfsEfb.IsPackageComplete(efbCommunity) ? MsfsEfb.InstalledVersion(efbCommunity) : null;
                string status = installed is not null
                    ? LF("✓ Kurulu (sürüm {0})", "✓ Installed (version {0})", installed)
                    : L("Kurulu değil", "Not installed");
                efbPanel.Children.Add(new TextBlock { Text = status, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                if (needsInstall)
                {
                    var efbBtn = new Button
                    {
                        Content = installed is null ? L("EFB uygulamasını kur", "Install EFB app") : L("EFB uygulamasını güncelle", "Update EFB app"),
                        Padding = new Thickness(10, 2, 10, 2)
                    };
                    efbBtn.Click += (_, _) => InstallEfbFromUi(efbBundle);
                    efbPanel.Children.Add(efbBtn);
                }
                Row(L("EFB uygulaması", "EFB app"), efbPanel);
            }
        }
        string efbOfferLabel = L("CheckerenList açılırken MSFS 2024 EFB uygulaması kurulu değilse veya güncel değilse kurmayı öner",
            "When CheckerenList starts, offer to install the MSFS 2024 EFB app if it is missing or outdated");
        var efbOfferToggle = Toggle(efbOfferLabel, !Settings.EfbStartupPromptDisabled, v =>
        {
            Settings.EfbStartupPromptDisabled = !v;
            store.Save();
            efbNotice = "";
        });
        efbOfferToggle.Content = new TextBlock { Text = efbOfferLabel, TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };
        Row(L("Açılışta öner", "Offer at startup"), efbOfferToggle);
        if (efbNotice.Length > 0) Row("", Text(efbNotice, 12, true));

        // 4. PMDG SDK Diagnostics (737 & 777 families)
        var pmdg737 = PmdgOptionsCheck.Inspect("pmdg-737");
        var pmdg777 = PmdgOptionsCheck.Inspect("pmdg-777");
        if (pmdg737.State != PmdgBroadcastState.NoIniFound || pmdg777.State != PmdgBroadcastState.NoIniFound)
        {
            Header(L("PMDG SDK veri yayını kontrolü", "PMDG SDK broadcast check"));
            foreach (var (label, rep) in new[] { ("PMDG 737", pmdg737), ("PMDG 777", pmdg777) })
            {
                if (rep.State == PmdgBroadcastState.NoIniFound) continue;
                if (rep.State == PmdgBroadcastState.AllEnabled)
                {
                    string okTxt = LF("✓ Açık ({0} kurulum doğrulandı)", "✓ Enabled ({0} package(s))", rep.EnabledFiles.Count);
                    Row(label, Text(okTxt, 12, true));
                }
                else
                {
                    var panel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                    string warnTxt = L(
                        $"⚠ Eksik ({string.Join(", ", rep.MissingFiles.Select(PmdgOptionsCheck.PackageFolderName))})",
                        $"⚠ Missing in {rep.MissingFiles.Count} file(s)");
                    panel.Children.Add(new TextBlock { Text = warnTxt, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                    var fixBtn = new Button { Content = L("Otomatik Aç", "Enable Automatically"), Padding = new Thickness(10, 2, 10, 2) };
                    var filesToFix = rep.MissingFiles.ToList();
                    fixBtn.Click += (_, _) => { EnablePmdgBroadcastFromUi(filesToFix); BuildSettings(); };
                    panel.Children.Add(fixBtn);
                    Row(label, panel);
                }
            }
        }
    }

    private bool HasLivePmdgSignals()
    {
        if (!latest.Connected || session.Profile is not { } p) return false;
        foreach (var (signalId, def) in p.Signals)
        {
            if (def.Msfs?.Var is { } v && v.StartsWith("PMDG", StringComparison.Ordinal) && latest.Signals.ContainsKey(signalId))
                return true;
        }
        return false;
    }

    private void EnablePmdgBroadcastFromUi(IReadOnlyList<string> files)
    {
        if (options.Isolated || files.Count == 0) return;
        var res = PmdgOptionsCheck.EnableBroadcast(files);
        pmdgCheckedKey = "";
        pmdgReport = PmdgOptionsCheck.Inspect(session.Profile?.Id, latest.Sim, latest.Aircraft.Path);
        if (res.UpdatedFiles.Count > 0)
        {
            pmdgEnabledNotice = L(
                $"✓ EnableDataBroadcast=1 otomatik açıldı ({res.UpdatedFiles.Count} dosya güncellendi, .bak yedeği alındı). Simülatör şu an açıksa devreye girmesi için MSFS'i bir kez yeniden başlatman yeterli.",
                $"✓ EnableDataBroadcast=1 enabled ({res.UpdatedFiles.Count} file(s) updated, .bak backup saved). If MSFS is currently open, restart it once to apply.");
            pmdgEnabledUntil = DateTimeOffset.UtcNow.AddSeconds(18);
        }
        else if (res.Errors.Count > 0)
        {
            pmdgEnabledNotice = L("⚠ INI dosyası yazılamadı: ", "⚠ Could not update INI file: ") + string.Join("; ", res.Errors);
            pmdgEnabledUntil = DateTimeOffset.UtcNow.AddSeconds(18);
        }
        rendering = true;
    }

    private void DisposeExtensions(bool reportFailure = true)
    {
        FlushLogbook(reportFailure);
        atcAudio?.Dispose();
        kneeboard?.Dispose();
        StopCopilotLink();
    }
}
