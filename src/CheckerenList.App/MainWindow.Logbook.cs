using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CheckerenList.Core;
using Microsoft.Win32;

namespace CheckerenList.App;

public partial class MainWindow
{
    private enum LogbookSubView { List, Detail, Stats }

    private FlightJournalStore? journalStore;
    private FlightJournalTracker? journalTracker;
    private LogbookSubView logbookView = LogbookSubView.List;
    private JournalFlight? selectedFlight;
    private int selectedLandingIndex;
    private JournalFlight? bannerFlight;
    private bool bannerDismissed;

    private string logbookSearch = "";
    private string logbookNetwork = "";
    private int logbookScoreBand;
    private int logbookSort;
    private string logbookToast = "";

    private string detectedOnlineNetwork = "Offline";
    private DateTimeOffset lastNetworkProbeUtc;
    private DateTimeOffset currentLegResetUtc = DateTimeOffset.MinValue;
    private readonly Dictionary<Guid, JournalFlight> pendingJournalWrites = [];
    private Task<IReadOnlyList<(JournalFlight Flight, Exception Error)>>? journalWriteTask;
    private DateTimeOffset retryJournalAfter;
    private bool journalWriteFailed;

    private string JournalWriteWarning => L(
        "Uçuş kaydı diske yazılamadı. Uygulama yeniden deneyecek.",
        "The flight log could not be written. The app will retry.");

