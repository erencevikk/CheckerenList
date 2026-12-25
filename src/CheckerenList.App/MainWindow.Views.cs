using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CheckerenList.Core;
using CheckerenList.Sim;
using Microsoft.Win32;

namespace CheckerenList.App;

public partial class MainWindow
{
    private readonly Dictionary<string, SortedSet<double>> seenValues = [];
    private readonly List<(string Name, TextBlock Value, Button Trust)> signalRows = [];
    private bool filling;
    private string? settingsActiveSimConnectPath;
    private string settingsActiveVoiceModel = "";

    /// <summary>
    /// The button sits next to "mini panel" and is easy to hit by mistake in flight. Only the button asks: the tray
    /// menu's Quit is deliberate, and Windows shutting down must not wait for an answer.
    /// </summary>
    private void AskThenQuit()
    {
        string hint = Settings.CloseToTray && tray is not null
            ? L("\n\nÇalışmaya devam edip yalnız gizlensin istiyorsan Hayır de ve pencerenin çarpısını kullan.",
                "\n\nTo keep it running and only hide it, choose No and use the window's X.")
            : "";
        // "No" is the default: a stray Enter keeps the copilot running.
        if (MessageBox.Show(this, L("CheckerenList tamamen kapatılsın mı?", "Quit CheckerenList completely?") + hint,
                "CheckerenList", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            Quit();
    }

    private void WireControls()
    {
        ConfirmButton.Click += (_, _) => OnAction("confirm");
        RepeatButton.Click += (_, _) => OnAction("repeat");
        UndoButton.Click += (_, _) => OnAction("undo");
        SkipButton.Click += (_, _) => OnAction("skip");
        HoldButton.Click += (_, _) => OnAction("hold");
        RestartButton.Click += (_, _) => OnAction("restart");
        StopButton.Click += (_, _) => { session.Engine.Stop(); rendering = true; };
        TurnaroundButton.Click += (_, _) => StartTurnaround(confirmIfActive: true);
        MoreActionsButton.Click += (_, _) =>
        {
            var menu = new ContextMenu();
            void AddItem(Button source, Action click)
            {
                var item = new MenuItem { Header = source.Content, IsEnabled = source.IsEnabled };
                item.Click += (_, _) => click();
                menu.Items.Add(item);
            }
            AddItem(UndoButton, () => OnAction("undo"));
            AddItem(RestartButton, () => OnAction("restart"));
            AddItem(StopButton, () => { session.Engine.Stop(); rendering = true; });
            AddItem(TurnaroundButton, () => StartTurnaround(confirmIfActive: true));
            menu.PlacementTarget = MoreActionsButton;
            menu.IsOpen = true;
        };
        OfferAccept.Click += (_, _) => session.AcceptOffer();
        OfferDismiss.Click += (_, _) => { session.DismissOffer(); rendering = true; };
        MiniButton.Click += (_, _) => ToggleMini(mini is null);
        QuitButton.Click += (_, _) => AskThenQuit();
        WireCard();
        Tabs.SelectionChanged += (_, e) => { if (ReferenceEquals(e.OriginalSource, Tabs)) rendering = true; };
        PhaseBadge.Click += (_, _) => ShowPhaseMenu();
        SetupOpen.Click += (_, _) => Tabs.SelectedItem = TabSettings;
        SetupDismiss.Click += (_, _) => { Settings.SetupHintDismissed = true; store.Save(); rendering = true; };
        foreach (var (button, mode) in new[] { (ModeAuto, CopilotMode.Auto), (ModeVoice, CopilotMode.Voice), (ModeManual, CopilotMode.Manual), (ModeRead, CopilotMode.ReadOnly) })
        {
            button.IsChecked = Settings.Mode == mode;
            button.Checked += (_, _) =>
            {
                Settings.Mode = mode;
                session.Engine.SetMode(mode);
                ModeHelp.Text = AutomationProperties.GetHelpText(button);
                heard = "";
                rendering = true;
            };
        }
        ProfileBox.SelectionChanged += (_, _) =>
        {
            if (!filling && ProfileBox.SelectedItem is AircraftProfile chosen && !ReferenceEquals(chosen, session.Profile))
            {
                session.Choose(chosen);
                store.Save();
            }
        };
        ReplayStart.Click += (_, _) => { if (ReplayBox.SelectedItem is ComboBoxItem { Tag: string file }) { StartReplay(file); Tabs.SelectedItem = TabChecklist; } };
        ReplayStop.Click += (_, _) => StopReplay();
        ReplayPause.Click += (_, _) => { if (replay is not null) replay.Frozen = !replay.Frozen; };
        ReplayNext.Click += (_, _) =>
        {
            if (replay?.Script.Steps.Where(s => s.T > replay.Position + 0.5).OrderBy(s => s.T).FirstOrDefault() is { } step) replay.Seek(step.T - 0.5);
        };
        OpenRecordings.Click += (_, _) => { Directory.CreateDirectory(speech.RecordingsFolder); Process.Start(new ProcessStartInfo(speech.RecordingsFolder) { UseShellExecute = true }); };
        ExportList.Click += (_, _) => ExportRecordingList();
        ImportNumbered.Click += (_, _) => ImportRecordings();
        RefreshSounds.Click += (_, _) => RenderSounds();
        SoundScope.SelectionChanged += (_, _) => { if (!filling) RenderSounds(); };
        VoiceProfileBox.SelectionChanged += (_, _) =>
        {
            if (filling || VoiceProfileBox.SelectedItem is not ComboBoxItem { Tag: string pid }) return;
            Settings.VoiceProfile = pid;
            store.Save();
            RenderSounds();
            if (ReferenceEquals(Tabs.SelectedItem, TabSettings)) BuildSettings();
        };
        NewVoiceProfileBtn.Click += (_, _) => { if (PromptNewVoiceProfile() is { } created) SelectVoiceProfile(created); };
        OpenStudioBtn.Click += (_, _) => OpenVoiceStudio(0);
        ExportVoiceZipBtn.Click += (_, _) => ExportVoiceProfileZip();
        ImportVoiceZipBtn.Click += (_, _) => ImportVoiceProfileZip();
        DeleteVoiceProfileBtn.Click += (_, _) => DeleteActiveVoiceProfile();
        VoiceFallbackCheck.Click += (_, _) =>
        {
            Settings.CustomProfileFallbackToDefault = VoiceFallbackCheck.IsChecked == true;
            store.Save();
            RenderSounds();
        };
        Tabs.SelectionChanged += (_, e) => { if (ReferenceEquals(e.OriginalSource, Tabs) && ReferenceEquals(Tabs.SelectedItem, TabSounds)) RenderSounds(); };
    }

    private void ApplyLanguage()
    {
        filling = true;
        TabChecklist.Header = "Checklist";
        TabCard.Header = L("Checklist kartı", "Checklist card");
        TabLogbook.Header = L("Uçuş kayıtları", "Flight logbook");
        TabSignals.Header = L("Sinyal testi", "Signal test");
        TabHistory.Header = L("Geçmiş", "History");
        TabSounds.Header = L("Ses kayıtları", "Recordings");
        TabSettings.Header = L("Ayarlar", "Settings");
        TabReplay.Header = L("Örnek veri", "Example data");
        MiniButton.Content = L("Mini panel", "Mini panel");
        QuitButton.Content = L("Çıkış", "Quit");
        QuitButton.ToolTip = L("Programı tamamen kapatır. Pencerenin çarpısı ise saatin yanındaki tepsiye indirir.", "Closes the program. The window's X only hides it next to the clock.");
        ConfirmButton.Content = L("✓ Onayla", "✓ Confirm");
        RepeatButton.Content = L("Tekrarla", "Repeat");
        UndoButton.Content = L("Geri al", "Undo");
        SkipButton.Content = L("Atla", "Skip");
        StopButton.Content = L("Durdur", "Stop");
        TurnaroundButton.Content = L("Yeni bacak", "New leg");
        TurnaroundButton.ToolTip = L("İniş ve park sonrasında bekleyen kapanış listelerini temizler, kalkış öncesi listeleri yeni bacak için yeniden kurar.",
            "Clears post-flight offers after landing/parking and re-arms pre-departure checklists for the next leg.");
        OfferAccept.Content = L("Başlat", "Start");
        OfferDismiss.Content = L("Şimdi değil", "Not now");
        foreach (var (button, label, help) in new[]
        {
            (ModeAuto, L("Otomatik doğrula", "Auto-check"),
                L("Uygulama simülatörden doğrulayabildiği maddeleri kendi geçer. Kalanları sen onaylarsın.",
                    "The app advances through items it can verify in the simulator. You confirm the rest.")),
            (ModeVoice, L("Sesle yanıtla", "Answer by voice"),
                L("Her soruya sesle yanıt ver. Bas-konuş açıksa tuşu kullan.",
                    "Answer each question aloud. Use the push-to-talk key if enabled.")),
            (ModeManual, L("Elle onayla", "Confirm manually"),
                L("Her maddeyi ekrandaki Onayla düğmesi, klavye veya joystick ile onayla.",
                    "Confirm each item with the on-screen Confirm button, a keyboard key or a joystick button.")),
            (ModeRead, L("Sadece dinle", "Listen only"),
                L("Uygulama soruyu ve cevabı okuyup ilerler. Maddeler geçmişe okundu olarak işlenir.",
                    "The app reads the question and answer and moves on. Items are logged as read aloud."))
        })
        {
            button.Content = label;
            button.ToolTip = help;
            AutomationProperties.SetHelpText(button, help);
            if (button.IsChecked == true) ModeHelp.Text = help;
        }
        SignalHelp.Text = L(
            "Bir eşleme canlı simde doğrulanana kadar maddeyi kendiliğinden kapatmaz. Kokpitte kumandayı iki yöne oynat; değer her seferinde doğru yönde değişiyorsa “Doğru çalışıyor” de. Onay, simülatör + profil bazında saklanır (MSFS 2020 ve 2024 ayrı). Düğme en az iki farklı değer görülünce açılır.",
            "A mapping never closes an item by itself until confirmed in a live sim. Move the control both ways; if the value follows correctly, press “Works correctly”. Confirmation is stored per simulator and profile. The button unlocks after two different values were seen.");
        VoiceProfileLabel.Text = L("Ses profili:", "Voice profile:");
        NewVoiceProfileBtn.Content = L("+ Yeni profil", "+ New profile");
        OpenStudioBtn.Content = L("🎙 Stüdyo kaydı", "🎙 Record studio");
        ExportVoiceZipBtn.Content = L("ZIP dışa aktar", "Export ZIP");
        ImportVoiceZipBtn.Content = L("ZIP içe aktar", "Import ZIP");
        DeleteVoiceProfileBtn.Content = L("Profili sil", "Delete profile");
        VoiceFallbackCheck.Content = L("Eksiklerde Eren'in sesini kullan", "Use Eren's voice for unrecorded lines");
        OpenRecordings.Content = L("Kayıt klasörünü aç", "Open recordings folder");
        ExportList.Content = L("Kayıt listesini kaydet", "Save recording list");
        ImportNumbered.Content = L("Numaralı dosyaları içe aktar", "Import numbered files");
        RefreshSounds.Content = L("Yenile", "Refresh");
        ReplayHelp.Text = L("Simülatör kapalıyken aynı checklist akışı kayıtlı örnek telemetriyle çalışır. Ekranda her zaman “ÖRNEK VERİ” yazar; buradaki onaylar canlı doğrulama sayılmaz.",
            "Runs the same flow on example telemetry. It is always labelled as example data and never counts as live verification.");
        ReplayStart.Content = L("Başlat", "Start");
        ReplayNext.Content = L("Sonraki olaya atla", "Next event");
        ReplayPause.Content = L("Verileri dondur/sürdür", "Freeze/resume data");
        MoreActionsButton.Content = L("Diğer ▾", "More ▾");
        ApplyTabVisibility();
        ReplayStop.Content = L("Canlı sime dön", "Back to live sim");

        ReplayBox.Items.Clear();
        var samples = AppPaths.Shared("samples");
        if (Directory.Exists(samples))
            foreach (var file in Directory.GetFiles(samples, "*.json").OrderByDescending(f => f))
                ReplayBox.Items.Add(new ComboBoxItem { Content = Path.GetFileNameWithoutExtension(file), Tag = file });
        ReplayBox.SelectedIndex = ReplayBox.Items.Count > 0 ? 0 : -1;

        ProfileBox.Items.Clear();
        foreach (var profile in session.Profiles) ProfileBox.Items.Add(profile);
        ProfileBox.SelectedItem = session.Profile;

        int scope = Math.Max(0, SoundScope.SelectedIndex);
        SoundScope.Items.Clear();
        SoundScope.Items.Add(new ComboBoxItem { Content = "Fenix A320", Tag = "fenix-a320" });
        SoundScope.Items.Add(new ComboBoxItem { Content = "PMDG 777", Tag = "pmdg-777" });
        SoundScope.Items.Add(new ComboBoxItem { Content = "iniBuilds A350", Tag = "inibuilds-a350" });
        SoundScope.Items.Add(new ComboBoxItem { Content = L("Yalnız eksik kayıtlar", "Missing recordings only"), Tag = "__missing__" });
        SoundScope.Items.Add(new ComboBoxItem { Content = L("Tüm profiller", "All profiles"), Tag = null });
        SoundScope.SelectedIndex = Math.Min(scope, SoundScope.Items.Count - 1);
        filling = false;

        BuildSettings();
        BuildSignalRows();
        RenderHistory();
        RenderLogbook();
        RenderSounds();
        RefreshUpdateBanner();
        tray?.Language(Settings.Language);
        rendering = true;
    }

    // ---------------- main screen ----------------

    private static TextBlock Text(string text, double size = 14, bool dim = false, FontWeight? weight = null)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = weight ?? FontWeights.Normal };
        if (dim) block.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        return block;
    }

    private void StartTurnaround(bool confirmIfActive)
    {
        if (session.RadioPttHeld || !session.CanStartNewLeg) return;
        if (confirmIfActive && session.Engine.Active && session.Engine.Checklist is { } current &&
            MessageBox.Show(this,
                LF("{0} açık. Onu kapatıp yeni bacak (turnaround) başlatmak istiyor musun?",
                  "{0} is open. Close it and start a new leg (turnaround)?", current.Title),
                "CheckerenList", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        if (!session.StartNewLeg()) return;
        ResetAutoTurnaround();
        NotifyLogbookNewLeg();
        NotifySimBriefTurnaround();
        notices.Clear();
        flightStore.Clear(replay is not null);
        heard = "";
        unsureUntil = default;
        rendering = true;
    }

    /// <summary>Click on the phase: report a go-around, or say what the phase really is.</summary>
    private void ShowPhaseMenu()
    {
        var menu = new ContextMenu { PlacementTarget = PhaseBadge, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        MenuItem Entry(string text, bool enabled, Action pick)
        {
            var entry = new MenuItem { Header = text, IsEnabled = enabled };
            entry.Click += (_, _) => { pick(); rendering = true; };
            return entry;
        }
        var current = session.Phase.Phase;
        menu.Items.Add(Entry(L("Pas geçtim (go-around)", "I am going around"),
            current is FlightPhase.Approach or FlightPhase.Landing, () => session.GoAround()));
        menu.Items.Add(Entry(L("Yeni bacak başlat (turnaround)", "Start new leg (turnaround)"),
            !session.RadioPttHeld && session.CanStartNewLeg, () => StartTurnaround(confirmIfActive: true)));
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = L("Evre yanlışsa doğrusunu seç:", "If the phase is wrong, pick the right one:"), IsEnabled = false });
        foreach (var phase in Enum.GetValues<FlightPhase>().Where(p => p != FlightPhase.Unknown))
        {
            var entry = Entry(PhaseName(phase), current != FlightPhase.Unknown && phase != current, () => session.SetPhase(phase));
            entry.IsChecked = phase == current;
            menu.Items.Add(entry);
        }
        menu.IsOpen = true;
    }

    private bool ConfirmAssigned => Settings.Bindings.ContainsKey("confirm") ||
        CheckerenList.Core.JoystickButton.Parse(Settings.JoystickConfirm) is not null;

    private void RenderSetupHint()
    {
        var missing = new List<string>();
        if (Settings.PushToTalk && !PushToTalkAssigned) missing.Add(L("bas-konuş", "push-to-talk"));
        if (!ConfirmAssigned) missing.Add(L("Onayla", "confirm"));
        SetupBanner.Visibility = missing.Count > 0 && !Settings.SetupHintDismissed ? Visibility.Visible : Visibility.Collapsed;
        string sep = L(" ve ", " and ");
        SetupText.Text = LF("İlk kurulum: {0} için bir tuş ya da joystick düğmesi atanmadı. Uçarken fareye uzanmamak için Ayarlar’dan ata (Bekle de önerilir). Mikrofonsuz da kullanılır: Onayla tuşu ya da ekrandaki ✓ yeter.",
            "First setup: no key or controller button for {0}. Assign them in Settings so you do not need the mouse in flight.",
            string.Join(sep, missing));
        SetupOpen.Content = L("Ayarlar’a git", "Open settings");
        SetupDismiss.Content = L("Bir daha gösterme", "Do not show again");
    }

    private string PhaseName(FlightPhase phase) => phase switch
    {
        FlightPhase.Parked => L("Park", "Parked"),
        FlightPhase.Pushback => "Pushback",
        FlightPhase.EngineStart => L("Motor çalıştırma", "Engine start"),
        FlightPhase.Taxi => L("Taksi", "Taxi"),
        FlightPhase.Takeoff => L("Kalkış", "Take-off"),
        FlightPhase.Climb => L("Tırmanış", "Climb"),
        FlightPhase.Cruise => L("Seyir", "Cruise"),
        FlightPhase.Descent => L("Alçalma", "Descent"),
        FlightPhase.Approach => L("Yaklaşma", "Approach"),
        FlightPhase.Landing => L("İniş", "Landing"),
        FlightPhase.AfterLanding => L("Pistten çıkış", "After landing"),
        _ => L("Aşama belirsiz", "Phase unknown")
    };

    private (string Mark, string Label, string Brush) StatusLook(ItemRun run) => run.Status switch
    {
        ItemStatus.Verified => ("✓", L("telemetriyle doğrulandı", "verified by telemetry"), "Ok"),
        ItemStatus.PilotVoice => ("✓", L("pilot onayı (ses)", "pilot (voice)") + NoDataText(run.NoData), run.Mismatch || run.NoData ? "Warn" : "Ok"),
        ItemStatus.PilotManual => ("✓", L("pilot onayı", "pilot") + NoDataText(run.NoData), run.Mismatch || run.NoData ? "Warn" : "Ok"),
        ItemStatus.ReadAloud => ("•", L("okundu (doğrulanmadı)", "read only"), "TextDim"),
        ItemStatus.Skipped => ("»", L("atlandı", "skipped"), "Warn"),
        _ => ("○", "", "TextDim")
    };

    internal static (string? Active, string? Next, bool RestartNeeded) SimConnectPaths(string? active, string selected, string? automatic)
    {
        string? next = string.IsNullOrWhiteSpace(selected) ? automatic : selected;
        return (active, next, active is not null && next is not null && !string.Equals(active, next, StringComparison.OrdinalIgnoreCase));
    }

    private string NoDataText(bool noData) => noData ? L(" — veri yoktu, kontrol edilemedi", " — no data, could not be checked") : "";

    private string ReadingLine()
    {
        string reading = ReadingLineCore();
        var engine = session.Engine;
        if (engine.Current is { } current && current.Item.ReadbackValues.Count > 0 && session.Snapshot.Connected)
        {
            var now = DateTimeOffset.UtcNow;
            var values = current.Item.ReadbackValues
                .Select(field => (field.Value, Reading: field.Key == Sig.SecondAltimeterHpa &&
                    (session.Profile is not { } profile || !session.Verifier.IsTrusted(profile, session.Snapshot, field.Key))
                        ? null : session.Snapshot.Read(field.Key, now)))
                .Where(field => field.Reading.HasValue)
                .Select(field => $"{field.Value} {field.Reading:0.##}")
                .ToArray();
            if (values.Length > 0)
                reading = string.Join("\n", new[] { reading, L("Kokpit · ", "Cockpit · ") + string.Join(" · ", values) }.Where(line => line.Length > 0));
        }
        if (CurrentSimBriefHint() is { } sbHint)
            reading = reading.Length > 0 ? reading + "\n" + sbHint.Text : sbHint.Text;
        if (engine.Current is null || engine.Advisory.Length == 0) return reading;
        return reading + "  " + (engine.Advisory == "a32x.pws=1"
            ? L("Uyarı: predictive windshear AUTO konumunda.", "Advisory: predictive windshear is in AUTO.")
            : L("Uyarı: ", "Advisory: ") + engine.Advisory);
    }

    private string ReadingLineCore()
    {
        var engine = session.Engine;
        if (engine.State == RunState.Holding)
            return ExtensionHoldingText() ?? L("Beklemede. “Devam et” de veya düğmeye bas.", "Holding.");
        if (engine.Current is not { } run)
            return engine.State == RunState.Completed && engine.EclIncompleteAtFinish
                ? L("Uçak içi elektronik checklist (ECL / C/L MENU) henüz tamamlanmadı — kokpit ekranından işaretle.",
                    "Aircraft electronic checklist (ECL / C/L MENU) is still incomplete — complete it on the cockpit display.")
                : "";
        if (engine.Message == "speech-error")
            return L("Ses çalınamadı. Bu madde bekliyor. Yeniden denemek için Tekrarla’yı kullan.",
                "Audio playback failed. This item is pending. Use Repeat to try again.");
        if (engine.Message == "speech-interrupted")
            return L("Ses kesildi. Bu maddeyi okumak için Tekrarla’yı kullan.",
                "Playback interrupted. Use Repeat to read this item.");
        if (engine.Message == "confirm-paused")
            return L("Simülatör duraklatıldığı için madde onaylanmadı.", "Item not confirmed while the simulator is paused.");
        if (engine.Message == "runway-data-review")
            return L("Pist veya giriş noktası değişti. Kalkış verisini yeniden kontrol et. Yeni pist yanıtına “takeoff data rechecked” ekle veya Onayla’ya bas.",
                "Runway or entry changed. Recheck takeoff data, then add “takeoff data rechecked” to the new runway reply or press Confirm.");
        if (engine.Message == "altimeter-disagreement")
            return L("Söylenen altimetreler farklı: " + engine.ConfirmationDetail + ". Değerleri ve birimleri kontrol et.",
                "Spoken altimeter settings differ: " + engine.ConfirmationDetail + ". Check both values and units.");
        if (engine.Message == "mismatch")
            return L("Telemetri farklı gösteriyor: " + engine.ConfirmationDetail + ". Yine de geçmek için düğme veya tuşla bir kez daha onayla (sesle geçilmez).",
                "Telemetry disagrees: " + engine.ConfirmationDetail + ". Confirm again with a button or key to override (not by voice).");
        if (latest.Paused) return L("Simülatör duraklatıldı.", "Simulator paused.");
        string choose = run.Item.Options.Count > 0
            ? L(" Sesle cevaplarken seçeneği söyle (“checked” yetmez).", " By voice, say the answer itself (not just “checked”).") : "";
        if (!run.Readable) return L("Pilot maddesi: onayın bekleniyor.", "Pilot item: waiting for you.") + choose;
        var check = engine.LastCheck;
        if (run.Item.Options.Count > 0 && check.State == CheckState.Met)
            return L("Konumu söyle veya kokpitte kontrol edip ‘checked’ de. Okunan: ",
                "Say the position or verify it in the cockpit and say ‘checked’. Reading: ") + check.Detail;
        return check.State switch
        {
            CheckState.Unknown => L("Okunamıyor — onay bekleniyor. ", "Unreadable — waiting for you. ") + check.Detail,
            CheckState.Met when check.Trusted => L("Telemetri uygun: ", "Telemetry matches: ") + check.Detail,
            CheckState.Met => L("Okunan değer uygun görünüyor ama eşleme doğrulanmadı — onayla. ", "Looks right but mapping unverified — confirm. ") + check.Detail,
            _ when check.Trusted => L("Henüz uygun değil, madde açık: ", "Not yet, item stays open: ") + check.Detail,
            _ => L("Okunan değer uymuyor (doğrulanmamış eşleme): ", "Reading differs (unverified mapping): ") + check.Detail
        };
    }

    private string AllSkippedText() => L("Tüm maddeler atlandı", "All items skipped");

    private string MiniItemText(ChecklistItem item) => item.Challenge.TrimEnd('?') + " … " +
        (item.Options.Count == 0 ? item.Response.ToUpperInvariant() :
            Settings.Mode == CopilotMode.ReadOnly ? string.Join(" / ", item.Options.Select(option => option.Response)) :
            L("Geçerli seçeneği söyle veya onayla", "Say or confirm the valid option"));

    private void Render()
    {
        rendering = false;
        lastRender = DateTimeOffset.UtcNow;
        if (ReferenceEquals(Tabs.SelectedItem, TabSettings) &&
            (settingsActiveSimConnectPath != MsfsSource.LibraryPath || settingsActiveVoiceModel != voice.LoadedModel))
            BuildSettings();
        var engine = session.Engine;
        bool connected = latest.Connected;

        SimText.Text = !connected ? L("○ Simülatör bekleniyor", "○ Waiting for simulator")
            : latest.Replay ? L("● ÖRNEK VERİ", "● EXAMPLE DATA") : "● " + latest.Sim.Display();
        SimText.Foreground = Theme.Brush(!connected ? "TextDim" : latest.Replay ? "Warn" : "Ok");
        PhaseText.Text = PhaseName(session.Phase.Phase) + " ▾";
        PhaseBadge.ToolTip = L("Tıkla: pas geçme bildir ya da evreyi düzelt", "Click: report a go-around or correct the phase");
        RenderSetupHint();
        MicText.Text = MicrophoneState();
        ReplayBanner.Visibility = replay is null ? Visibility.Collapsed : Visibility.Visible;
        if (replay is not null)
            ReplayBannerText.Text = L("ÖRNEK VERİ — canlı simülatör değil. ", "EXAMPLE DATA — not a live simulator. ") + replay.Label;
        ReplayStatus.Text = replay?.Status ?? L("Örnek veri çalışmıyor.", "Not running.");

        string aircraft = connected && latest.Aircraft.Known ? latest.Aircraft.Title : L("Uçak bekleniyor", "Waiting for aircraft");
        if (connected && latest.Aircraft.Known && AircraftCatalog.Recognise(latest.Aircraft) is { } recognised)
            aircraft = L("Tanınan uçak: ", "Recognised: ") + recognised + "  (" + latest.Aircraft.Title + ")";
        if (connected && session.UsingFallback)
            aircraft += "  —  " + L("Bu uçağa özel checklist henüz yok; pilot onaylı genel checklist kullanılıyor.", "No checklist for this aircraft yet; using the pilot-only generic one.");
        else if (connected && session.Profile is null && session.Match.Candidates.Count > 1)
            aircraft += "  —  " + L("Birden fazla profil uyuyor: sağ üstten seç (hatırlanır).", "Several profiles match: pick one (it is remembered).");
        else if (session.Profile is { } p)
            aircraft += $"  •  {p.Name} v{p.Version}" + (session.Match.Remembered ? L(" (senin seçimin)", " (your choice)") : "");
        if (connected && session.StartedWithEnginesRunning)
            aircraft += "\n" + L("Pistte veya motorlar çalışırken başladın: kalkış öncesi checklistler kendiliğinden gelmez, kalkıştan sonrakiler gelir. İstediğini soldan elle başlatabilirsin.",
                "Started on a runway or with engines running: the checklists before take-off do not come by themselves, those after take-off do. You can start any from the list.");
        AircraftText.Text = aircraft;
        if (!ReferenceEquals(ProfileBox.SelectedItem, session.Profile)) { filling = true; ProfileBox.SelectedItem = session.Profile; filling = false; }

        OfferBanner.Visibility = session.Offer is null ? Visibility.Collapsed : Visibility.Visible;
        if (session.Offer is { } offer) OfferText.Text = LF("{0} checklisti hazır ({1})", "{1} checklist ready", offer.TitleTr, offer.Title);

        // checklist list
        ListPanel.Children.Clear();
        foreach (var list in session.Profile?.Checklists ?? [])
        {
            bool current = ReferenceEquals(list, engine.Checklist) && engine.State != RunState.Stopped;
            string state = current && engine.State == RunState.Completed ? L("tamamlandı", "completed")
                : current && engine.State == RunState.AllSkipped ? AllSkippedText()
                : current ? L("açık", "open")
                : ReferenceEquals(list, session.Offer) ? L("hazır", "ready")
                : session.Scheduler.State(list.Id) switch { OfferState.Passed => L("elle başlatılır", "start by hand"), OfferState.Fired => L("sunuldu", "offered"), _ => "" };
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left };
            stack.Children.Add(new TextBlock { Text = list.Title, FontWeight = FontWeights.SemiBold });
            stack.Children.Add(new TextBlock { Text = (Settings.Language == "tr" ? list.TitleTr : $"{list.Items.Count} items") + (state.Length > 0 ? " · " + state : ""), FontSize = 11, Opacity = 0.75 });
            var open = new Button { Content = stack, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(10, 5, 10, 5) };
            if (current) open.SetResourceReference(Control.BackgroundProperty, "ActiveRow");
            if (ReferenceEquals(list, session.Offer)) open.SetResourceReference(Control.BorderBrushProperty, "Accent");
            open.Click += (_, _) => { session.Start(list); rendering = true; };
            ListPanel.Children.Add(open);
            if (session.ActiveTiming?.Rules.ContainsKey(list.Id) == true)
            {
                var managed = Text(L("Özel profil yönetiyor", "Managed by custom profile"), 11, true);
                managed.Margin = new Thickness(4, 0, 0, 8);
                ListPanel.Children.Add(managed);
            }
            else if (list.Trigger is { Phases.Count: > 0 })
            {
                string key = session.Profile!.Id + "|" + list.Id;
                var auto = new CheckBox { Content = L("kendiliğinden başlasın", "start by itself"), IsChecked = session.AutoStarts(list), FontSize = 11, Margin = new Thickness(4, 0, 0, 8) };
                auto.Click += (_, _) => { Settings.Choices.AutoStart[key] = auto.IsChecked == true; store.Save(); };
                ListPanel.Children.Add(auto);
            }
        }

        // hero
        var item = engine.Current?.Item;
        ListTitle.Text = engine.Checklist is { } c && engine.State != RunState.Stopped
            ? $"{c.Title}  •  {Math.Min(engine.Index + 1, engine.Items.Count)}/{engine.Items.Count}"
            : engine.Message.StartsWith("expired:") ? L("Checklist durduruldu: zamanı geçti, geç okunmaz.", "Stopped: its moment has passed.")
            : L("Aktif checklist yok", "No active checklist");
        ChallengeText.Text = item?.Challenge ?? (engine.State == RunState.AllSkipped ? AllSkippedText()
            : engine.State == RunState.Completed ? L("Checklist tamamlandı", "Checklist complete")
            : session.Profile is null ? L("Simülatörü aç veya “Örnek veri” sekmesinden dene", "Open the simulator or try the example data tab")
            : L("Soldan bir checklist seç veya hazır olmasını bekle", "Pick a checklist or wait until one is ready"));
        ChallengeText.FontSize = item is null ? 20 : 30;
        ResponseText.Text = item is null ? ""
            : item.Options.Count > 0 ? string.Join("  /  ", item.Options.Select(o => o.Response.ToUpperInvariant()))
            : item.Response.ToUpperInvariant();
        ReadingText.Text = ReadingLine();
        if (item is not null && Settings.Mode != CopilotMode.ReadOnly && voice.LoadedModel.Length > 0)
        {
            var phrases = item.Options.Count > 0
                ? item.Options.Select(option => voice.SayablePhrases(option.Accept.Prepend(option.Response)).FirstOrDefault()).OfType<string>()
                : voice.SayablePhrases(VoiceCommands.AcceptedFor(item)).Take(3);
            string examples = string.Join(" / ", phrases.Append(NumericReadbacks.Example(item.Readback)).OfType<string>());
            if (examples.Length > 0) ReadingText.Text += "\n" + L("Söyle · ", "Say · ") + examples;
        }
        ReadingText.Foreground = Theme.Brush(engine.Message is "mismatch" or "runway-data-review" or "altimeter-disagreement" ? "Danger"
            : (engine.Current is not null && engine.Advisory.Length > 0) || CurrentSimBriefHint()?.Warn == true ? "Warn"
            : engine.LastCheck is { State: CheckState.Met, Trusted: true } ? "Ok"
            : engine.LastCheck.State == CheckState.NotMet && engine.Current?.Readable == true ? "Warn" : "Text");
        HeardText.Text = heard + (item is { Note.Length: > 0 } ? "  " + item.Note : "");

        double progress = engine.State == RunState.Stopped || engine.Items.Count == 0 ? 0.0
            : engine.State == RunState.Completed ? 1.0
            : (double)engine.Items.Count(i => i.Done) / engine.Items.Count;
        UpdateHeroAnimations(progress, engine.State == RunState.Completed, $"{engine.Checklist?.Id}/{item?.Id}/{engine.State}");

        bool running = engine.State == RunState.Running;
        ConfirmButton.IsEnabled = running && Settings.Mode != CopilotMode.ReadOnly;
        SkipButton.IsEnabled = running;
        RepeatButton.IsEnabled = engine.Active;
        UndoButton.IsEnabled = engine.State != RunState.Stopped && engine.Items.Any(i => i.Done);
        HoldButton.IsEnabled = engine.Active;
        RestartButton.IsEnabled = engine.Checklist is not null;
        RestartButton.Content = L("Baştan", "Restart");
        HoldButton.Content = engine.State == RunState.Holding ? L("Devam et", "Resume") : L("Bekle", "Hold");
        StopButton.IsEnabled = engine.Active;
        TurnaroundButton.IsEnabled = !session.RadioPttHeld && session.CanStartNewLeg;
        MoreActionsButton.IsEnabled = UndoButton.IsEnabled || RestartButton.IsEnabled || StopButton.IsEnabled || TurnaroundButton.IsEnabled;

        ItemPanel.Children.Clear();
        if (engine.State != RunState.Stopped)
            for (int i = 0; i < engine.Items.Count; i++)
            {
                var run = engine.Items[i];
                var (mark, label, brush) = StatusLook(run);
                bool active = engine.Active && i == engine.Index;
                var row = new Grid { Margin = new Thickness(8, 5, 8, 5) };
                foreach (var width in new[] { new GridLength(26), new GridLength(1.4, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1.4, GridUnitType.Star) })
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
                var cells = new[]
                {
                    Text(mark, 15, false, FontWeights.Bold), Text(run.Item.Challenge.TrimEnd('?'), 15, run.Done), Text(run.Done ? run.Answer : run.Item.Options.Count > 0 ? string.Join(" / ", run.Item.Options.Select(o => o.Response)) : run.Item.Response, 15, run.Done, FontWeights.SemiBold),
                    Text(label + (run.Mismatch ? L(" — telemetri uyuşmadı!", " — telemetry disagreed!") : ""), 12)
                };
                cells[0].Foreground = Theme.Brush(brush);
                cells[3].Foreground = Theme.Brush(brush);
                for (int col = 0; col < cells.Length; col++) { Grid.SetColumn(cells[col], col); row.Children.Add(cells[col]); }
                var border = new Border { Child = row, BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(4), BorderBrush = Brushes.Transparent };
                if (active)
                {
                    border.SetResourceReference(Border.BackgroundProperty, "ActiveRow");
                    border.SetResourceReference(Border.BorderBrushProperty, "Accent");
                }
                ItemPanel.Children.Add(border);
            }

        RenderSignals();
        RenderCard();
        RenderExtensions();
        UpdateNotice(DateTimeOffset.UtcNow);
        RenderMini(DateTimeOffset.UtcNow);

        var status = new List<string> { $"CheckerenList v{LaunchControl.Version}", replay?.Status ?? loop?.Status ?? "" };
        if (Settings.ObserveAutomaticTiming) status.Add(L("Sessiz izleme açık", "Silent observation active"));
        if (ExtensionStatusNote(DateTimeOffset.UtcNow) is { Length: > 0 } extNote) status.Add(extNote);
        if (latest.SimVersion.Length > 0 && !latest.Replay) status.Add(latest.SimVersion);
        if (release?.State == ReleaseCheckState.NewRelease) status.Add(UpdateText() + L(" — Ayarlar'dan aç", " — see Settings"));
        if (speech.LastError.Length > 0) status.Add(L("Ses hatası: ", "Speech error: ") + speech.LastError);
        if (profileErrors.Count > 0) status.Add(L("Profil hatası: ", "Profile error: ") + string.Join("; ", profileErrors));
        if (bindings?.Failed.Count > 0) status.Add(L("Atanamayan tuş: ", "Key not available: ") + string.Join(", ", bindings.Failed));
        StatusText.Text = string.Join("   •   ", status.Where(s => s.Length > 0));
    }