    private void InitLogbook()
    {
        journalStore = new FlightJournalStore(AppPaths.Data);
        var recovery = options.Isolated ? null : journalStore.Initialize();
        journalTracker = new FlightJournalTracker(recovery);
        journalTracker.LandingCompleted += OnLandingCompleted;

        LandingBannerOpen.Click += (_, _) =>
        {
            if (bannerFlight is null) return;
            selectedFlight = journalStore?.Read(bannerFlight.Header.Id) ?? bannerFlight;
            selectedLandingIndex = Math.Max(0, selectedFlight.Landings.Length - 1);
            logbookView = LogbookSubView.Detail;
            Tabs.SelectedItem = TabLogbook;
            RenderLogbook();
        };
        LandingBannerCopy.Click += (_, _) =>
        {
            if (bannerFlight is null) return;
            var full = journalStore?.Read(bannerFlight.Header.Id) ?? bannerFlight;
            Clipboard.SetText(LandingReportFormatter.Plain(full, Math.Max(0, full.Landings.Length - 1), Settings.Language == "tr"));
        };
        LandingBannerDismiss.Click += (_, _) =>
        {
            bannerDismissed = true;
            rendering = true;
        };
        Tabs.SelectionChanged += (_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, Tabs) && ReferenceEquals(Tabs.SelectedItem, TabLogbook))
                RenderLogbook();
        };
    }

    private void OpenDemoLogbookReport()
    {
        selectedFlight = LandingReportFormatter.CreateDemoFlight(DateTimeOffset.UtcNow);
        selectedLandingIndex = 0;
        logbookView = LogbookSubView.Detail;
        Tabs.SelectedItem = TabLogbook;
        RenderLogbook();
    }

    private void NotifyLogbookNewLeg()
    {
        currentLegResetUtc = DateTimeOffset.UtcNow;
        bannerDismissed = true;
        bannerFlight = null;
    }

    private void TickLogbook(DateTimeOffset now)
    {
        if (journalStore is null || journalTracker is null) return;

        if (now - lastNetworkProbeUtc > TimeSpan.FromSeconds(10))
        {
            lastNetworkProbeUtc = now;
            detectedOnlineNetwork = ProbeOnlineNetwork();
        }

        var writes = journalTracker.Observe(
            latest,
            session.Phase.Phase,
            simBriefPlan,
            detectedOnlineNetwork,
            CurrentChecklistDebrief(),
            now);
        foreach (var flight in writes) pendingJournalWrites[flight.Header.Id] = flight;
        if (journalWriteTask?.IsCompleted == true)
        {
            CollectJournalWrites(now);
            if (ReferenceEquals(Tabs.SelectedItem, TabLogbook) && logbookView != LogbookSubView.Detail)
                RenderLogbook();
        }
        if (journalWriteTask is null && pendingJournalWrites.Count > 0 && now >= retryJournalAfter)
        {
            var batch = pendingJournalWrites.Values.ToArray();
            pendingJournalWrites.Clear();
            var store = journalStore;
            journalWriteTask = Task.Run(() => store.Save(batch));
        }
    }

    private void CollectJournalWrites(DateTimeOffset now)
    {
        if (journalWriteTask is null) return;
        var failures = journalWriteTask.GetAwaiter().GetResult();
        journalWriteTask = null;
        foreach (var (flight, error) in failures)
        {
            pendingJournalWrites.TryAdd(flight.Header.Id, flight);
            if (!journalWriteFailed) Log.Write("flight log save", error);
        }
        if (journalWriteFailed != (failures.Count > 0)) rendering = true;
        journalWriteFailed = failures.Count > 0;
        retryJournalAfter = journalWriteFailed ? now.AddSeconds(5) : default;
    }

    private void FlushLogbook()
    {
        if (journalStore is null || journalTracker is null || options.Isolated) return;
        CollectJournalWrites(DateTimeOffset.UtcNow);
        if (journalTracker.Checkpoint(CurrentChecklistDebrief()) is { } snap)
            pendingJournalWrites[snap.Header.Id] = snap;
        var failures = journalStore.Save(pendingJournalWrites.Values.ToArray());
        foreach (var (_, error) in failures) Log.Write("flight log save on exit", error);
        if (failures.Count > 0)
            MessageBox.Show(this, L("Son uçuş değişiklikleri diske yazılamadı.",
                "The final flight changes could not be saved."), "CheckerenList", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private ChecklistDebrief CurrentChecklistDebrief()
    {
        int totalLists = session.Profile?.Checklists.Count ?? 0;
        int doneLists = session.Scheduler.CompletedIds.Count;
        var legEntries = history.Where(h => !h.Replay && h.Time >= currentLegResetUtc).ToList();
        int verified = legEntries.Count(h => h.Status == "Verified");
        int voiceCount = legEntries.Count(h => h.Status == "PilotVoice");
        int pilot = legEntries.Count(h => h.Status is "PilotVoice" or "PilotManual");
        int skipped = legEntries.Count(h => h.Status == "Skipped");
        int mismatches = legEntries.Count(h => h.Mismatch);
        string[] completedNames = session.Profile?.Checklists
            .Where(c => session.Scheduler.CompletedIds.Contains(c.Id))
            .Select(c => c.Title).ToArray() ?? [];
        string[] skippedNames = legEntries
            .Where(h => h.Status == "Skipped")
            .GroupBy(h => h.Checklist)
            .Select(g => g.Key)
            .Except(completedNames)
            .ToArray();
        bool allRequired = session.Profile is { Checklists.Count: > 0 } prof &&
            prof.Checklists
                .Where(c => c.Id is not ("securing" or "secure" or "turnaround" or "electrical_power_down"))
                .All(c => session.Scheduler.CompletedIds.Contains(c.Id));
        return new ChecklistDebrief(doneLists, totalLists, verified, pilot, mismatches)
        {
            VoiceItems = voiceCount,
            SkippedItems = skipped,
            AllRequiredCompleted = allRequired,
            CompletedNames = completedNames,
            SkippedNames = skippedNames
        };
    }

    private void OnLandingCompleted(JournalFlight flight)
    {
        bannerFlight = flight;
        bannerDismissed = false;
        if (selectedFlight is not null && selectedFlight.Header.Id == flight.Header.Id)
            selectedFlight = flight;
        rendering = true;
        if (ReferenceEquals(Tabs.SelectedItem, TabLogbook))
            RenderLogbook();
    }

    private string LatestLandingSummaryLine()
    {
        if (bannerFlight is not { } f) return "";
        bool tr = Settings.Language == "tr";
        var culture = CultureInfo.GetCultureInfo(tr ? "tr-TR" : "en-US");
        var l = f.Landings.LastOrDefault();
        var a = l?.Assessment;
        var parts = new List<string>();
        if (a?.Score is { } sc) parts.Add($"{LandingReportFormatter.ScoreMark(sc)} {sc}/100 ({LandingReportFormatter.ScoreLabel(sc, tr)})");
        if (a?.Runway is { } rwy) parts.Add(rwy);
        if (l?.Rate is { } vs && vs < 0) parts.Add($"{vs.ToString("F0", culture).Replace('-', '−')} fpm");
        if (a?.PeakG is { } g) parts.Add($"{g.ToString("F2", culture)} G");
        if (f.Header.ChecklistsTotal > 0) parts.Add($"Checklist {f.Header.ChecklistsDone}/{f.Header.ChecklistsTotal}");
        return string.Join(" · ", parts);
    }

    private void RenderLandingBanner()
    {
        LandingBannerOpen.Content = L("Karnesi", "Report");
        LandingBannerCopy.Content = L("Kopyala", "Copy");
        if (bannerFlight is not null && !bannerDismissed)
        {
            string summary = LatestLandingSummaryLine();
            LandingBannerText.Text = "🛬 " + L("İniş Raporu Hazır · ", "Landing Report Ready · ") +
                (summary.Length > 0 ? summary : $"{bannerFlight.Header.Departure} → {bannerFlight.Header.Arrival}");
            LandingBanner.Visibility = Visibility.Visible;
        }
        else
        {
            LandingBanner.Visibility = Visibility.Collapsed;
        }
    }

    private static string ProbeOnlineNetwork()
    {
        try
        {
            foreach (string vatsim in new[] { "vPilot", "xPilot", "TrackAudio" })
                if (Process.GetProcessesByName(vatsim).Length > 0) return "VATSIM";
            foreach (string ivao in new[] { "PilotUI", "PilotCore", "Aurora" })
                if (Process.GetProcessesByName(ivao).Length > 0) return "IVAO";
        }
        catch { }
        return "Offline";
    }

    // ---------------- WPF Logbook & Landing Report UI ----------------

    private void RenderLogbook()
    {
        if (journalStore is null) return;
        bool tr = Settings.Language == "tr";

        LogbookToolbar.Children.Clear();
        LogbookContent.Children.Clear();

        // Right-side utility buttons
        var rightBar = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        int ppAvail = journalStore.CountPilotPingAvailable();
        var importBtn = new Button
        {
            Content = ppAvail > 0
                ? L($"📥 PilotPing'den içe aktar ({ppAvail})", $"📥 Import PilotPing ({ppAvail})")
                : L("📥 PilotPing'den içe aktar", "📥 Import PilotPing"),
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(10, 4, 10, 4)
        };
        importBtn.Click += (_, _) => ImportPilotPingInteractive();

        var csvBtn = new Button
        {
            Content = L("📤 CSV dışa aktar", "📤 Export CSV"),
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(10, 4, 10, 4)
        };
        csvBtn.Click += (_, _) => ExportLogbookCsvInteractive();

        var demoBtn = new Button
        {
            Content = L("✨ Örnek iniş raporu", "✨ Sample report"),
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(10, 4, 10, 4)
        };
        demoBtn.Click += (_, _) => OpenDemoLogbookReport();

        rightBar.Children.Add(importBtn);
        rightBar.Children.Add(csvBtn);
        rightBar.Children.Add(demoBtn);
        DockPanel.SetDock(rightBar, Dock.Right);
        LogbookToolbar.Children.Add(rightBar);

        // Left-side view switcher
        var leftNav = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        Button NavBtn(string label, LogbookSubView view, bool enabled = true)
        {
            var b = new Button
            {
                Content = label,
                IsEnabled = enabled,
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(12, 5, 12, 5),
                FontWeight = logbookView == view ? FontWeights.Bold : FontWeights.Normal
            };
            if (logbookView == view)
            {
                b.SetResourceReference(Control.BackgroundProperty, "ActiveRow");
                b.SetResourceReference(Control.BorderBrushProperty, "Accent");
            }
            b.Click += (_, _) => { logbookView = view; logbookToast = ""; RenderLogbook(); };
            return b;
        }

        var allHeaders = journalStore.List().Where(h => h.State != JournalState.InProgress).ToArray();
        if (selectedFlight is null && allHeaders.Length > 0)
        {
            var newest = allHeaders.OrderByDescending(h => h.Started).First();
            selectedFlight = journalStore.Read(newest.Id);
            selectedLandingIndex = Math.Max(0, (selectedFlight?.Landings.Length ?? 1) - 1);
        }

        leftNav.Children.Add(NavBtn(L($"📋 Uçuş listesi ({allHeaders.Length})", $"📋 Flights ({allHeaders.Length})"), LogbookSubView.List));
        leftNav.Children.Add(NavBtn(L("🛬 İniş & checklist karnesi", "🛬 Landing & checklist report"), LogbookSubView.Detail, selectedFlight is not null));
        leftNav.Children.Add(NavBtn(L("📊 İstatistikler", "📊 Statistics"), LogbookSubView.Stats));
        LogbookToolbar.Children.Add(leftNav);

        if (journalWriteFailed || logbookToast.Length > 0)
        {
            var toast = LogCard(new Thickness(12, 7, 12, 7));
            toast.BorderBrush = Theme.Brush(journalWriteFailed ? "Warn" : "Ok");
            toast.Child = Text(journalWriteFailed ? JournalWriteWarning : logbookToast, 13, false, FontWeights.SemiBold);
            LogbookContent.Children.Add(toast);
        }

        switch (logbookView)
        {
            case LogbookSubView.Detail when selectedFlight is not null:
                BuildLogbookDetail(selectedFlight, tr);
                break;
            case LogbookSubView.Stats:
                BuildLogbookStats(allHeaders, tr);
                break;
            default:
                logbookView = LogbookSubView.List;
                BuildLogbookList(allHeaders, ppAvail, tr);
                break;
        }
    }

    private void ImportPilotPingInteractive()
    {
        if (journalStore is null) return;
        int count = journalStore.ImportFromPilotPing();
        logbookToast = count > 0
            ? L($"✓ PilotPing klasöründen {count} uçuş kaydı salt-okunur kopyalandı.", $"✓ Imported {count} flight(s) from PilotPing (read-only).")
            : L("PilotPing klasöründe yeni aktarılacak tamamlanmış uçuş bulunamadı.", "No new completed flights found in PilotPing folder.");
        logbookView = LogbookSubView.List;
        RenderLogbook();
    }

    private void ExportLogbookCsvInteractive()
    {
        if (journalStore is null) return;
        var rows = new JournalQuery(logbookSearch, logbookNetwork, logbookScoreBand, logbookSort)
            .Apply(journalStore.List().Where(h => h.State != JournalState.InProgress));
        var dlg = new SaveFileDialog
        {
            Title = L("Uçuş kayıtlarını CSV olarak dışa aktar", "Export flights as CSV"),
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"CheckerenList_Ucuslar_{DateTime.Now:yyyyMMdd}.csv"
        };
        if (dlg.ShowDialog(this) != true) return;
        journalStore.ExportCsv(dlg.FileName, rows);
        logbookToast = L($"✓ {rows.Length} uçuş CSV olarak kaydedildi: {dlg.FileName}", $"✓ Saved {rows.Length} flight(s) to {dlg.FileName}");
        RenderLogbook();
    }

    private void BuildLogbookList(JournalHeader[] allHeaders, int ppAvail, bool tr)
    {
        var culture = CultureInfo.GetCultureInfo(tr ? "tr-TR" : "en-US");
        string N(double v, string fmt) => v.ToString(fmt, culture).Replace('-', '−');

        // Filter row
        var filterCard = LogCard(new Thickness(10, 8, 10, 8));
        var filterWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };

        var searchBox = new TextBox
        {
            Text = logbookSearch,
            Width = 220,
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(8, 4, 8, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = L("Kalkış, varış, çağrı kodu veya uçak ara", "Search ICAO, callsign or aircraft")
        };
        var searchBtn = new Button { Content = L("Ara", "Filter"), Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(10, 4, 10, 4) };
        void ApplySearch() { logbookSearch = searchBox.Text.Trim(); RenderLogbook(); }
        searchBtn.Click += (_, _) => ApplySearch();
        searchBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) ApplySearch(); };

        ComboBox MakeCombo((string Val, string Label)[] items, string currentVal, Action<string> pick)
        {
            var cb = new ComboBox { Width = 155, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            int sel = 0;
            for (int i = 0; i < items.Length; i++)
            {
                cb.Items.Add(new ComboBoxItem { Content = items[i].Label, Tag = items[i].Val });
                if (items[i].Val == currentVal) sel = i;
            }
            cb.SelectedIndex = sel;
            cb.SelectionChanged += (_, _) =>
            {
                if (cb.SelectedItem is ComboBoxItem { Tag: string v } && v != currentVal)
                {
                    pick(v);
                    RenderLogbook();
                }
            };
            return cb;
        }

        filterWrap.Children.Add(searchBox);
        filterWrap.Children.Add(searchBtn);
        filterWrap.Children.Add(MakeCombo(
        [
            ("", L("Tüm ağlar", "All networks")),
            ("VATSIM", "VATSIM"),
            ("IVAO", "IVAO"),
            ("Offline", L("Çevrimdışı", "Offline"))
        ], logbookNetwork, v => logbookNetwork = v));
        filterWrap.Children.Add(MakeCombo(
        [
            ("0", L("Tüm puanlar", "All scores")),
            ("1", L("90+ Mükemmel", "90+ Excellent")),
            ("2", L("75–89 İyi", "75–89 Good")),
            ("3", L("<75 Geliştirilmeli", "<75 Needs work")),
            ("4", L("Puansız", "Unscored"))
        ], logbookScoreBand.ToString(CultureInfo.InvariantCulture), v => logbookScoreBand = int.Parse(v, CultureInfo.InvariantCulture)));
        filterWrap.Children.Add(MakeCombo(
        [
            ("0", L("En yeni üstte", "Newest first")),
            ("1", L("En eski üstte", "Oldest first")),
            ("2", L("En yüksek puan", "Highest score")),
            ("3", L("En düşük puan", "Lowest score")),
            ("4", L("Uçak adına göre", "By aircraft"))
        ], logbookSort.ToString(CultureInfo.InvariantCulture), v => logbookSort = int.Parse(v, CultureInfo.InvariantCulture)));

        filterCard.Child = filterWrap;
        LogbookContent.Children.Add(filterCard);

        var filtered = new JournalQuery(logbookSearch, logbookNetwork, logbookScoreBand, logbookSort).Apply(allHeaders);
        if (filtered.Length == 0)
        {
            var empty = LogCard(new Thickness(20, 18, 20, 18));
            var st = new StackPanel();
            st.Children.Add(Text(allHeaders.Length == 0
                ? L("Henüz kayıtlı uçuş yok.", "No recorded flights yet.")
                : L("Arama / filtre kriterlerine uyan uçuş bulunamadı.", "No flights match the current filter."), 16, false, FontWeights.Bold));
            st.Children.Add(Text(L(
                "Simülatörde kalkıştan iniş ve park frenine kadar tüm uçuşların (TouchdownFX 7 bileşenli /100 iniş puanı, dikey hız, G kuvveti, merkez hattı mesafesi, son yaklaşma grafiği ve checklist karnesi) burada otomatik tutulur.",
                "Live simulator flights from take-off through landing and parking are logged automatically here with a 7-component /100 landing score, flare chart and checklist debrief."), 13, true));
            var btnRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            if (ppAvail > 0)
            {
                var bImport = new Button
                {
                    Content = L($"📥 PilotPing'deki {ppAvail} uçuşu tek tıkla içe aktar", $"📥 Import {ppAvail} PilotPing flight(s)"),
                    Margin = new Thickness(0, 0, 8, 0),
                    Padding = new Thickness(12, 6, 12, 6),
                    FontWeight = FontWeights.Bold
                };
                bImport.Click += (_, _) => ImportPilotPingInteractive();
                btnRow.Children.Add(bImport);
            }
            var bDemo = new Button
            {
                Content = L("✨ Örnek iniş & checklist karnesini aç", "✨ Open sample landing & checklist report"),
                Padding = new Thickness(12, 6, 12, 6)
            };
            bDemo.Click += (_, _) => OpenDemoLogbookReport();
            btnRow.Children.Add(bDemo);
            st.Children.Add(btnRow);
            empty.Child = st;
            LogbookContent.Children.Add(empty);
            return;
        }

        foreach (var h in filtered)
        {
            var card = LogCard(new Thickness(14, 10, 14, 10));
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string dep = string.IsNullOrWhiteSpace(h.Departure) ? "—" : h.Departure;
            string arr = string.IsNullOrWhiteSpace(h.Arrival) ? "—" : h.Arrival;
            string cs = string.IsNullOrWhiteSpace(h.Callsign) ? "" : $"  ·  {h.Callsign}";
            int mins = Math.Max(1, (int)Math.Round(h.AirSeconds / 60));
            string dur = mins >= 60 ? (tr ? $"{mins / 60} sa {mins % 60:D2} dk" : $"{mins / 60}h {mins % 60:D2}m") : (tr ? $"{mins} dk" : $"{mins}m");

            var col0 = new StackPanel();
            col0.Children.Add(Text($"{dep}  →  {arr}{cs}", 16, false, FontWeights.Bold));
            col0.Children.Add(Text($"{h.Started.ToLocalTime():dd.MM.yyyy HH:mm}  ·  {h.Aircraft}  ·  {dur}" +
                (h.DistanceNm >= 1 ? $"  ·  {N(h.DistanceNm, "F0")} NM" : "") +
                (string.IsNullOrWhiteSpace(h.Network) ? "" : $"  ·  {h.Network}"), 12.5, true));

            var col1 = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (h.Score is { } sc)
            {
                var scoreTxt = Text($"{LandingReportFormatter.ScoreMark(sc)} {sc}/100 · {LandingReportFormatter.ScoreLabel(sc, tr)}", 14.5, false, FontWeights.Bold);
                scoreTxt.Foreground = ScoreBrush(sc);
                col1.Children.Add(scoreTxt);
            }
            else
            {
                col1.Children.Add(Text(StateText(h.State, tr), 13.5, true, FontWeights.SemiBold));
            }
            var metrics = new List<string>();
            if (h.Rate is { } vs && vs < 0) metrics.Add($"{N(vs, "F0")} fpm");
            if (h.PeakG is { } g) metrics.Add($"{N(g, "F2")} G");
            if (h.ChecklistsTotal > 0) metrics.Add($"Checklist {h.ChecklistsDone}/{h.ChecklistsTotal}");
            if (metrics.Count > 0) col1.Children.Add(Text(string.Join("  ·  ", metrics), 12, true));

            var col2 = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var openBtn = new Button { Content = L("Karnesi", "Open"), Padding = new Thickness(12, 5, 12, 5), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 6, 0) };
            var id = h.Id;
            openBtn.Click += (_, _) =>
            {
                if (journalStore?.Read(id) is { } full)
                {
                    selectedFlight = full;
                    selectedLandingIndex = Math.Max(0, full.Landings.Length - 1);
                    logbookView = LogbookSubView.Detail;
                    RenderLogbook();
                }
            };
            var delBtn = new Button { Content = L("Sil", "Delete"), Padding = new Thickness(8, 5, 8, 5) };
            delBtn.Click += (_, _) =>
            {
                if (MessageBox.Show(this, L($"{dep} → {arr} uçuş kaydı silinsin mi?", $"Delete {dep} → {arr} flight record?"),
                        "CheckerenList", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                {
                    journalStore?.Delete(id);
                    if (selectedFlight?.Header.Id == id) selectedFlight = null;
                    RenderLogbook();
                }
            };
            col2.Children.Add(openBtn);
            col2.Children.Add(delBtn);

            Grid.SetColumn(col1, 1);
            Grid.SetColumn(col2, 2);
            grid.Children.Add(col0);
            grid.Children.Add(col1);
            grid.Children.Add(col2);
            card.Child = grid;
            LogbookContent.Children.Add(card);
        }
    }

    private void BuildLogbookDetail(JournalFlight flight, bool tr)
    {
        var culture = CultureInfo.GetCultureInfo(tr ? "tr-TR" : "en-US");
        string N(double v, string fmt) => v.ToString(fmt, culture).Replace('-', '−');

        var h = flight.Header;
        int ldgIdx = Math.Clamp(selectedLandingIndex, 0, Math.Max(0, flight.Landings.Length - 1));
        var ldg = flight.Landings.Length > 0 ? flight.Landings[ldgIdx] : null;
        var a = ldg?.Assessment;

        // 1. Header summary card
        var headCard = LogCard(new Thickness(16, 12, 16, 12));
        var headDock = new DockPanel();
        var headBtns = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var backBtn = new Button { Content = L("← Listeye dön", "← Back to list"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 5, 10, 5) };
        backBtn.Click += (_, _) => { logbookView = LogbookSubView.List; RenderLogbook(); };
        var copyBtn = new Button { Content = L("📋 Raporu kopyala", "📋 Copy report"), Padding = new Thickness(12, 5, 12, 5), FontWeight = FontWeights.Bold };
        copyBtn.Click += (_, _) =>
        {
            Clipboard.SetText(LandingReportFormatter.Plain(flight, ldgIdx, tr));
            logbookToast = L("✓ İniş ve checklist raporu panoya kopyalandı (Discord / WhatsApp'a yapıştırabilirsin).", "✓ Landing & checklist report copied to clipboard.");
            RenderLogbook();
        };
        headBtns.Children.Add(backBtn);
        headBtns.Children.Add(copyBtn);
        DockPanel.SetDock(headBtns, Dock.Right);
        headDock.Children.Add(headBtns);

        var headLeft = new StackPanel();
        string dep = string.IsNullOrWhiteSpace(h.Departure) ? "—" : h.Departure;
        string arr = string.IsNullOrWhiteSpace(h.Arrival) ? "—" : h.Arrival;
        string cs = string.IsNullOrWhiteSpace(h.Callsign) ? "" : $"  ·  {h.Callsign}";
        headLeft.Children.Add(Text($"✈️  {dep}  →  {arr}{cs}  ·  {h.Aircraft}", 18, false, FontWeights.Bold));
        int mins = Math.Max(1, (int)Math.Round(h.AirSeconds / 60));
        string dur = mins >= 60 ? (tr ? $"{mins / 60} sa {mins % 60:D2} dk" : $"{mins / 60}h {mins % 60:D2}m") : (tr ? $"{mins} dk" : $"{mins}m");
        headLeft.Children.Add(Text(
            $"{h.Started.ToLocalTime():dd.MM.yyyy HH:mm}  ·  {dur}" +
            (h.DistanceNm >= 1 ? $"  ·  {N(h.DistanceNm, "F1")} NM" : "") +
            (string.IsNullOrWhiteSpace(h.Network) ? "" : $"  ·  {h.Network}") +
            (string.IsNullOrWhiteSpace(h.Simulator) ? "" : $"  ·  {h.Simulator}"), 12.5, true));

        if (flight.Landings.Length > 1)
        {
            var ldgPick = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            for (int i = 0; i < flight.Landings.Length; i++)
            {
                int idx = i;
                var lb = new Button
                {
                    Content = L($"İniş #{i + 1}", $"Landing #{i + 1}") + (flight.Landings[i].Assessment?.Score is { } s ? $" ({s}/100)" : ""),
                    Margin = new Thickness(0, 0, 6, 0),
                    Padding = new Thickness(10, 3, 10, 3),
                    FontWeight = idx == ldgIdx ? FontWeights.Bold : FontWeights.Normal
                };
                if (idx == ldgIdx) lb.SetResourceReference(Control.BackgroundProperty, "ActiveRow");
                lb.Click += (_, _) => { selectedLandingIndex = idx; RenderLogbook(); };
                ldgPick.Children.Add(lb);
            }
            headLeft.Children.Add(ldgPick);
        }
        headDock.Children.Add(headLeft);
        headCard.Child = headDock;
        LogbookContent.Children.Add(headCard);

        // 2. Key metric tiles (2x4 grid)
        var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 8) };
        string scoreVal = a?.Score is { } sc ? $"{LandingReportFormatter.ScoreMark(sc)} {sc}/100" : "—";
        string scoreSub = a?.Score is { } sc2
            ? LandingReportFormatter.ScoreLabel(sc2, tr) + (a.WindBonus > 0 ? (tr ? $" (+{a.WindBonus} rüzgâr)" : $" (+{a.WindBonus} wind)") : "")
            : L("Ölçüm yok", "No score");
        tiles.Children.Add(MetricTile(L("İNİŞ PUANI", "LANDING SCORE"), scoreVal, scoreSub, a?.Score is { } sc3 ? ScoreBrush(sc3) : null));

        string rwyVal = a?.Runway ?? "—";
        string rwySub = a?.ThresholdM is { } th ? (tr ? $"Eşikten {N(th, "F0")} m" : $"{N(th, "F0")} m past threshold") : L("Pist eşleşmesi", "Runway match");
        tiles.Children.Add(MetricTile(L("PİST & BÖLGE", "RUNWAY & TDZ"), rwyVal, rwySub));

        string vsVal = ldg?.Rate is { } vs && vs < 0 ? $"{N(vs, "F0")} fpm" : "—";
        string vsSub = a?.FlightPathAngle is { } fpa ? $"FPA {N(fpa, "F1")}°" : L("Teker koyma anı", "At main gear contact");
        tiles.Children.Add(MetricTile(L("DİKEY HIZ", "TOUCHDOWN VS"), vsVal, vsSub));

        string gVal = a?.PeakG is { } pg ? $"{N(pg, "F2")} G" : "—";
        string gSub = ldg?.Ias is { } ias && ias > 0 ? $"IAS {N(ias, "F0")} kt" : L("Tepe ivme", "Peak vertical G");
        tiles.Children.Add(MetricTile(L("TEPE G & HIZ", "PEAK G & IAS"), gVal, gSub));

        string clVal = a?.CenterlineM is { } cl
            ? $"{N(Math.Abs(cl), "F1")} m " + (Math.Abs(cl) < 0.2 ? "✓" : cl > 0 ? L("sağ", "R") : L("sol", "L"))
            : "—";
        string clSub = a?.AlignmentDeg is { } al ? (tr ? $"Burun açısı {N(Math.Abs(al), "F1")}°" : $"Crab/align {N(Math.Abs(al), "F1")}°") : "Centerline";
        tiles.Children.Add(MetricTile(L("MERKEZ HATTI", "CENTERLINE"), clVal, clSub));

        string attVal = ldg?.Pitch is { } pt ? $"{N(pt, "F1")}° pitch" : "—";
        string attSub = ldg?.Bank is { } bk ? $"{N(Math.Abs(bk), "F1")}° bank" : L("Yunuslama / yatış", "Attitude");
        tiles.Children.Add(MetricTile(L("YUNUSLAMA & YATIŞ", "PITCH & BANK"), attVal, attSub));

        string windVal = a?.CrosswindKt is { } xw ? $"{N(Math.Abs(xw), "F0")} kt " + L("yan", "xwind") : "—";
        string windSub = a?.HeadwindKt is { } hw
            ? (hw >= 0 ? (tr ? $"{N(hw, "F0")} kt kafa rüzgârı" : $"{N(hw, "F0")} kt headwind") : (tr ? $"{N(-hw, "F0")} kt arka rüzgâr" : $"{N(-hw, "F0")} kt tailwind"))
            : L("Pist rüzgâr bileşeni", "Runway wind");
        tiles.Children.Add(MetricTile(L("RÜZGÂR BİLEŞENİ", "RUNWAY WIND"), windVal, windSub));

        string chkVal = h.ChecklistsTotal > 0 ? $"{h.ChecklistsDone}/{h.ChecklistsTotal}" : "—";
        string chkSub = h.ChecklistsTotal > 0
            ? (tr ? $"{h.VerifiedItems} telemetri · {h.Mismatches} uyuşmazlık" : $"{h.VerifiedItems} verified · {h.Mismatches} mismatch")
            : L("Checklist kaydı yok", "No checklist stats");
        tiles.Children.Add(MetricTile(L("CHECKLIST KARNESİ", "CHECKLIST DEBRIEF"), chkVal, chkSub,
            h.ChecklistsTotal > 0 && h.Mismatches == 0 && h.ChecklistsDone >= h.ChecklistsTotal ? Theme.Brush("Ok") : null));

        LogbookContent.Children.Add(tiles);

        // 2b. Checklist SOP Debrief & 3D Awards Card
        var sopCard = LogCard(new Thickness(16, 12, 16, 14));
        var sopStack = new StackPanel();
        var sopTop = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        bool wonSop = h.HasSopAward;
        bool wonZero = h.HasZeroMismatchAward;
        bool wonPerfect = h.HasPerfectAward;

        int sopPct = wonSop
            ? Math.Clamp(100 - h.Mismatches * 5, 0, 100)
            : h.ChecklistsTotal > 0
                ? Math.Clamp((int)Math.Round(100.0 * Math.Min(h.ChecklistsDone, h.ChecklistsTotal) / h.ChecklistsTotal) - h.Mismatches * 5 - h.SkippedItems * 3, 0, 100)
                : 0;
        var sopScoreLabel = Text(h.ChecklistsTotal > 0 ? L($"SOP Uyumu: %{sopPct}", $"SOP Compliance: {sopPct}%") : L("Checklist verisi yok", "No checklist data"),
            14, false, FontWeights.Bold);
        sopScoreLabel.Foreground = Theme.Brush(sopPct >= 90 ? "Ok" : sopPct >= 60 ? "Accent" : "TextDim");
        DockPanel.SetDock(sopScoreLabel, Dock.Right);
        sopTop.Children.Add(sopScoreLabel);
        sopTop.Children.Add(Text(L("Checklist Karnesi & Ödüller", "Checklist Debrief & Awards"), 15, false, FontWeights.Bold));
        sopStack.Children.Add(sopTop);

        var awardsGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 10) };
        Border AwardTile(string asset, string title, string desc, bool earned, string accentKey)
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Opacity = earned ? 1.0 : 0.42
            };
            box.SetResourceReference(Border.BackgroundProperty, earned ? "ActiveRow" : "SurfaceAlt");
            box.SetResourceReference(Border.BorderBrushProperty, earned ? accentKey : "Border");
            var row = new DockPanel();
            var img = new Image { Width = 54, Height = 54, Margin = new Thickness(0, 0, 10, 0) };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            try { img.Source = new System.Windows.Media.Imaging.BitmapImage(new Uri($"pack://application:,,,/{asset}")); } catch { }
            DockPanel.SetDock(img, Dock.Left);
            row.Children.Add(img);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var ttl = Text((earned ? "★ " : "") + title, 13, false, FontWeights.Bold);
            if (earned) ttl.SetResourceReference(TextBlock.ForegroundProperty, accentKey);
            txt.Children.Add(ttl);
            txt.Children.Add(Text(desc, 11.5, true));
            row.Children.Add(txt);
            box.Child = row;
            return box;
        }
        awardsGrid.Children.Add(AwardTile("award_sop.png",
            L("Tam SOP", "Full SOP"),
            wonSop ? L("Tüm checklistler eksiksiz tamamlandı", "All checklists completed") : L("Tüm listeleri atlamadan tamamla", "Complete every list with 0 skips"),
            wonSop, "Warn"));
        awardsGrid.Children.Add(AwardTile("award_zero.png",
            L("Sıfır Uyuşmazlık", "Zero Mismatch"),
            wonZero ? L("Hiç switch hatası yaşanmadı", "No switch disagreements") : L("0 uyuşmazlık ile uçuşu bitir", "Finish with 0 mismatches"),
            wonZero, "Ok"));
        awardsGrid.Children.Add(AwardTile("award_perfect.png",
            L("Kusursuz Uçuş", "Perfect Flight"),
            wonPerfect ? L("90+ iniş ve %100 SOP uyumu", "90+ landing & 100% SOP") : L("90+ iniş puanı + %100 Tam SOP", "90+ landing & Full SOP"),
            wonPerfect, "Accent"));
        sopStack.Children.Add(awardsGrid);

        if (h.ChecklistsTotal > 0 || h.VerifiedItems + h.PilotItems > 0)
        {
            int manualOnly = Math.Max(0, h.PilotItems - h.VoiceItems);
            var statsParts = new List<string>
            {
                L($"Tamamlanan liste: {h.ChecklistsDone}/{h.ChecklistsTotal}", $"Completed lists: {h.ChecklistsDone}/{h.ChecklistsTotal}"),
                L($"Telemetri: {h.VerifiedItems}", $"Telemetry: {h.VerifiedItems}"),
                L($"Sesli: {h.VoiceItems}", $"Voice: {h.VoiceItems}"),
                L($"Elle: {manualOnly}", $"Manual: {manualOnly}"),
                L($"Atlanan: {h.SkippedItems}", $"Skipped: {h.SkippedItems}"),
                L($"Uyuşmazlık: {h.Mismatches}", $"Mismatches: {h.Mismatches}")
            };
            sopStack.Children.Add(Text(string.Join("  ·  ", statsParts), 12.5, true));
        }

        if (h.CompletedChecklistNames.Length > 0 || h.SkippedChecklistNames.Length > 0)
        {
            var pills = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            void AddPill(string label, string brushKey)
            {
                var p = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8, 3, 8, 3),
                    Margin = new Thickness(0, 0, 6, 5)
                };
                p.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
                p.SetResourceReference(Border.BorderBrushProperty, brushKey);
                var t = Text(label, 12, false, FontWeights.SemiBold);
                t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
                p.Child = t;
                pills.Children.Add(p);
            }
            foreach (var name in h.CompletedChecklistNames) AddPill("✓ " + name, "Ok");
            foreach (var name in h.SkippedChecklistNames) AddPill("» " + name, "Warn");
            sopStack.Children.Add(pills);
        }
        sopCard.Child = sopStack;
        LogbookContent.Children.Add(sopCard);

        // 3. Two-column breakdown: 7-component bars (left) + Flare & Route canvas (right)
        var midGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

        var compCard = LogCard(new Thickness(16, 12, 16, 12));
        var compStack = new StackPanel();
        compStack.Children.Add(Text(L("TouchdownFX Puan Dağılımı (/100)", "TouchdownFX Score Breakdown (/100)"), 15, false, FontWeights.Bold));
        if (a is not null)
        {
            for (int i = 0; i < a.Components.Length; i++)
            {
                var c = a.Components[i];
                double ratio = c.Points is { } p && c.Weight > 0 ? Math.Clamp(p / c.Weight, 0, 1) : 0;
                var row = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                var lblDock = new DockPanel();
                var valTxt = Text(c.Points is { } pv ? $"{N(pv, "F1")} / {c.Weight}" : $"— / {c.Weight}", 12.5, false, FontWeights.SemiBold);
                DockPanel.SetDock(valTxt, Dock.Right);
                lblDock.Children.Add(valTxt);
                lblDock.Children.Add(Text(LandingAssessment.ComponentLabel(i, tr), 13));
                row.Children.Add(lblDock);

                var bar = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 1,
                    Value = ratio,
                    Height = 7,
                    Margin = new Thickness(0, 3, 0, 0),
                    BorderThickness = new Thickness(0),
                    Foreground = ratio >= 0.85 ? Theme.Brush("Ok") : ratio >= 0.60 ? Theme.Brush("Accent") : Theme.Brush("Warn")
                };
                bar.SetResourceReference(Control.BackgroundProperty, "SurfaceAlt");
                row.Children.Add(bar);
                compStack.Children.Add(row);
            }
            if (a.BaseScore is { } bs && a.Score is { } fin && bs != fin)
            {
                var pen = Text(L($"⚠ Güvenlik çarpanı cezası: {bs} → {fin}", $"⚠ Safety multiplier penalty: {bs} → {fin}"), 12.5, false, FontWeights.SemiBold);
                pen.Foreground = Theme.Brush("Warn");
                pen.Margin = new Thickness(0, 10, 0, 0);
                compStack.Children.Add(pen);
            }
            if (a.MainIssue(tr) is { Length: > 0 } tip)
            {
                var tipTxt = Text("💡 " + tip, 12.5, true);
                tipTxt.Margin = new Thickness(0, 8, 0, 0);
                compStack.Children.Add(tipTxt);
            }
        }
        else
        {
            compStack.Children.Add(Text(L("Bu uçuş için yüksek hızlı pist temas ölçümü bulunmuyor.", "No high-rate runway contact telemetry recorded for this flight."), 13, true));
        }
        compCard.Child = compStack;
        midGrid.Children.Add(compCard);

        var chartCard = LogCard(new Thickness(16, 12, 16, 12));
        var chartStack = new StackPanel();
        chartStack.Children.Add(Text(L("Son Yaklaşma & Palye Grafiği (AGL ft / IAS kt)", "Final Approach & Flare Profile (AGL ft / IAS kt)"), 15, false, FontWeights.Bold));
        chartStack.Children.Add(BuildFlareCanvas(ldg?.Replay, tr));

        chartStack.Children.Add(new Border { Height = 10 });
        chartStack.Children.Add(Text(L("Uçuş Rotası İzi & Zaman Çizelgesi", "Ground Track & Flight Timeline"), 14, false, FontWeights.Bold));
        chartStack.Children.Add(BuildRouteCanvas(flight.Track, tr));

        if (flight.Timeline.Length > 0)
        {
            string eventsLine = string.Join("   →   ", flight.Timeline.Select(ev => $"{ev.Time.ToLocalTime():HH:mm} {MarkLabel(ev.Kind, tr)}"));
            var evTxt = Text(eventsLine, 11.5, true);
            evTxt.Margin = new Thickness(0, 6, 0, 0);
            chartStack.Children.Add(evTxt);
        }

        chartCard.Child = chartStack;
        Grid.SetColumn(chartCard, 2);
        midGrid.Children.Add(chartCard);
        LogbookContent.Children.Add(midGrid);

        // 4. Shareable plain-text report box
        var shareCard = LogCard(new Thickness(16, 12, 16, 12));
        var shareStack = new StackPanel();
        shareStack.Children.Add(Text(L("Paylaşılabilir İniş & Checklist Özeti", "Shareable Landing & Checklist Summary"), 14, false, FontWeights.Bold));
        var plainBox = new TextBox
        {
            Text = LandingReportFormatter.Plain(flight, ldgIdx, tr),
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12.5,
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(10, 8, 10, 8)
        };
        plainBox.SetResourceReference(Control.BackgroundProperty, "Bg");
        plainBox.SetResourceReference(Control.ForegroundProperty, "Text");
        plainBox.SetResourceReference(Control.BorderBrushProperty, "Border");
        shareStack.Children.Add(plainBox);
        shareCard.Child = shareStack;
        LogbookContent.Children.Add(shareCard);
    }

    private void BuildLogbookStats(JournalHeader[] allHeaders, bool tr)
    {
        var culture = CultureInfo.GetCultureInfo(tr ? "tr-TR" : "en-US");
        string N(double v, string fmt) => v.ToString(fmt, culture).Replace('-', '−');
        var s = JournalStatistics.Create(allHeaders);

        var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 10) };
        double hours = s.Seconds / 3600.0;
        tiles.Children.Add(MetricTile(L("TOPLAM UÇUŞ", "TOTAL FLIGHTS"), s.Flights.ToString(culture), L($"{s.Touchdowns} teker koyma", $"{s.Touchdowns} touchdown(s)")));
        tiles.Children.Add(MetricTile(L("HAVADA SÜRE", "AIR TIME"), $"{N(hours, "F1")} sa", L("Toplam uçuş saati", "Total flight hours")));
        tiles.Children.Add(MetricTile(L("ORTALAMA PUAN", "AVERAGE SCORE"),
            s.AverageScore is { } avg ? $"{N(avg, "F1")} / 100" : "—",
            s.AverageScore is { } avg2 ? LandingReportFormatter.ScoreLabel((int)Math.Round(avg2), tr) : "—",
            s.AverageScore is { } avg3 ? ScoreBrush((int)Math.Round(avg3)) : null));
        tiles.Children.Add(MetricTile(L("ORTALAMA DİKEY HIZ", "AVG TOUCHDOWN VS"),
            s.AverageRate is { } rate ? $"{N(rate, "F0")} fpm" : "—", L("Tüm puanlı inişler", "Across scored landings")));
        LogbookContent.Children.Add(tiles);

        var medalsCard = LogCard(new Thickness(16, 12, 16, 14));
        var medalsStack = new StackPanel();
        var medalsHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var streakText = Text(L($"Güncel SOP Serisi: {s.CurrentSopStreak}  ·  En İyi Seri: {s.BestSopStreak}", $"Current SOP Streak: {s.CurrentSopStreak}  ·  Best Streak: {s.BestSopStreak}"),
            13, false, FontWeights.Bold);
        streakText.Foreground = Theme.Brush(s.CurrentSopStreak > 0 ? "Ok" : "TextDim");
        DockPanel.SetDock(streakText, Dock.Right);
        medalsHeader.Children.Add(streakText);
        medalsHeader.Children.Add(Text(L("Toplam Kaptan Madalyaları", "Total Captain Awards"), 15, false, FontWeights.Bold));
        medalsStack.Children.Add(medalsHeader);

        var medalsGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        Border MedalCounterTile(string asset, string title, int count, string accentKey)
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 8, 0)
            };
            box.SetResourceReference(Border.BackgroundProperty, count > 0 ? "ActiveRow" : "SurfaceAlt");
            box.SetResourceReference(Border.BorderBrushProperty, count > 0 ? accentKey : "Border");
            var row = new DockPanel();
            var img = new Image { Width = 46, Height = 46, Margin = new Thickness(0, 0, 10, 0), Opacity = count > 0 ? 1.0 : 0.45 };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            try { img.Source = new System.Windows.Media.Imaging.BitmapImage(new Uri($"pack://application:,,,/{asset}")); } catch { }
            DockPanel.SetDock(img, Dock.Left);
            row.Children.Add(img);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var num = Text($"{count}×", 18, false, FontWeights.Bold);
            if (count > 0) num.SetResourceReference(TextBlock.ForegroundProperty, accentKey);
            txt.Children.Add(num);
            txt.Children.Add(Text(title, 12, true));
            row.Children.Add(txt);
            box.Child = row;
            return box;
        }
        medalsGrid.Children.Add(MedalCounterTile("award_sop.png", L("Tam SOP", "Full SOP"), s.SopAwards, "Warn"));
        medalsGrid.Children.Add(MedalCounterTile("award_zero.png", L("Sıfır Uyuşmazlık", "Zero Mismatch"), s.ZeroMismatchAwards, "Ok"));
        medalsGrid.Children.Add(MedalCounterTile("award_perfect.png", L("Kusursuz Uçuş", "Perfect Flight"), s.PerfectAwards, "Accent"));
        medalsStack.Children.Add(medalsGrid);
        medalsCard.Child = medalsStack;
        LogbookContent.Children.Add(medalsCard);

        bool hasFo = s.SopAwards >= 1;
        bool hasCapt = s.BestSopStreak >= 3 || s.SopAwards >= 5;
        bool hasChief = s.BestSopStreak >= 5 && s.PerfectAwards >= 3;
        string currentRank = hasChief
            ? L("Baş Kaptan (Check Airman)", "Chief Captain (Check Airman)")
            : hasCapt
                ? L("Hat Kaptanı", "Line Captain")
                : hasFo
                    ? L("Yardımcı Pilot (First Officer)", "First Officer")
                    : L("Henüz rütbe yok (İlk Tam SOP bekleniyor)", "No rank yet (Complete 1 Full SOP)");

        var ranksCard = LogCard(new Thickness(16, 12, 16, 14));
        var ranksStack = new StackPanel();
        var ranksTop = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var rankPill = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 3, 10, 3),
            HorizontalAlignment = HorizontalAlignment.Right,
            BorderThickness = new Thickness(1)
        };
        rankPill.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        rankPill.SetResourceReference(Border.BorderBrushProperty, hasChief ? "Accent" : hasCapt ? "Warn" : hasFo ? "Ok" : "Border");
        rankPill.Child = Text(currentRank, 11.5, false, FontWeights.SemiBold);
        DockPanel.SetDock(rankPill, Dock.Right);
        ranksTop.Children.Add(rankPill);
        ranksTop.Children.Add(Text(L("Kaptan Rütbesi & Kilometre Taşları", "Captain Ranks & Milestones"), 15, false, FontWeights.Bold));
        ranksStack.Children.Add(ranksTop);

        var ranksGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        Border RankTile(string asset, string title, string rule, bool unlocked, bool isCurrent, string accentKey)
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(isCurrent ? 1.5 : 1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Opacity = unlocked ? 1.0 : 0.45
            };
            box.SetResourceReference(Border.BackgroundProperty, unlocked ? "ActiveRow" : "SurfaceAlt");
            box.SetResourceReference(Border.BorderBrushProperty, isCurrent ? accentKey : unlocked ? accentKey : "Border");
            var row = new DockPanel();
            var img = new Image
            {
                Width = 46,
                Height = 46,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            try { img.Source = new System.Windows.Media.Imaging.BitmapImage(new Uri($"pack://application:,,,/{asset}")); } catch { }
            DockPanel.SetDock(img, Dock.Left);
            row.Children.Add(img);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var ttl = Text(title, 13, false, FontWeights.Bold);
            if (unlocked) ttl.SetResourceReference(TextBlock.ForegroundProperty, accentKey);
            txt.Children.Add(ttl);
            txt.Children.Add(Text(rule, 11, true));
            txt.Children.Add(Text(unlocked ? L("Açık ✓", "Unlocked ✓") : L("Kilitli", "Locked"), 11, !unlocked, FontWeights.SemiBold));
            row.Children.Add(txt);
            box.Child = row;
            return box;
        }
        ranksGrid.Children.Add(RankTile("rank_fo.png", L("Yardımcı Pilot", "First Officer"), L("1+ Tam SOP uçuşu", "1+ Full SOP flight"), hasFo, hasFo && !hasCapt && !hasChief, "Ok"));
        ranksGrid.Children.Add(RankTile("rank_captain.png", L("Hat Kaptanı", "Line Captain"), L("3+ seri veya 5+ Tam SOP", "3+ streak or 5+ Full SOP"), hasCapt, hasCapt && !hasChief, "Warn"));
        ranksGrid.Children.Add(RankTile("rank_chief.png", L("Baş Kaptan", "Check Airman"), L("5+ seri & 3+ Kusursuz", "5+ streak & 3+ Perfect"), hasChief, hasChief, "Accent"));
        ranksStack.Children.Add(ranksGrid);
        ranksCard.Child = ranksStack;
        LogbookContent.Children.Add(ranksCard);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = LogCard(new Thickness(16, 12, 16, 12));
        var ls = new StackPanel();
        ls.Children.Add(Text(L("En Çok Uçulan Uçaklar", "Top Aircraft"), 15, false, FontWeights.Bold));
        if (s.Aircraft.Length == 0) ls.Children.Add(Text("—", 13, true));
        foreach (var (name, cnt) in s.Aircraft)
            ls.Children.Add(Text($"• {name}  ({cnt})", 13.5));
        if (s.Best is { } best)
        {
            ls.Children.Add(new Border { Height = 10 });
            ls.Children.Add(Text(L("En İyi İniş", "Best Landing"), 14, false, FontWeights.Bold));
            ls.Children.Add(Text($"🏆 {best.Landing.Score}/100  ·  {best.Flight.Departure} → {best.Flight.Arrival}  ·  {best.Flight.Aircraft}", 13));
        }
        left.Child = ls;
        grid.Children.Add(left);

        var right = LogCard(new Thickness(16, 12, 16, 12));
        var rs = new StackPanel();
        rs.Children.Add(Text(L("En Çok Kullanılan Meydanlar", "Top Airports"), 15, false, FontWeights.Bold));
        if (s.Airports.Length == 0) rs.Children.Add(Text("—", 13, true));
        foreach (var (icao, cnt) in s.Airports)
            rs.Children.Add(Text($"• {icao}  ({cnt})", 13.5));
        if (s.Lowest is { } low)
        {
            rs.Children.Add(new Border { Height = 10 });
            rs.Children.Add(Text(L("En Düşük Puanlı İniş", "Lowest Scored Landing"), 14, false, FontWeights.Bold));
            rs.Children.Add(Text($"• {low.Landing.Score}/100  ·  {low.Flight.Departure} → {low.Flight.Arrival}  ·  {low.Flight.Aircraft}", 13, true));
        }
        right.Child = rs;
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);
        LogbookContent.Children.Add(grid);
    }

    private FrameworkElement BuildFlareCanvas(LandingReplayFrame[]? frames, bool tr)
    {
        if (frames is not { Length: >= 3 })
            return Text(L("Yaklaşma tekrarı verisi bu kayıtta yok.", "No final approach replay samples in this record."), 12.5, true);

        const double w = 430, h = 135, padL = 34, padR = 12, padT = 12, padB = 22;
        double plotW = w - padL - padR, plotH = h - padT - padB;
        double minT = frames.Min(f => f.Seconds), maxT = Math.Max(minT + 1, frames.Max(f => f.Seconds));
        double maxAgl = Math.Max(100, frames.Max(f => f.AglFt));
        double minIas = frames.Min(f => f.IasKt) - 5, maxIas = Math.Max(minIas + 15, frames.Max(f => f.IasKt) + 5);

        double X(double t) => padL + (t - minT) / (maxT - minT) * plotW;
        double YAgl(double agl) => padT + (1 - Math.Clamp(agl / maxAgl, 0, 1)) * plotH;
        double YIas(double ias) => padT + (1 - Math.Clamp((ias - minIas) / (maxIas - minIas), 0, 1)) * plotH;

        var canvas = new Canvas { Width = w, Height = h, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        canvas.Children.Add(new Line { X1 = padL, Y1 = padT + plotH, X2 = padL + plotW, Y2 = padT + plotH, Stroke = Theme.Brush("Border"), StrokeThickness = 1 });

        if (minT <= 0 && maxT >= 0)
        {
            double tx = X(0);
            canvas.Children.Add(new Line
            {
                X1 = tx, Y1 = padT, X2 = tx, Y2 = padT + plotH,
                Stroke = Theme.Brush("Warn"), StrokeThickness = 1, StrokeDashArray = new DoubleCollection([3, 3])
            });
            var tdLbl = Text("TD", 10, true, FontWeights.Bold);
            Canvas.SetLeft(tdLbl, tx - 8);
            Canvas.SetTop(tdLbl, padT + plotH + 3);
            canvas.Children.Add(tdLbl);
        }

        var aglLine = new Polyline { Stroke = Theme.Brush("Accent"), StrokeThickness = 2.2 };
        var iasLine = new Polyline { Stroke = Theme.Brush("Ok"), StrokeThickness = 1.6, Opacity = 0.85 };
        foreach (var f in frames)
        {
            aglLine.Points.Add(new Point(X(f.Seconds), YAgl(f.AglFt)));
            iasLine.Points.Add(new Point(X(f.Seconds), YIas(f.IasKt)));
        }
        canvas.Children.Add(iasLine);
        canvas.Children.Add(aglLine);

        var topLbl = Text($"{maxAgl:0} ft", 10, true);
        Canvas.SetLeft(topLbl, 0);
        Canvas.SetTop(topLbl, padT - 4);
        canvas.Children.Add(topLbl);

        var botLbl = Text("0 ft", 10, true);
        Canvas.SetLeft(botLbl, 6);
        Canvas.SetTop(botLbl, padT + plotH - 10);
        canvas.Children.Add(botLbl);

        var legend = Text(tr ? "━ İrtifa (AGL ft)   ━ Hız (IAS kt)   ┆ Teker koyma (TD)" : "━ Altitude (AGL ft)   ━ IAS (kt)   ┆ Touchdown (TD)", 11, true);
        var wrap = new StackPanel();
        wrap.Children.Add(canvas);
        wrap.Children.Add(legend);
        return wrap;
    }

    private FrameworkElement BuildRouteCanvas(JournalPoint[] pts, bool tr)
    {
        if (pts is not { Length: >= 2 })
            return Text(L("GPS rota izi kaydı yok.", "No GPS track points recorded."), 12, true);

        const double w = 430, h = 95, pad = 12;
        double minLat = pts.Min(p => p.Latitude), maxLat = pts.Max(p => p.Latitude);
        double minLon = pts.Min(p => p.Longitude), maxLon = pts.Max(p => p.Longitude);
        double spanLat = Math.Max(0.01, maxLat - minLat);
        double spanLon = Math.Max(0.01, (maxLon - minLon) * Math.Cos((minLat + maxLat) * 0.5 * Math.PI / 180));

        double X(double lon) => pad + ((lon - minLon) * Math.Cos((minLat + maxLat) * 0.5 * Math.PI / 180)) / spanLon * (w - 2 * pad);
        double Y(double lat) => pad + (1 - (lat - minLat) / spanLat) * (h - 2 * pad);

        var border = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(2), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        border.SetResourceReference(Border.BackgroundProperty, "Bg");
        var canvas = new Canvas { Width = w, Height = h };
        var poly = new Polyline { Stroke = Theme.Brush("Accent"), StrokeThickness = 2 };
        foreach (var p in pts) poly.Points.Add(new Point(X(p.Longitude), Y(p.Latitude)));
        canvas.Children.Add(poly);

        void Dot(JournalPoint pt, string brushKey)
        {
            var el = new Ellipse { Width = 8, Height = 8, Fill = Theme.Brush(brushKey) };
            Canvas.SetLeft(el, X(pt.Longitude) - 4);
            Canvas.SetTop(el, Y(pt.Latitude) - 4);
            canvas.Children.Add(el);
        }
        Dot(pts[0], "TextDim");
        Dot(pts[^1], "Ok");
        border.Child = canvas;
        return border;
    }

    private static Border LogCard(Thickness padding)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = padding,
            Margin = new Thickness(0, 0, 0, 8),
            BorderThickness = new Thickness(1)
        };
        b.SetResourceReference(Border.BackgroundProperty, "Surface");
        b.SetResourceReference(Border.BorderBrushProperty, "Border");
        return b;
    }

    private Border MetricTile(string label, string value, string sub, Brush? valueBrush = null)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 0, 6, 6),
            BorderThickness = new Thickness(1)
        };
        b.SetResourceReference(Border.BackgroundProperty, "Surface");
        b.SetResourceReference(Border.BorderBrushProperty, "Border");
        var st = new StackPanel();
        st.Children.Add(Text(label, 10.5, true, FontWeights.Bold));
        var vTxt = Text(value, 18, false, FontWeights.Bold);
        if (valueBrush is not null) vTxt.Foreground = valueBrush;
        vTxt.Margin = new Thickness(0, 2, 0, 1);
        st.Children.Add(vTxt);
        st.Children.Add(Text(sub, 11.5, true));
        b.Child = st;
        return b;
    }

    private static Brush ScoreBrush(int score) => Theme.Brush(score switch
    {
        >= 75 => "Ok",
        >= 50 => "Warn",
        _ => "Danger"
    });

    private static string StateText(JournalState state, bool tr) => state switch
    {
        JournalState.Completed => tr ? "Tamamlandı" : "Completed",
        JournalState.Incomplete => tr ? "Kısmi kayıt" : "Partial",
        JournalState.Interrupted => tr ? "Yarıda kesildi" : "Interrupted",
        JournalState.InProgress => tr ? "Uçuş sürüyor" : "In flight",
        _ => "—"
    };

    private static string MarkLabel(JournalMark mark, bool tr) => mark switch
    {
        JournalMark.Parked => tr ? "Park" : "Parked",
        JournalMark.Takeoff => tr ? "Kalkış" : "Take-off",
        JournalMark.ObservedAirborne => tr ? "Havada başlangıç" : "Airborne",
        JournalMark.Cruise => tr ? "Seyir" : "Cruise",
        JournalMark.Descent => tr ? "Alçalma" : "Descent",
        JournalMark.Approach => tr ? "Yaklaşma" : "Approach",
        JournalMark.GoAround => tr ? "Pas geçme" : "Go-around",
        JournalMark.Touchdown => tr ? "Teker koyma" : "Touchdown",
        JournalMark.Finished => tr ? "Bitti" : "Finished",
        JournalMark.Interrupted => tr ? "Kesildi" : "Interrupted",
        _ => mark.ToString()
    };
}