    private void RenderMini(DateTimeOffset now)
    {
        if (mini is null) return;
        var engine = session.Engine;
        bool connected = latest.Usable(now) || latest.Connected && latest.Paused;
        var offer = connected ? session.Offer : null;
        var upcoming = connected ? session.UpcomingAutomaticChecklist : null;
        string next = offer is not null ? LF("Hazır: {0}", "Ready: {0}", offer.Title) :
            upcoming is not null ? LF("Beklenen: {0}", "Expected next: {0}", upcoming.Title) : "";
        string reading = !connected ? L("Simülatör bağlantısı bekleniyor", "Waiting for simulator data") :
            engine.State == RunState.Holding ? L("Beklemede · aynı maddeden devam", "On hold · resume from this item") :
            ReadingLine();
        if (next.Length > 0 && (offer is null || engine.Active))
            reading = reading.Length == 0 ? next : $"{next} · {reading}";
        string? ext = ExtensionStatusNote(now);
        string current = engine.Current is { } run ? MiniItemText(run.Item) :
            offer is not null ? LF("Hazır: {0} · ✓ ile başlat", "Ready: {0} · ✓ to start", offer.Title) :
            ext ?? (engine.State == RunState.AllSkipped ? AllSkippedText() :
                engine.State == RunState.Completed ? L("Checklist tamamlandı", "Checklist complete") :
                L("Hazır checklist yok", "No checklist ready"));
        if (engine.State == RunState.Completed && offer is null && connected && reading.Length == 0)
            reading = L("Hazır checklist yok", "No checklist ready");
        string header = (latest.Replay ? L("ÖRNEK VERİ · ", "EXAMPLE · ") : "") +
            (engine.Active ? engine.Checklist!.Title : PhaseName(session.Phase.Phase)) +
            (MicrophoneWanted ? " · " + MicrophoneState() : "");
        double miniProgress = engine.State == RunState.Stopped || engine.Items.Count == 0 ? 0.0
            : engine.State == RunState.Completed ? 1.0
            : (double)engine.Items.Count(i => i.Done) / engine.Items.Count;
        mini.Update(header, current, reading, connected ? MiniFeedback(now) : "",
            connected && !latest.Paused && ((engine.State == RunState.Running && Settings.Mode != CopilotMode.ReadOnly) || (!engine.Active && offer is not null)),
            engine.State, connected, offer is not null || ext is not null || engine.EclIncompleteAtFinish, now, miniProgress);
    }

    // ---------------- signal test ----------------

    private void BuildSignalRows()
    {
        signalRows.Clear();
        SignalPanel.Children.Clear();
        if (session.Profile is not { } profile)
        {
            SignalPanel.Children.Add(Text(L("Önce bir uçak profili gerekli.", "A profile is needed first."), 14, true));
            return;
        }
        SignalPanel.Children.Add(Text(profile.Notes, 12, true));
        foreach (var (name, definition) in profile.Signals)
        {
            var value = Text("", 18, false, FontWeights.Bold);
            var trust = new Button { MinWidth = 170, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0) };
            string signal = name;
            trust.Click += (_, _) =>
            {
                if (latest.Replay || !latest.Connected) return;
                string key = Verifier.TrustKey(profile, latest.Sim, signal);
                store.Set(key, !store.IsConfirmed(key));
                rendering = true;
            };
            var left = new StackPanel();
            left.Children.Add(Text(definition.Label, 14, false, FontWeights.SemiBold));
            left.Children.Add(Text($"MSFS: {(definition.Msfs is null ? "—" : definition.Msfs.Var)}    X-Plane: {(definition.Xplane is null ? "—" : definition.Mapping(SimKind.XPlane12))}", 12, true));
            left.Children.Add(Text(definition.Evidence, 11, true));
            var grid = new Grid { Margin = new Thickness(10, 7, 10, 7) };
            foreach (var width in new[] { new GridLength(1, GridUnitType.Star), new GridLength(220), GridLength.Auto })
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            Grid.SetColumn(value, 1);
            Grid.SetColumn(trust, 2);
            grid.Children.Add(left);
            grid.Children.Add(value);
            grid.Children.Add(trust);
            var border = new Border { Child = grid, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 6, 0, 0) };
            border.SetResourceReference(Border.BackgroundProperty, "Surface");
            SignalPanel.Children.Add(border);
            signalRows.Add((name, value, trust));
        }
    }

    private void RenderSignals()
    {
        if (session.Profile is not { } profile) return;
        foreach (var (name, value, trust) in signalRows)
        {
            double? reading = latest.Read(name, DateTimeOffset.UtcNow);
            if (reading is { } r && !latest.Replay)
            {
                if (!seenValues.TryGetValue(name + latest.Sim, out var set)) seenValues[name + latest.Sim] = set = [];
                if (set.Count < 12) set.Add(Math.Round(r, 2));
            }
            var seen = seenValues.GetValueOrDefault(name + latest.Sim);
            value.Text = reading is { } v ? FormattableString.Invariant($"{v:0.##}") + (seen is { Count: > 1 } ? "  [" + string.Join(" ", seen.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture))) + "]" : "") : "—";
            bool confirmed = latest.Connected && !latest.Replay && store.IsConfirmed(Verifier.TrustKey(profile, latest.Sim, name));
            trust.Content = latest.Replay ? L("Örnek veri", "Example data")
                : confirmed ? L("✓ Doğrulandı (geri al)", "✓ Confirmed (undo)") : L("Doğru çalışıyor", "Works correctly");
            trust.IsEnabled = latest.Connected && !latest.Replay && (confirmed || seen is { Count: >= 2 });
        }
    }

    // ---------------- history and recordings ----------------

    private void RenderHistory()
    {
        HistoryPanel.Children.Clear();
        HistoryPanel.Children.Add(Text(L("Bu oturum. Tüm kayıtlar: ", "This session. All logs: ") + AppPaths.History, 12, true));
        foreach (var entry in history.AsEnumerable().Reverse().Take(300))
        {
            string status = entry.Status switch
            {
                "Verified" => L("telemetriyle doğrulandı", "verified by telemetry"),
                "PilotVoice" => L("pilot onayladı (ses)", "pilot (voice)"),
                "PilotManual" => L("pilot onayladı", "pilot"),
                "ReadAloud" => L("yalnız okundu", "read only"),
                "Skipped" => L("atlandı", "skipped"),
                "Undone" => L("geri alındı", "undone"),
                "Reopened" => L("durum değişti, yeniden açıldı", "re-opened"),
                _ => entry.Status
            };
            HistoryPanel.Children.Add(Text($"{entry.Time.ToLocalTime():HH:mm:ss}  {entry.Checklist} · {entry.Challenge}  →  {status}" +
                (entry.Mismatch ? L("  (TELEMETRİ UYUŞMADI)", "  (TELEMETRY DISAGREED)") : "") + NoDataText(entry.NoData) +
                (entry.Reading.Length > 0 ? "  [" + entry.Reading + "]" : "") + (entry.Replay ? L("  · örnek veri", "  · example") : "  · " + entry.Sim)));
        }
    }

    private List<RecordingLine> ScopedLines()
    {
        string? tag = SoundScope.SelectedItem is ComboBoxItem { Tag: string id } ? id : null;
        if (tag == "__missing__")
            return RecordingList.Build(session.Profiles).Where(l => speech.OwnRecording(l.AudioId) is null).ToList();
        return RecordingList.Build(session.Profiles, tag);
    }

    private List<(string Value, string Label)> VoiceProfileChoices()
    {
        var list = new List<(string Value, string Label)>
        {
            ("", L("Eren Çevik (Varsayılan)", "Eren Çevik (Default)"))
        };
        foreach (var custom in VoiceProfileManager.ListCustomProfiles())
            list.Add((custom, custom));
        return list;
    }

    private void SyncVoiceProfileToolbar()
    {
        bool prevFilling = filling;
        filling = true;
        try
        {
            if (Settings.VoiceProfile.Length > 0 && VoiceProfileManager.TryGetCustomFolder(Settings.VoiceProfile) is null)
            {
                Settings.VoiceProfile = "";
                store.Save();
            }
            VoiceProfileBox.Items.Clear();
            foreach (var (val, label) in VoiceProfileChoices())
            {
                var item = new ComboBoxItem { Content = label, Tag = val };
                VoiceProfileBox.Items.Add(item);
                if (val == Settings.VoiceProfile) VoiceProfileBox.SelectedItem = item;
            }
            if (VoiceProfileBox.SelectedIndex < 0 && VoiceProfileBox.Items.Count > 0)
                VoiceProfileBox.SelectedIndex = 0;

            bool isCustom = speech.IsCustomVoiceProfile;
            DeleteVoiceProfileBtn.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            VoiceFallbackCheck.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            VoiceFallbackCheck.IsChecked = Settings.CustomProfileFallbackToDefault;
        }
        finally
        {
            filling = prevFilling;
        }
    }

    private void SelectVoiceProfile(string profileId)
    {
        Settings.VoiceProfile = profileId;
        store.Save();
        RenderSounds();
        BuildSettings();
    }

    private string? PromptNewVoiceProfile(string? suggested = null)
    {
        var win = new Window
        {
            Title = L("Yeni Ses Profili Oluştur", "Create New Voice Profile"),
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
        win.SetResourceReference(BackgroundProperty, "Bg");
        win.SetResourceReference(ForegroundProperty, "Text");

        var stack = new StackPanel { Margin = new Thickness(18) };
        stack.Children.Add(Text(L(
            "Kendi ses kayıtların için bir profil adı gir (varsayılan Eren Çevik seslerine dokunulmaz):",
            "Enter a name for your custom voice pack (default Eren Çevik recordings stay untouched):"), 13));
        var box = new TextBox
        {
            Text = suggested ?? L("Kendi Sesim", "My Voice"),
            Margin = new Thickness(0, 10, 0, 12),
            Padding = new Thickness(6, 4, 6, 4)
        };
        box.SelectAll();
        stack.Children.Add(box);

        string? result = null;
        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var create = new Button { Content = L("Oluştur", "Create"), FontWeight = FontWeights.Bold, Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = L("İptal", "Cancel"), Padding = new Thickness(12, 4, 12, 4), IsCancel = true };
        create.Click += (_, _) =>
        {
            try
            {
                result = VoiceProfileManager.CreateProfile(box.Text);
                win.DialogResult = true;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(win, ex.Message, "CheckerenList");
            }
        };
        row.Children.Add(create);
        row.Children.Add(cancel);
        stack.Children.Add(row);
        win.Content = stack;
        win.Loaded += (_, _) => box.Focus();
        return win.ShowDialog() == true ? result : null;
    }

    private bool EnsureCustomProfileForRecording()
    {
        if (speech.IsCustomVoiceProfile || Settings.RecordingsFolder.Length > 0) return true;
        if (PromptNewVoiceProfile() is not { } created) return false;
        SelectVoiceProfile(created);
        return true;
    }

    private void OpenVoiceStudio(int startIndex, RecordingLine? specificLine = null)
    {
        if (!EnsureCustomProfileForRecording()) return;
        var lines = ScopedLines();
        if (lines.Count == 0) lines = RecordingList.Build(session.Profiles);
        if (lines.Count == 0) return;
        if (specificLine is not null)
        {
            int found = lines.FindIndex(l => l.AudioId == specificLine.AudioId);
            if (found >= 0) startIndex = found;
        }
        studioOpen = true;
        try
        {
            voice.Stop();
            var dlg = new StudioRecorderDialog(this, Settings, speech, lines, startIndex, RenderSounds);
            dlg.ShowDialog();
        }
        finally { studioOpen = false; }
        RenderSounds();
    }

    private void ExportVoiceProfileZip()
    {
        string baseName = speech.IsCustomVoiceProfile ? Settings.VoiceProfile : "Eren_Cevik";
        var dialog = new SaveFileDialog
        {
            FileName = $"CheckerenList-Ses-{VoiceProfileManager.SanitizeName(baseName)}.zip",
            Filter = "ZIP|*.zip"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            int count = VoiceProfileManager.ExportZip(Settings.VoiceProfile, dialog.FileName, Settings.Language);
            MessageBox.Show(this,
                LF("✓ {0} ses kaydı ZIP paketine aktarıldı:\n{1}",
                  "✓ Exported {0} voice recordings to:\n{1}", count, dialog.FileName),
                "CheckerenList");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "CheckerenList");
        }
    }

    private void ImportVoiceProfileZip()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "ZIP|*.zip",
            Title = L("Paylaşılan Ses Profili ZIP Paketini Seç", "Select Voice Profile ZIP Pack")
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var allowed = RecordingList.Build(session.Profiles).Select(l => l.AudioId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var (profileId, count) = VoiceProfileManager.ImportZip(dialog.FileName, allowed, language: Settings.Language);
            SelectVoiceProfile(profileId);
            MessageBox.Show(this,
                LF("✓ “{0}” ses profili yüklendi ({1} kayıt).",
                  "✓ Imported voice profile “{0}” ({1} recordings).", profileId, count),
                "CheckerenList");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "CheckerenList");
        }
    }

    private void DeleteActiveVoiceProfile()
    {
        if (!speech.IsCustomVoiceProfile) return;
        string target = Settings.VoiceProfile;
        if (MessageBox.Show(this,
                LF("“{0}” ses profili ve içindeki kayıtların tümü silinsin mi?\n(Varsayılan Eren Çevik seslerine dokunulmaz.)",
                  "Delete voice profile “{0}” and all its recordings?\n(Default Eren Çevik recordings are untouched.)", target),
                "CheckerenList", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            VoiceProfileManager.DeleteProfile(target);
            SelectVoiceProfile("");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "CheckerenList");
        }
    }

    private void RenderSounds()
    {
        SyncVoiceProfileToolbar();
        SoundPanel.Children.Clear();
        List<RecordingLine> lines;
        try { lines = ScopedLines(); }
        catch (InvalidDataException e) { SoundSummary.Text = e.Message; return; }
        int ownCount = lines.Count(l => speech.OwnRecording(l.AudioId) is not null);
        int missing = lines.Count - ownCount;
        string fallbackNote = speech.IsCustomVoiceProfile
            ? (Settings.CustomProfileFallbackToDefault
                ? L("eksikleri Eren'in sesi okuyor", "unrecorded lines use Eren's voice")
                : L("eksikleri yerel Windows sesi okuyor", "unrecorded lines use Windows voice"))
            : L("eksikleri yerel Windows sesi okuyor", "missing lines use Windows voice");
        SoundSummary.Text = L(
            $"{lines.Count} cümlenin {ownCount} tanesi bu profilde kayıtlı, {missing} tanesi eksik ({fallbackNote}). Klasör: {speech.RecordingsFolder}",
            $"{ownCount} of {lines.Count} recorded in this profile; {missing} unrecorded ({fallbackNote}). Folder: {speech.RecordingsFolder}");
        int number = 0;
        for (int idx = 0; idx < lines.Count; idx++)
        {
            var line = lines[idx];
            int capturedIdx = idx;
            bool have = speech.OwnRecording(line.AudioId) is not null;
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var play = new Button { Content = L("Dinle", "Play"), MinHeight = 24, Padding = new Thickness(10, 1, 10, 1), Margin = new Thickness(0, 0, 4, 0) };
            var rec = new Button { Content = L("● Kaydet", "● Record"), MinHeight = 24, Padding = new Thickness(10, 1, 10, 1), Margin = new Thickness(0, 0, 6, 0) };
            var current = line;
            play.Click += (_, _) => speech.Say(new SpeechLine(current.AudioId, current.Text));
            rec.Click += (_, _) => OpenVoiceStudio(capturedIdx, current);
            row.Children.Add(play);
            row.Children.Add(rec);
            var text = Text($"{++number,3}.  {(have ? "✓" : L("eksik", "missing")),-6}  {line.FileName,-32}  “{line.Text}”  ({line.Kind}){(line.Note.Length > 0 ? " — " + line.Note : "")}", 13, !have);
            row.Children.Add(text);
            SoundPanel.Children.Add(row);
        }
    }

    private void ExportRecordingList()
    {
        var lines = ScopedLines();
        var dialog = new SaveFileDialog { FileName = "CheckerenList-kayit-listesi.md", Filter = "Markdown|*.md" };
        if (dialog.ShowDialog(this) == true) File.WriteAllText(dialog.FileName, RecordingList.ToMarkdown(lines, speech.RecordingsFolder));
    }

    private void ImportRecordings()
    {
        if (!EnsureCustomProfileForRecording()) return;
        var dialog = new OpenFileDialog { Filter = "WAV|*.wav", Multiselect = true, Title = L("Audacity'den numarayla dışa aktarılan dosyaların tümünü seç", "Select all numbered exports") };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var plan = RecordingList.PlanImport(dialog.FileNames, ScopedLines());
            int existing = plan.Count(p => File.Exists(Path.Combine(speech.RecordingsFolder, p.TargetName)));
            string preview = string.Join("\n", plan.Take(4).Select(p => Path.GetFileName(p.Source) + " → " + p.TargetName));
            if (MessageBox.Show(this, $"{plan.Count} dosya kopyalanacak, {existing} mevcut kayıt .eski olarak saklanacak.\n\n{preview}\n…", "CheckerenList", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            Directory.CreateDirectory(speech.RecordingsFolder);
            foreach (var (source, targetName) in plan)
            {
                string target = Path.Combine(speech.RecordingsFolder, targetName);
                if (File.Exists(target)) File.Move(target, target + $".{DateTime.Now:yyyyMMdd-HHmmss}.eski");
                File.Copy(source, target);
            }
            RenderSounds();
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "CheckerenList");
        }
    }

    // ---------------- settings ----------------

    private System.Windows.Threading.DispatcherTimer? joystickAssign;

    private string JoystickText(string value) => CheckerenList.Core.JoystickButton.Parse(value) is { } b
        ? $"{Joysticks.Name(b.Vendor, b.Product)}  •  {L("düğme", "button")} {b.Button}"
        : L("Atanmadı (isteğe bağlı)", "Not assigned (optional)");

    /// <summary>One function on a yoke, throttle or stick button: push-to-talk, confirm or hold.</summary>
    private void JoystickRow(Action<string, FrameworkElement> addRow, string label, Func<string> get, Action<string> set)
    {
        var shown = new TextBlock { Text = JoystickText(get()), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var assign = new Button { Content = L("Düğme ata", "Assign button"), Margin = new Thickness(6, 0, 0, 0) };
        var clear = new Button { Content = "✕", Margin = new Thickness(6, 0, 0, 0) };
        void Save(string value)
        {
            joystickAssign?.Stop();
            // One button does one thing.
            if (value.Length > 0 && value != get())
            {
                if (Settings.JoystickPtt == value) Settings.JoystickPtt = "";
                if (Settings.JoystickRadioPtt == value) Settings.JoystickRadioPtt = "";
                if (Settings.JoystickConfirm == value) Settings.JoystickConfirm = "";
                if (Settings.JoystickHold == value) Settings.JoystickHold = "";
            }
            set(value);
            store.Save();
            rendering = true;
            BuildSettings();
        }
        assign.Click += (_, _) =>
        {
            joystickAssign?.Stop();
            var capture = new CheckerenList.Core.JoystickCapture();
            var first = joysticks.ReadAll();
            if (first.Count == 0)
            {
                shown.Text = L("Joystick bulunamadı. Takılı olduğundan emin olup yeniden dene.", "No controller found. Plug it in and try again.");
                return;
            }
            capture.Observe(first);
            assign.Content = L("Bekliyor…", "Waiting…");
            shown.Text = L("Şimdi kullanacağın düğmeye bas (10 saniye).", "Now press the button you want (10 seconds).");
            var until = DateTime.UtcNow.AddSeconds(10);
            joystickAssign = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            joystickAssign.Tick += (_, _) =>
            {
                if (capture.Observe(joysticks.ReadAll()) is { } pressed) Save(pressed.ToString());
                else if (DateTime.UtcNow > until) Save(get());
            };
            joystickAssign.Start();
        };
        clear.Click += (_, _) => Save("");
        var dock = new DockPanel();
        DockPanel.SetDock(clear, Dock.Right);
        DockPanel.SetDock(assign, Dock.Right);
        dock.Children.Add(clear);
        dock.Children.Add(assign);
        dock.Children.Add(shown);
        addRow(label, dock);
    }

    private void JoystickRows(Action<string, FrameworkElement> addRow, StackPanel targetPanel)
    {
        joystickAssign?.Stop();
        JoystickRow(addRow, L("Joystick bas-konuş", "Controller push-to-talk"), () => Settings.JoystickPtt, v => Settings.JoystickPtt = v);
        JoystickRow(addRow, L("Joystick Onayla", "Controller confirm"), () => Settings.JoystickConfirm, v => Settings.JoystickConfirm = v);
        JoystickRow(addRow, L("Joystick Bekle / devam", "Controller hold / resume"), () => Settings.JoystickHold, v => Settings.JoystickHold = v);
        JoystickRow(addRow, L("Joystick telsiz PTT", "Controller radio PTT"), () => Settings.JoystickRadioPtt, v => Settings.JoystickRadioPtt = v);
        targetPanel.Children.Add(Text(L("Cihaz başına 128 düğmeye kadar. Telsiz PTT için telsiz istemcindeki aynı düğmeyi seç. Devam etmek için Bekle / devam düğmesine bas.",
            "Up to 128 buttons per device. For radio PTT, assign the same button as in your radio client. Use Hold / resume to continue."), 12, true));
    }

    private bool showAdvancedSettings;

    private void ApplyTabVisibility()
    {
        var adv = Settings.ShowAdvancedTabs ? Visibility.Visible : Visibility.Collapsed;
        TabSignals.Visibility = adv;
        TabHistory.Visibility = adv;
        TabSounds.Visibility = adv;
        TabReplay.Visibility = options.Replay is not null ? Visibility.Visible : adv;
        if (options.Tab is { } tab)
        {
            if (tab.Equals("sounds", StringComparison.OrdinalIgnoreCase)) TabSounds.Visibility = Visibility.Visible;
        }
        if (Tabs.SelectedItem is TabItem { Visibility: Visibility.Collapsed })
            Tabs.SelectedItem = TabChecklist;
    }

    private void BuildSettings()
    {
        SettingsPanel.Children.Clear();
        var targetPanel = SettingsPanel;
        void Header(string text) { var t = Text(text, 16, false, FontWeights.Bold); t.Margin = new Thickness(0, 14, 0, 4); targetPanel.Children.Add(t); }
        void Row(string label, FrameworkElement control)
        {
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(470) });
            var name = Text(label);
            name.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            grid.Children.Add(name);
            grid.Children.Add(control);
            targetPanel.Children.Add(grid);
        }
        ComboBox Choice(IEnumerable<(string Value, string Label)> items, string selected, Action<string> apply)
        {
            var box = new ComboBox();
            foreach (var (value, label) in items)
            {
                var entry = new ComboBoxItem { Content = label, Tag = value };
                box.Items.Add(entry);
                if (value == selected) box.SelectedItem = entry;
            }
            if (box.SelectedIndex < 0 && box.Items.Count > 0) box.SelectedIndex = 0;
            box.SelectionChanged += (_, _) => { if (box.SelectedItem is ComboBoxItem { Tag: string v }) { apply(v); store.Save(); rendering = true; } };
            return box;
        }
        CheckBox Toggle(string text, bool value, Action<bool> apply)
        {
            var box = new CheckBox { Content = text, IsChecked = value };
            box.Click += (_, _) => { apply(box.IsChecked == true); store.Save(); rendering = true; };
            return box;
        }
        FrameworkElement PathRow(string current, Action pick)
        {
            var dock = new DockPanel();
            var button = new Button { Content = L("Seç…", "Browse…"), Margin = new Thickness(8, 0, 0, 0) };
            button.Click += (_, _) => pick();
            DockPanel.SetDock(button, Dock.Right);
            dock.Children.Add(button);
            var text = Text(current, 12, true);
            text.VerticalAlignment = VerticalAlignment.Center;
            dock.Children.Add(text);
            return dock;
        }
        void KeyRow(string action, string label)
        {
            var dock = new DockPanel();
            var clear = new Button { Content = "✕", Margin = new Thickness(6, 0, 0, 0) };
            var box = new TextBox { Text = Settings.Bindings.GetValueOrDefault(action, ""), IsReadOnly = true, ToolTip = L("Tıkla ve tuşa bas", "Click and press a key"), VerticalContentAlignment = VerticalAlignment.Center };
            void Assign(string text)
            {
                if (text.Length == 0) Settings.Bindings.Remove(action); else Settings.Bindings[action] = text;
                box.Text = text;
                bindings?.Apply(Settings.Bindings);
                store.Save();
                rendering = true;
            }
            box.PreviewKeyDown += (_, e) =>
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                e.Handled = true;
                if (key == Key.Tab) return;
                if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift)
                {
                    if (action == Bindings.RadioPtt) Assign(key.ToString());
                    return;
                }
                var mods = Keyboard.Modifiers;
                Assign((mods.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (mods.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (mods.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + key);
            };
            clear.Click += (_, _) => Assign("");
            DockPanel.SetDock(clear, Dock.Right);
            dock.Children.Add(clear);
            dock.Children.Add(box);
            Row(label, dock);
        }

        Header(L("Hızlı kurulum", "Quick setup"));
        Row(L("Dil", "Language"), Choice(I18n.Languages.Select(l => (l.Code, l.NativeName)), Settings.Language, v => { Settings.Language = v; Dispatcher.BeginInvoke(ApplyLanguage); }));
        Row(L("Tema", "Theme"), Choice([("night", L("Gece", "Night")), ("day", L("Gündüz", "Day"))], Settings.DayTheme ? "day" : "night", v => { Settings.DayTheme = v == "day"; Theme.Apply(Settings.DayTheme); }));
        var quickInputs = VoiceInput.Devices().Select(d => (Value: d.Name, Label: d.Name))
            .Prepend((Value: "", Label: L("Windows varsayılanı", "Windows default"))).ToList();
        if (Settings.InputDevice.Length > 0 && !quickInputs.Any(d => d.Value == Settings.InputDevice))
            quickInputs.Add((Settings.InputDevice, Settings.InputDevice + L(" · Bağlı değil", " · Disconnected")));
        Row(L("Mikrofon", "Microphone"), Choice(quickInputs, Settings.InputDevice, v => { Settings.InputDevice = v; voice.Stop(); }));
        Row(L("Ses çıkışı", "Output device"), Choice(SpeechService.OutputDevices().Select(d => (d.Name, d.Name)).Prepend(("", L("Windows varsayılanı", "Windows default"))), Settings.OutputDevice, v => Settings.OutputDevice = v));
        var quickVolume = new Slider { Minimum = 0, Maximum = VolumeBoost.Maximum, Value = Settings.Volume, TickFrequency = 0.05, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        var volumePercent = Text($"%{quickVolume.Value * 100:0}");
        volumePercent.MinWidth = 48;
        volumePercent.TextAlignment = TextAlignment.Right;
        quickVolume.ValueChanged += (_, _) => { Settings.Volume = quickVolume.Value; volumePercent.Text = $"%{quickVolume.Value * 100:0}"; };
        var volumeRow = new DockPanel();
        DockPanel.SetDock(volumePercent, Dock.Right);
        volumeRow.Children.Add(volumePercent);
        volumeRow.Children.Add(quickVolume);
        Row(L("Ses seviyesi", "Volume"), volumeRow);
        Row(L("Bas-konuş", "Push-to-talk"), Toggle(L("Bas-konuş (ATC/telsiz konuşması onay sayılmaz)", "Push-to-talk (recommended)"), Settings.PushToTalk, v => Settings.PushToTalk = v));
        KeyRow("ptt", L("Bas-konuş tuşu", "Push-to-talk key"));
        Row(L("Ses onayı", "Voice confirmation"), Choice(
        [
            (nameof(VoiceStrictness.Relaxed), L("Rahat (varsayılan)", "Relaxed (default)")),
            (nameof(VoiceStrictness.Normal), L("Normal", "Normal")),
            (nameof(VoiceStrictness.Strict), L("Sıkı (yalnızca beklenen yanıt)", "Strict (expected answer only)"))
        ], Settings.VoiceStrictness.ToString(), v => { Settings.VoiceStrictness = Enum.Parse<VoiceStrictness>(v); BuildSettings(); }));
        targetPanel.Children.Add(Text(Settings.VoiceStrictness switch
        {
            VoiceStrictness.Relaxed => L("Bas-konuş basılıyken söylediğin her şey açık maddeyi onaylar; “no”, “negative”, “wait”, “hold” ve komutlar hariç. Checklist için “start” ya da adının bir kısmı yeter. Uçaktan okunan konum uymuyorsa yine uyarır. Bas-konuş kapalıysa Normal gibi davranır.",
                "With push-to-talk held, anything you say confirms the open item, except “no”, “negative”, “wait”, “hold” and commands. “start” or part of the name opens a checklist. A cockpit position that does not match still warns. Without push-to-talk it behaves like Normal."),
            VoiceStrictness.Normal => L("Aktif maddede komut, olumsuz söz veya ters konum söylenmediği sürece yanıtın onay sayılır.",
                "During an active item your answer confirms it unless it is a command, a refusal or the opposite position."),
            _ => L("Yalnızca beklenen yanıtlar kabul edilir.", "Only the expected answers are accepted.")
        }, 12, true));
        KeyRow("confirm", L("Onayla tuşu", "Confirm key"));
        Row(L("Köşe bildirimi", "Corner notification"), Toggle(L("Sağ üstte bildirim göster (soru ve beklenen yanıt)", "Show at top right (question and expected answer)"), Settings.CornerNotice, v => Settings.CornerNotice = v));
        Row(L("Kokpit onay sesi", "Cockpit chime"), Toggle(L("Onayda ve checklist bitince hafif EFB sesi çal", "Play subtle EFB tone on confirm and completion"), Settings.CockpitChime, v => Settings.CockpitChime = v));
        var enabled = options.Isolated ? [] : LaunchControl.EnabledFiles();
        var withMsfs = new CheckBox
        {
            Content = L("MSFS açılınca CheckerenList de açılsın (2020 ve 2024)", "Start CheckerenList with MSFS (2020 and 2024)"),
            IsChecked = enabled.Count > 0, IsEnabled = !options.Isolated && !LaunchControl.IsBuildOutput
        };
        withMsfs.Click += (_, _) =>
        {
            var result = MsfsStartup.ApplyFiles(MsfsStartup.DiscoverFiles(), LaunchControl.Executable, withMsfs.IsChecked == true);
            if (result.Errors.Count > 0) MessageBox.Show(this, string.Join("\n", result.Errors), "CheckerenList");
            BuildSettings();
        };
        Row("MSFS", withMsfs);
        Row(L("MSFS kapanınca", "When MSFS closes"), Toggle(
            L("MSFS'in başlattığı kopya kendiliğinden kapansın (elle açılan kalır)",
              "Close the copy MSFS started (manual starts stay open)"),
            Settings.CloseWithSimulator, v => Settings.CloseWithSimulator = v));
        var quickPractice = new Button { Content = L("İlk uçuş provasını aç", "Open first-flight practice"), HorizontalAlignment = HorizontalAlignment.Left };
        quickPractice.Click += (_, _) => StartFirstFlightPractice();
        Row(L("Ses ve tuş provası", "Practice"), quickPractice);
        Row(L("Gelişmiş sekmeler", "Advanced tabs"), Toggle(L("Sinyaller, Geçmiş, Sesler ve Örnek veri sekmelerini göster", "Show Signals, History, Sounds and Example data tabs"), Settings.ShowAdvancedTabs, v =>
        {
            Settings.ShowAdvancedTabs = v;
            ApplyTabVisibility();
        }));

        var advancedPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        var advancedHeader = Text(L("Gelişmiş ayarlar (SimBrief, Kneeboard, İnterkom, Tuşlar, Simülatör…)", "Advanced settings (SimBrief, Kneeboard, Intercom, Keys, Simulator…)"), 14, false, FontWeights.SemiBold);
        var advancedExpander = new Expander
        {
            Header = advancedHeader,
            IsExpanded = showAdvancedSettings,
            Content = advancedPanel
        };
        advancedExpander.SetResourceReference(Control.ForegroundProperty, "Text");
        advancedExpander.Expanded += (_, _) => showAdvancedSettings = true;
        advancedExpander.Collapsed += (_, _) => showAdvancedSettings = false;
        var advancedBox = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 14, 0, 8),
            Child = advancedExpander
        };
        advancedBox.SetResourceReference(Border.BackgroundProperty, "Surface");
        advancedBox.SetResourceReference(Border.BorderBrushProperty, "Border");
        SettingsPanel.Children.Add(advancedBox);
        targetPanel = advancedPanel;

        Header(L("Pencere davranışı", "Window behaviour"));
        Row(L("Pencerenin çarpısı", "The window's X"), Choice([("tray", L("Tepsiye (saatin yanına) indir", "Hide next to the clock")), ("quit", L("Programdan çık", "Quit the program"))],
            Settings.CloseToTray ? "tray" : "quit", v => Settings.CloseToTray = v == "tray"));
        Row(L("Pencere", "Window"), Toggle(L("Ana pencere her zaman üstte", "Keep main window on top"), Settings.AlwaysOnTop, v => { Settings.AlwaysOnTop = v; Topmost = v; }));

        Header("Mini HUD");
        var hudSampleText = Text("", 13);
        hudSampleText.Margin = new Thickness(12, 8, 12, 8);
        var hudSample = new Border { Child = hudSampleText, MinHeight = 38, CornerRadius = new CornerRadius(5) };
        var activeSample = new CheckBox { Content = L("Aktif checklist önizlemesi", "Preview an active checklist") };
        var opacity = new Slider { Minimum = 20, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true,
            Value = Settings.MiniHudOpacity * 100 };
        var opacityValue = Text("", 12);
        var opacityRow = new DockPanel();
        opacityValue.MinWidth = 44;
        DockPanel.SetDock(opacityValue, Dock.Right);
        opacityRow.Children.Add(opacityValue);
        opacityRow.Children.Add(opacity);
        void PreviewHud()
        {
            bool active = activeSample.IsChecked == true;
            var look = MiniHudAppearance.Evaluate(Settings.MiniHudMode, Settings.MiniHudOpacity, active, hover: false);
            var surface = (SolidColorBrush)Theme.Brush("Surface");
            hudSample.Background = new SolidColorBrush(surface.Color) { Opacity = look.Visible ? look.BackgroundOpacity : 0 };
            hudSampleText.Text = !look.Visible ? L("Beklemede gizli", "Hidden while idle") :
                active ? L("Before start · Parking brake?", "Before start · Parking brake?") :
                L("Seyir · hazır checklist yok", "Cruise · no checklist ready");
            opacityValue.Text = $"{Settings.MiniHudOpacity:P0}";
            RenderMini(DateTimeOffset.UtcNow);
        }
        Row(L("Görünüm modu", "Display mode"), Choice(
            [(nameof(MiniHudMode.Smart), L("Akıllı", "Smart")), (nameof(MiniHudMode.Fixed), L("Sabit", "Fixed")),
                (nameof(MiniHudMode.WhenNeeded), L("Yalnız gerektiğinde", "Only when needed"))],
            Settings.MiniHudMode.ToString(), v => { Settings.MiniHudMode = Enum.Parse<MiniHudMode>(v); PreviewHud(); }));
        Row(L("Arka plan opaklığı", "Background opacity"), opacityRow);
        Row(L("Onay kaynağı", "Confirmation source"), Toggle(
            L("Madde geçince onay kaynağını kısaca göster", "Briefly show how an item was confirmed"),
            Settings.MiniHudConfirmFeedback, v => Settings.MiniHudConfirmFeedback = v));
        Row("", activeSample);
        Row(L("Önizleme", "Preview"), hudSample);
        opacity.ValueChanged += (_, _) => { Settings.MiniHudOpacity = opacity.Value / 100; store.Save(); PreviewHud(); };
        activeSample.Click += (_, _) => PreviewHud();
        PreviewHud();

        Header(L("Prova ve sessiz izleme", "Practice and silent observation"));
        var practiceButton = new Button { Content = L("İlk uçuş provasını aç", "Open first-flight practice") };
        practiceButton.Click += (_, _) => StartFirstFlightPractice();
        Row(L("Ses ve onay tuşu", "Voice and Confirm input"), practiceButton);
        Row(L("Sessiz izleme", "Silent observation"), Toggle(
            L("Otomatik checklist kararlarını yalnız uçuş günlüğüne yaz",
                "Log automatic checklist decisions silently"),
            Settings.ObserveAutomaticTiming, value =>
            {
                Settings.ObserveAutomaticTiming = value;
                session.SetObserveAutomaticTiming(value);
            }));

        Header(L("Bildirim modu", "Corner notification"));
        Row(L("Bildirim", "Notification"), Toggle(L("Sağ üstte bildirim göster: okunan madde ve söylemen gereken", "Show at the top right: what is read and what to say"),
            Settings.CornerNotice, v => Settings.CornerNotice = v));
        var monitors = new List<(string Value, string Label)> { ("", L("Ana ekranı izle (varsayılan)", "Follow primary display (default)")) };
        var displays = NoticeDisplay.Connected();
        var preferredDisplay = NoticeDisplay.Find(Settings.CornerNoticeMonitor, displays);
        if (preferredDisplay is not null && preferredDisplay.Key != Settings.CornerNoticeMonitor)
        {
            Settings.CornerNoticeMonitor = preferredDisplay.Key;
            store.Save();
        }
        foreach (var screen in displays.OrderByDescending(s => s.Primary).ThenBy(s => s.DeviceName))
        {
            string device = screen.DeviceName;
            const string prefix = @"\\.\DISPLAY";
            string label = device.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? L("Ekran ", "Display ") + device[prefix.Length..] : device;
            label += $" · {screen.Bounds.Width} × {screen.Bounds.Height}";
            if (screen.Primary) label += L(" · Ana ekran", " · Primary");
            monitors.Add((screen.Key, label));
        }
        if (Settings.CornerNoticeMonitor.Length > 0 && !monitors.Any(m => m.Value == Settings.CornerNoticeMonitor))
            monitors.Add((Settings.CornerNoticeMonitor, L("Seçilen ekran bağlı değil · Ana ekran kullanılıyor", "Selected display disconnected · Using primary display")));
        Row(L("Bildirim ekranı", "Notification display"), Choice(monitors, Settings.CornerNoticeMonitor, v =>
        {
            Settings.CornerNoticeMonitor = v;
            noticeWindow?.SetMonitor(v);
        }));
        var tryIt = new Button { Content = L("Kartı göster ve taşı", "Show and move card"), HorizontalAlignment = HorizontalAlignment.Left };
        tryIt.Click += (_, _) => ShowSampleNotice();
        Row("", tryIt);
        Row("", Text(L("Yalnız checklist varken görünür; tıklamalar arkasına geçer, simden odağı almaz. Simülatör pencereli ya da kenarlıksız tam ekran olmalı; VR'da görünmez.",
            "Visible only while there is a checklist; clicks go through it and it takes no focus. The sim must be windowed or borderless; not visible in VR."), 12, true));

        Header(L("Checklist profilleri", "Checklist profiles"));
        var timingEditor = new Button { Content = L("Özel profil düzenleyicisi", "Custom profile editor"), HorizontalAlignment = HorizontalAlignment.Left };
        timingEditor.Click += (_, _) => OpenTimingEditor();
        Row(L("Özel zamanlama", "Custom timing"), timingEditor);
        Row(L("Tek motor taksi", "Single-engine taxi"), Toggle(
            L("Tek motor taksiye izin ver (Airbus After start ve Boeing Before taxi tek motorla ilerleyebilir)",
              "Allow single-engine taxi (Airbus After start and Boeing Before taxi can proceed on one engine)"),
            Settings.SingleEngineTaxi, v =>
            {
                Settings.SingleEngineTaxi = v;
                session.SetSingleEngineTaxi(v);
                Log.Flight("single-engine taxi " + (v ? "on" : "off"));
            }));
        Header(L("Airbus checklist zamanlaması", "Airbus checklist timing"));
        Row(L("Düzen", "Timing"), Choice([("", L("Normal", "Normal")), ("tandir", L("Tandır düzeni", "Tandir timing"))], Settings.Timing, v =>
        {
            Settings.Timing = v;
            session.SetTiming(v);
            Log.Flight("timing " + (v.Length > 0 ? v : "normal"));
        }));
        Row("", Text(L(
            "Tandır düzeni yalnız Airbus A320 ailesinde, MSFS'te: After start iki motorun devri oturunca (20 sn); Taxi T.O CONFIG düğmesinden sonra (düğme okunamayan uçakta “cabin report received” ya da 10 dk taksi); Line up strobe veya iniş ışığıyla; Approach 10.000 ft altında ve QNH ayarlıyken (QNH okunamıyorsa yalnız irtifa; yerden 4.000 ft altında her durumda); Landing takım inik ve flap 3/FULL iken (yerden 700 ft altında her durumda); Parking motorlar kapalı, uçak duruyor, park freni çekili ya da beacon kapalıyken.",
            "Tandir timing, Airbus A320 family on MSFS only: see the Turkish text."), 12, true));

        Header(L("Başlangıç ve güncelleme", "Start and updates"));
        Row(L("MSFS otomatik başlatma", "MSFS auto-start"), Text(options.Isolated ? L("Yalıtılmış veri klasörü etkin.", "Isolated data folder is active.")
            : enabled.Count == 0 ? L("Kapalı (yukarıdaki Hızlı kurulum'dan açabilirsin).", "Off (enable in Quick setup above).")
            : L("Açık: ", "On: ") + string.Join(", ", enabled.Select(f => LaunchControl.SimulatorName(f) + " → " + MsfsStartup.LaunchTarget(f))), 12, true));
        Row(L("Güncelleme", "Updates"), Toggle(L("Açılışta güncelleme denetle (yalnız bilgi; kendiliğinden indirmez)", "Check at start (never downloads by itself)"), Settings.CheckUpdates, v => Settings.CheckUpdates = v));
        var updateRow = new WrapPanel();
        var now = new Button { Content = L("Şimdi denetle", "Check now") };
        now.Click += (_, _) => _ = CheckForUpdates();
        updateRow.Children.Add(now);
        if (release?.State == ReleaseCheckState.NewRelease)
        {
            var open = new Button { Content = L("Yeni sürümü aç", "Open release") };
            open.Click += (_, _) => Process.Start(new ProcessStartInfo(release.Page!.AbsoluteUri) { UseShellExecute = true });
            updateRow.Children.Add(open);
        }
        var showCard = new Button { Content = L("Kartı göster", "Show card") };
        showCard.Click += (_, _) => ShowCard(false);
        updateRow.Children.Add(showCard);
        Row("", updateRow);
        Row("", Text(UpdateText(), 12, true));

        Header(L("Simülatör", "Simulator"));
        Row(L("Veri kaynağı", "Source"), Choice([("auto", L("Otomatik (MSFS, sonra X-Plane)", "Automatic")), ("msfs", "MSFS 2020 / 2024"), ("xplane", "X-Plane 12")], Settings.Source,
            v => { Settings.Source = v; if (replay is null) { latest = new(); loop?.Start(session.Profile); } }));
        var dll = SimConnectPaths(MsfsSource.LibraryPath, Settings.SimConnectPath, MsfsSource.Candidates().FirstOrDefault(File.Exists));
        settingsActiveSimConnectPath = dll.Active;
        Row(L("Etkin SimConnect.dll", "Active SimConnect.dll"), Text(dll.Active ?? L("Henüz yüklenmedi", "Not loaded yet"), 12, true));
        Row(L("Sonraki açılış seçimi", "Next startup selection"), PathRow(dll.Next ?? L("Bulunamadı", "Not found"), () =>
        {
            var dialog = new OpenFileDialog { Filter = "SimConnect.dll|SimConnect.dll" };
            if (dialog.ShowDialog(this) == true) { Settings.SimConnectPath = dialog.FileName; store.Save(); BuildSettings(); }
        }));
        if (!string.IsNullOrWhiteSpace(Settings.SimConnectPath))
        {
            var automatic = new Button { Content = L("Otomatik seçime dön", "Use automatic selection"), HorizontalAlignment = HorizontalAlignment.Left };
            automatic.Click += (_, _) => { Settings.SimConnectPath = ""; store.Save(); BuildSettings(); };
            Row("", automatic);
        }
        if (dll.RestartNeeded)
            Row("", Text(L("DLL seçimini uygulamak için CheckerenList'i yeniden başlat.", "Restart CheckerenList to apply the DLL selection."), 12, true));
        if (dll.Active is null && dll.Next is null)
            Row("", Text(L("MSFS için resmî SDK'yı kur. Gerekirse SDK içindeki SimConnect SDK → lib → SimConnect.dll (x64) dosyasını seç.",
                "For MSFS, install the official SDK. If needed, select SimConnect SDK → lib → SimConnect.dll (x64)."), 12, true));

        Header(L("Yardımcı pilotun sesi", "Copilot voice"));
        Row(L("Ses profili", "Voice profile"), Choice(VoiceProfileChoices(), Settings.VoiceProfile, v =>
        {
            Settings.VoiceProfile = v;
            RenderSounds();
            BuildSettings();
        }));
        string[] voices;
        try { voices = SpeechService.Voices(); } catch (Exception e) { Log.Write("voices", e); voices = []; }
        Row(L("Yerel Windows sesi", "Windows voice"), Choice(voices.Select(v => (v, v)).Prepend(("", L("Otomatik (İngilizce)", "Automatic (English)"))), Settings.VoiceName, v => Settings.VoiceName = v));
        Row(L("Konuşma hızı", "Rate"), Choice(Enumerable.Range(-3, 8).Select(i => (i.ToString(), i.ToString("+0;-0;0"))), Settings.SpeechRate.ToString(), v => Settings.SpeechRate = int.Parse(v)));
        Row(L("Kulaklık / interkom efekti", "Headset / intercom effect"), Choice(
        [
            (nameof(IntercomEffect.Off), L("Doğal ses (kapalı)", "Natural voice (off)")),
            (nameof(IntercomEffect.Headset), L("Kokpit interkom (Bose / modern kulaklık)", "Cockpit intercom (modern headset)")),
            (nameof(IntercomEffect.Classic), L("Klasik dar bant (belirgin klik ve telsiz tonu)", "Classic narrowband (distinct squelch & radio tone)"))
        ], Settings.Intercom.ToString(), v => Settings.Intercom = Enum.Parse<IntercomEffect>(v)));
        Row("", Toggle(L("Kokpit onay sesi (EFB tık / tamamlanma sesi)", "Cockpit chime (subtle EFB click & completion tone)"), Settings.CockpitChime, v => Settings.CockpitChime = v));
        Row(L("Tuş/düğmeyle onayda cevap", "Answer on key/button confirm"), Choice(
        [
            (nameof(KeyAnswerVoice.Off), L("Sessiz (cevap söylenmez)", "Silent")),
            (nameof(KeyAnswerVoice.Recording), L("Eren'in sesi (kaydı yoksa bilgisayar sesi)", "Eren's voice (computer voice if not recorded)")),
            (nameof(KeyAnswerVoice.Computer), L("Bilgisayar sesi", "Computer voice"))
        ], Settings.KeyAnswer.ToString(), v => session.Engine.KeyAnswer = Settings.KeyAnswer = Enum.Parse<KeyAnswerVoice>(v)));
        targetPanel.Children.Add(Text(L("Mikrofon kullanmayanlar için: aşağıdan “Onayla” tuşu atayabilir ya da ekrandaki ✓ düğmesine basabilirsin. Sesle cevap verdiğinde cevap tekrar edilmez.",
            "For pilots without a microphone: assign a Confirm key below or use the ✓ button. Spoken answers are not echoed."), 12, true));
        var test = new Button { Content = L("Sesi dene (Parking brake → Set)", "Test voice (Parking brake → Set)"), HorizontalAlignment = HorizontalAlignment.Left };
        test.Click += (_, _) =>
        {
            speech.Stop();
            speech.Say(new SpeechLine("q_parking_brake", "Parking brake?"));
            speech.Say(new SpeechLine("a_set", "Set"));
        };
        Row("", test);

        Header(L("Mikrofon ve sesli komut", "Microphone"));
        var inputs = VoiceInput.Devices().Select(d => (Value: d.Name, Label: d.Name))
            .Prepend((Value: "", Label: L("Windows varsayılanı", "Windows default"))).ToList();
        if (Settings.InputDevice.Length > 0 && !inputs.Any(d => d.Value == Settings.InputDevice))
            inputs.Add((Settings.InputDevice, Settings.InputDevice + L(" · Bağlı değil", " · Disconnected")));
        Row(L("Mikrofon", "Microphone"), Choice(inputs, Settings.InputDevice, v => { Settings.InputDevice = v; voice.Stop(); }));
        Row("", Toggle(L("Bas-konuş (önerilen: ATC/telsiz konuşması onay sayılmaz)", "Push-to-talk (recommended)"), Settings.PushToTalk, v => Settings.PushToTalk = v));
        targetPanel.Children.Add(Text(L("Bas-konuş tuşu atanmışsa sim bağlıyken mikrofon açık tutulur, ama yalnız tuşa basılıyken dinlenir. Her modda “before start checklist” gibi bir ad söyleyerek o checklisti başlatabilirsin.",
            "With a key assigned the microphone is open while a sim is connected, but only heard while the key is held. In any mode, say a name such as “before start checklist” to start it."), 12, true));
        settingsActiveVoiceModel = voice.LoadedModel;
        string modelDetails = settingsActiveVoiceModel.Length > 0
            ? Path.GetFileName(Path.TrimEndingDirectorySeparator(settingsActiveVoiceModel)) + " · " +
                Settings.VoiceStrictness switch
                {
                    VoiceStrictness.Strict => L("Sıkı sözlük doğrulaması etkin", "Strict vocabulary verification"),
                    VoiceStrictness.Normal => L("Esnek ses onayı etkin", "Flexible voice confirmation active"),
                    _ => L("Rahat ses onayı etkin", "Relaxed voice confirmation active")
                }
            : L("Ses modeli yüklenmedi", "Speech model not loaded");
        Row(L("Etkin ses modeli", "Active speech model"), Text(modelDetails, 12, true));
        Row(L("Ses modeli klasörü (Vosk)", "Speech model folder (Vosk)"), PathRow(voice.ModelFolder() ?? L("Kurulu değil. Model klasörünü seç veya şuraya koy: ", "Not installed. Put a model in: ") + AppPaths.Models, () =>
        {
            var dialog = new OpenFolderDialog();
            if (dialog.ShowDialog(this) == true) { Settings.VoiceModelFolder = dialog.FolderName; voice.Stop(); PrepareVoiceGuide(); store.Save(); BuildSettings(); rendering = true; }
        }));

        Header(L("Klavye tuş atamaları", "Keyboard keys"));
        var names = new Dictionary<string, string>
        {
            [Bindings.RadioPtt] = L("Telsiz PTT (sustur)", "Radio PTT (mute)"),
            ["flow"] = L("Akış tamam (sıradaki listeyi aç)", "Flow done (open the next list)"),
            ["repeat"] = L("Tekrarla", "Repeat"), ["skip"] = L("Atla", "Skip"), ["undo"] = L("Geri al", "Undo"), ["hold"] = L("Bekle / devam", "Hold / resume"), ["restart"] = L("Checklisti baştan başlat", "Restart checklist"),
            ["goaround"] = L("Pas geçtim (go-around)", "I am going around"),
            ["turnaround"] = L("Yeni bacak (turnaround)", "New leg (turnaround)")
        };
        foreach (var action in Bindings.Actions.Where(a => a is not "ptt" and not "confirm"))
            KeyRow(action, names[action]);
        JoystickRows(Row, targetPanel);
        AppendExtensionSettings(Header, Row, Choice, Toggle);

        var folder = new Button { Content = L("Kendi checklist profili klasörünü aç", "Open your profile folder"), HorizontalAlignment = HorizontalAlignment.Left };
        folder.Click += (_, _) => { Directory.CreateDirectory(AppPaths.UserProfiles); Process.Start(new ProcessStartInfo(AppPaths.UserProfiles) { UseShellExecute = true }); };
        Header(L("Kendi checklistin", "Your own checklists"));
        targetPanel.Children.Add(Text(L("Bu klasördeki .json profilleri yüklenir; aynı kimlikli profil yerleşik olanın yerine geçer. Uygulama yeniden başlatılınca okunur.", "JSON profiles here replace built-in ones with the same id (restart to load)."), 12, true));
        targetPanel.Children.Add(folder);

        var flightLog = new Button { Content = L("Uçuş günlüğünü göster", "Show the flight log"), HorizontalAlignment = HorizontalAlignment.Left };
        flightLog.Click += (_, _) =>
        {
            Log.Flight("--- log opened");
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{AppPaths.FlightLog}\"") { UseShellExecute = true });
        };
        Header(L("Uçuş günlüğü ve hata bildirimi", "Flight log and issue reports"));
        targetPanel.Children.Add(Text(L("ucus-gunlugu.txt program sürümünü, simülatörü, uçağı ve checklist sonuçlarını içerir. Sorun bildirirken dosyayı paylaşabilirsin. Dosya otomatik gönderilmez.", "ucus-gunlugu.txt includes the app version, simulator, aircraft and checklist results. You can share it when reporting an issue. The file is never sent automatically."), 12, true));
        targetPanel.Children.Add(flightLog);
    }

    private double lastChecklistProgress = -1;
    private string lastHeroKey = "";
    private bool wasHeroCompleted;
    private SpritePlayer? heroSpritePlayer;

    private SpritePlayer HeroPlayer => heroSpritePlayer ??= new SpritePlayer(HeroSprite3D, fps: 34);

    private void UpdateHeroAnimations(double progress, bool completed, string heroKey)
    {
        ChecklistProgressFill.SetResourceReference(Border.BackgroundProperty, completed ? "Ok" : "Accent");
        if (completed && !wasHeroCompleted)
        {
            wasHeroCompleted = true;
            HeroSprite3D.Width = 84;
            HeroSprite3D.Height = 84;
            HeroPlayer.Play(complete: true);
        }
        else if (!completed) wasHeroCompleted = false;
        if (Math.Abs(progress - lastChecklistProgress) > 0.001)
        {
            lastChecklistProgress = progress;
            var anim = new System.Windows.Media.Animation.DoubleAnimation(progress, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };
            ChecklistProgressScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        }
        if (heroKey != lastHeroKey)
        {
            lastHeroKey = heroKey;
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            HeroSlide.BeginAnimation(TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            HeroContent.BeginAnimation(OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0.35, 1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        }
    }

    private void FlashHeroConfirm()
    {
        if (closed) return;
        var okBrush = Theme.Brush("Ok") as SolidColorBrush;
        var borderBrush = Theme.Brush("Border") as SolidColorBrush;
        if (okBrush is null || borderBrush is null) return;
        var animated = new SolidColorBrush(okBrush.Color);
        HeroCard.BorderBrush = animated;
        var anim = new System.Windows.Media.Animation.ColorAnimation(okBrush.Color, borderBrush.Color, TimeSpan.FromMilliseconds(420))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
        };
        anim.Completed += (_, _) => HeroCard.SetResourceReference(Border.BorderBrushProperty, "Border");
        animated.BeginAnimation(SolidColorBrush.ColorProperty, anim);

        HeroSprite3D.Width = 64;
        HeroSprite3D.Height = 64;
        if (HeroPlayer.Play(complete: false)) return;

        HeroCheckBadge.BeginAnimation(OpacityProperty, null);
        HeroCheckBadge.Opacity = 1;
        var pop = new System.Windows.Media.Animation.DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new System.Windows.Media.Animation.BackEase { Amplitude = 0.45, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
        };
        HeroCheckScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        HeroCheckScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        HeroCheckPath.StrokeDashOffset = 28;
        HeroCheckPath.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty,
            new System.Windows.Media.Animation.DoubleAnimation(28, 0, TimeSpan.FromMilliseconds(230))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            });
        HeroCheckBadge.BeginAnimation(OpacityProperty,
            new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(240))
            {
                BeginTime = TimeSpan.FromMilliseconds(620)
            });
    }

    private void FlashHeroWarning()
    {
        if (closed) return;
        var warnBrush = Theme.Brush("Warn") as SolidColorBrush;
        var borderBrush = Theme.Brush("Border") as SolidColorBrush;
        if (warnBrush is not null && borderBrush is not null)
        {
            var animated = new SolidColorBrush(warnBrush.Color);
            HeroCard.BorderBrush = animated;
            var anim = new System.Windows.Media.Animation.ColorAnimation(warnBrush.Color, borderBrush.Color, TimeSpan.FromMilliseconds(550))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };
            anim.Completed += (_, _) => HeroCard.SetResourceReference(Border.BorderBrushProperty, "Border");
            animated.BeginAnimation(SolidColorBrush.ColorProperty, anim);
        }
        HeroSprite3D.Width = 64;
        HeroSprite3D.Height = 64;
        HeroPlayer.Play(SpriteAnimKind.Warning);
    }
}
