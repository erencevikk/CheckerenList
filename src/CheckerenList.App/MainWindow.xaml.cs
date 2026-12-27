using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CheckerenList.Core;
using CheckerenList.Sim;

namespace CheckerenList.App;

public partial class MainWindow : Window
{
    private readonly StartOptions options;
    private readonly SettingsStore store = new();
    private readonly SpeechService speech;
    private readonly VoiceInput voice;
    private readonly CopilotSession session;
    private readonly FlightStore flightStore = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly List<HistoryEntry> history = [];
    private Bindings? bindings;
    private readonly Joysticks joysticks = new();

    /// <summary>Push-to-talk is held: the keyboard key or the controller button, whichever is assigned.</summary>
    private volatile bool joystickPushDown;
    private volatile bool joystickRadioDown;
    private bool PushDown() => bindings?.PushToTalkDown() == true || joystickPushDown;
    private bool RadioDown() => bindings?.RadioPttDown() == true || joystickRadioDown;
    private TrayIcon? tray;
    private SimLoop? loop;
    private ReplaySource? replay;
    private Snapshot latest = new();
    private MiniWindow? mini;
    private NoticeWindow? noticeWindow;
    private readonly NoticeBoard notices = new();
    private Notice? sample;
    private DateTimeOffset sampleUntil;
    private CreatorCard? card;
    private ReleaseCheck? release;
    private bool checkingRelease;
    private readonly CancellationTokenSource lifetime = new();
    private List<string> profileErrors = [];
    private string heard = "", autoAccepted = "";
    private DateTimeOffset lastRender;
    private bool rendering = true, closed, quitting;

    private AppSettings Settings => store.Current;
    private string L(string tr, string en) => I18n.T(Settings.Language, tr, en);
    private string LF(string trFmt, string enFmt, params object?[] args) => I18n.F(Settings.Language, trFmt, enFmt, args);

    public MainWindow(StartOptions options)
    {
        this.options = options;
        Theme.Apply(Settings.DayTheme);
        InitializeComponent();
        var logo = Theme.Logo();
        Logo.Source = logo;

        speech = new SpeechService(() => Settings) { Muted = options.Muted };
        voice = new VoiceInput(() => Settings, MicrophoneGate);
        voice.Heard += result => Dispatcher.BeginInvoke(() => OnHeard(result));
        voice.Unsure += result => Dispatcher.BeginInvoke(() => OnUnsure(result));
        session = new CopilotSession(speech, store, Settings.Choices);
        session.Engine.SetMode(Settings.Mode);
        session.Engine.KeyAnswer = Settings.KeyAnswer;
        session.Engine.AnnounceElectronicChecklist = Settings.AnnounceElectronicChecklist;
        session.Engine.Recorded += OnRecorded;
        session.Engine.NegativeIssued += (_, _, _) => Dispatcher.BeginInvoke(() => { FlashHeroWarning(); noticeWindow?.FlashWarning(); });
        session.Engine.Changed += () => rendering = true;
        session.ProfileChanged += OnProfileChanged;
        session.Trace += line =>
        {
            UpdateFlightLogContext();
            Log.Flight($"[{session.Profile?.Id} {session.Snapshot.Sim.Id()}{(session.Snapshot.Replay ? " replay" : "")}] {line}");
        };
        session.SetObserveAutomaticTiming(Settings.ObserveAutomaticTiming);
        Log.Flight("--- started " + LaunchControl.Version + (Settings.Timing.Length > 0 ? " timing " + Settings.Timing : ""));
        session.PhaseEventRaised += e => { if (e.Kind != PhaseEventKind.Changed) Log.Write($"phase event {e.Kind} {e.From}->{e.To}"); };
        LoadProfiles();
        session.Remember(FlightStore.Load(options.Replay is not null));

        WireControls();
        InitExtensions();
        ApplyLanguage();

        SourceInitialized += (_, _) =>
        {
            bindings = new Bindings((HwndSource)PresentationSource.FromVisual(this)!);
            bindings.Pressed += action => OnAction(action);
            bindings.Apply(Settings.Bindings);
            OnReady();
        };
        Loaded += (_, _) => OnReady();
        Closing += OnClosing;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    private void LoadProfiles()
    {
        var load = ProfileLibrary.Load(AppPaths.Shared("profiles"), AppPaths.UserProfiles);
        session.Profiles = load.Profiles;
        session.SetTiming(Settings.Timing);
        session.SetSingleEngineTaxi(Settings.SingleEngineTaxi);
        profileErrors = load.Errors;
        foreach (var error in load.Errors) Log.Write("profile " + error);
    }

    private bool ready;
    private void OnReady()
    {
        if (ready) return;
        ready = true;
        Topmost = Settings.AlwaysOnTop;
        if (Settings.ShowMiniPanel) ToggleMini(true);
        if (options.Screenshot is null)
        {
            try
            {
                tray = new TrayIcon(ShowFromTray, () => ToggleMini(mini is null), Quit);
                tray.Language(Settings.Language);
            }
            // Without an icon the window must not be able to hide: the X then quits.
            catch (Exception e) { Log.Write("tray icon", e); tray = null; }
        }
        loop = new SimLoop(Settings, s => Dispatcher.BeginInvoke(() => { if (replay is null) latest = s; }));
        if (options.Replay is { } file) StartReplay(file);
        else loop.Start(session.Profile);
        if (options.FromMsfs) simulatorExit = new SimulatorExitGate(SimulatorExitGate.RunningProcesses);
        timer.Tick += (_, _) => Tick();
        timer.Start();
        // A short press must not fall between two screen ticks.
        controllerButtons.Tick += (_, _) => PollControllerButtons();
        controllerButtons.Start();
        bool showedNews = false;
        if (store.IsFirstRun && options.Screenshot is null && !options.Isolated && !options.FromMsfs)
        {
            var welcome = new WelcomeWindow(Settings, !LaunchControl.IsBuildOutput) { Owner = this };
            if (welcome.ShowDialog() == true) store.CompleteInitialSetup(LaunchControl.Version);
            Theme.Apply(Settings.DayTheme);
            ApplyLanguage();
        }
        else if (options.Screenshot is null && !options.Isolated && !options.FromMsfs)
        {
            var notes = ReleaseNotes.ToShow(Settings.LastSeenVersion, LaunchControl.Version, store.IsFirstRun);
            if (notes.Count > 0)
            {
                var window = new WhatsNewWindow(this, notes, Settings.Language);
                window.ContentRendered += (_, _) => RememberCurrentVersion();
                window.Show();
                showedNews = true;
            }
            else RememberCurrentVersion();
        }
        // MSFS 2024 EFB app: offer to install/update at startup (PilotPing-style); silently update when started by MSFS.
        if (options.Screenshot is null && !options.Isolated)
        {
            if (options.FromMsfs) SyncEfbPackageSilently();
            else if (showedNews) SyncEfbPackageSilently();
            else Dispatcher.BeginInvoke(new Action(TryShowEfbStartupOffer), DispatcherPriority.ApplicationIdle);
        }
        if (options.Card) ShowCard(options.FromMsfs);
        UpdateBannerDismiss.Click += (_, _) => UpdateBanner.Visibility = Visibility.Collapsed;
        UpdateBannerOpen.Click += (_, _) =>
        {
            if (release?.Page is { } page)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
        };
        if (options.CheckUpdates && Settings.CheckUpdates) _ = CheckForUpdates();
        if (options.Tab is { } tab)
        {
            if (int.TryParse(tab, out int index)) Tabs.SelectedIndex = index;
            else if (tab.Equals("logbook", StringComparison.OrdinalIgnoreCase)) Tabs.SelectedItem = TabLogbook;
            else if (tab.Equals("logbook-demo", StringComparison.OrdinalIgnoreCase)) OpenDemoLogbookReport();
            else if (tab.Equals("sounds", StringComparison.OrdinalIgnoreCase)) { TabSounds.Visibility = Visibility.Visible; Tabs.SelectedItem = TabSounds; }
            else if (tab.Equals("settings", StringComparison.OrdinalIgnoreCase)) Tabs.SelectedItem = TabSettings;
            else if (options.Isolated && tab.Equals("notice-demo", StringComparison.OrdinalIgnoreCase)) ShowSampleNotice();
            else if (options.Isolated && tab.Equals("efb-offer-demo", StringComparison.OrdinalIgnoreCase)) ShowEfbOfferDemo();
            else if (options.Isolated && tab.Equals("settings-efb", StringComparison.OrdinalIgnoreCase))
            {
                Tabs.SelectedItem = TabSettings;
                var scrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                int tries = 0;
                scrollTimer.Tick += (_, _) => { if (++tries > 6) scrollTimer.Stop(); else ScrollSettingsToEfb(); };
                scrollTimer.Start();
            }
        }
        PrepareVoiceGuide();
        if (options.CardPhrases) { cardPhrases = true; rendering = true; }
        if (options.Screenshot is { } shot)
        {
            var once = new DispatcherTimer { Interval = TimeSpan.FromSeconds(options.AfterSeconds) };
            once.Tick += (_, _) => { once.Stop(); Render(); UpdateLayout(); SaveScreenshot(shot); Close(); };
            once.Start();
        }
    }

    private void RememberCurrentVersion()
    {
        if (AppVersion.Parse(Settings.LastSeenVersion) is { } seen && seen.CompareTo(LaunchControl.Version) >= 0) return;
        Settings.LastSeenVersion = LaunchControl.Version.ToString();
        store.Save();
    }

    /// <summary>The creator's card, on every start. The compact form never takes focus from the simulator.</summary>
    private void ShowCard(bool compact)
    {
        card?.Close();
        var shown = new CreatorCard(compact, Settings.Language, LaunchControl.Version.ToString(),
            () => { WindowState = WindowState.Normal; Activate(); });
        if (!compact) { shown.Owner = this; shown.Topmost = Topmost; }
        shown.Closed += (_, _) => { if (ReferenceEquals(card, shown)) card = null; };
        card = shown;
        ShowCardUpdate();
        shown.Show();
    }

    private async Task CheckForUpdates()
    {
        if (checkingRelease) return;
        checkingRelease = true;
        release = null;
        ShowCardUpdate();
        try { release = await ReleaseUpdates.CheckAsync(LaunchControl.Version, lifetime.Token); }
        catch (OperationCanceledException) { return; }
        catch (Exception e) { Log.Write("update check", e); release = new(ReleaseCheckState.Unavailable); }
        finally { checkingRelease = false; }
        if (closed) return;
        Log.Flight($"update check: {release?.State} {release?.Version} fromMsfs={options.FromMsfs}");
        ShowCardUpdate();
        if (release?.State == ReleaseCheckState.NewRelease)
        {
            RefreshUpdateBanner();
            UpdateBanner.Visibility = Visibility.Visible;
            if (release.Version is { } nextVersion)
                tray?.NotifyUpdate(nextVersion.ToString(), Settings.Language);
            bool reveal = RevealMainWindowForUpdate(options.FromMsfs, WindowState == WindowState.Minimized, !IsVisible);
            if (options.FromMsfs || reveal) card?.Close();
            if (reveal) ShowFromTray();
        }
        BuildSettings();
        rendering = true;
    }

    private void RefreshUpdateBanner()
    {
        if (release?.State != ReleaseCheckState.NewRelease) return;
        UpdateBannerText.Text = LF(
            "Yeni sürüm yayınlandı: v{0} (şu anki v{1})",
            "New version available: v{0} (current v{1})",
            release.Version, LaunchControl.Version);
        UpdateBannerOpen.Content = L("Yeni sürümü indir", "Download update");
    }

    private string UpdateText() => release?.State switch
    {
        ReleaseCheckState.Current => LF("Güncel sürümü kullanıyorsun (v{0}).", "You have the latest version (v{0}).", LaunchControl.Version),
        ReleaseCheckState.NewRelease => LF("Yeni sürüm var: v{0}", "New version available: v{0}", release.Version),
        ReleaseCheckState.NothingPublished => L("GitHub'da herkese açık bir sürüme erişilemedi.", "No public release could be reached on GitHub."),
        ReleaseCheckState.Unavailable => L("Güncelleme denetlenemedi (internet veya GitHub).", "Could not check for updates."),
        _ => checkingRelease ? L("Güncelleme denetleniyor…", "Checking for updates…")
            : LF("Sürüm v{0}", "Version {0}", LaunchControl.Version)
    };

    private void ShowCardUpdate() => card?.ShowUpdate(UpdateText(), release?.State == ReleaseCheckState.NewRelease ? release.Page : null);

    private void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        if (TickSimulatorExit(now)) return;
        if (replay is not null)
        {
            // Example data runs on the same one-second cadence as SimConnect.
            if (now - latest.Time >= TimeSpan.FromSeconds(0.5) || !latest.Replay) latest = replay.PollAsync(default).Result;
        }
        UpdateRadioPtt();
        if (practice is not null) { TickFirstFlightPractice(); return; }
        UpdateChecklistPtt();
        TickExtensions(now);
        session.Tick(latest, now);
        UpdateFlightLogContext();
        PostTickExtensions(now);
        TickTenThousandFlow(now);
        if (session.Capture() is { } flight) flightStore.Save(flight);
        if (options.AutoAccept && session.Offer is { } offer && !session.Engine.Active && autoAccepted != offer.Id)
        {
            autoAccepted = offer.Id;
            session.AcceptOffer();
        }
        voice.Context = VoiceContext();
        UpdateMicrophone();
        MicLevel.Value = voice.Level;
        noticeWindow?.SetVoiceState(voice.Accepting, voice.Level);
        if (rendering || now - lastRender > TimeSpan.FromMilliseconds(500)) Render();
    }

    // ---------------- microphone and commands ----------------

    private bool MicrophoneGate()
    {
        // The copilot must never hear itself: nothing is accepted while it talks and shortly after.
        bool radio = RadioDown();
        if (practice is { } drill)
        {
            bool quiet = speech.SilentFor >= 350;
            voice.SuppressedBySpeech = radio || !quiet;
            return !radio && quiet && (drill.MouseHeld || Settings.PushToTalk && PushDown());
        }
        bool pushed = Settings.PushToTalk && PushDown();
        // With the key held the copilot has been told to be quiet, so a short pause for the echo is enough.
        // An open microphone waits longer, which includes the output device latency.
        // With push-to-talk the longer wait must not apply on release either: it dropped short answers.
        bool talking = speech.SilentFor < (Settings.PushToTalk ? 350 : 900);
        voice.SuppressedBySpeech = talking || radio || VoiceBlockedByAtc;
        return !voice.SuppressedBySpeech && (!Settings.PushToTalk || pushed);
    }

    private bool VoiceBlockedByAtc => !Settings.PushToTalk && session.AtcAudioActive;
    private bool pushWasDown;

    private readonly DispatcherTimer controllerButtons = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private readonly Dictionary<string, bool> controllerHeld = [];

    /// <summary>"Confirm" and "hold" on a controller: act once when the button goes down.</summary>
    private void PollControllerButtons()
    {
        if (closed || joystickAssign?.IsEnabled == true)
        {
            controllerHeld.Clear();   // a button held while being assigned must not act when assigning ends
            return;
        }
        bool anyJoystick = Settings.JoystickPtt.Length + Settings.JoystickRadioPtt.Length +
            Settings.JoystickConfirm.Length + Settings.JoystickHold.Length > 0;
        List<JoystickState> states = anyJoystick ? joysticks.ReadAll() : [];
        bool Held(string value) => JoystickButton.Parse(value) is { } binding && binding.IsDown(states);
        joystickPushDown = Held(Settings.JoystickPtt);
        joystickRadioDown = Held(Settings.JoystickRadioPtt);
        UpdateRadioPtt();
        UpdateChecklistPtt();
        foreach (var (action, value) in new[] { ("confirm", Settings.JoystickConfirm), ("hold", Settings.JoystickHold) })
        {
            if (JoystickButton.Parse(value) is not { } binding) continue;
            bool present = states.Any(binding.Matches);
            if (!present) { controllerHeld.Remove(value); continue; }
            bool down = binding.IsDown(states);
            // The first look only notes the position: a switch that is already on is not a press.
            if (!session.RadioPttHeld && controllerHeld.TryGetValue(value, out bool was) && down && !was) OnAction(action);
            controllerHeld[value] = down;
        }
    }

    private void UpdateRadioPtt()
    {
        bool radio = RadioDown();
        if (radio == session.RadioPttHeld) return;
        session.SetRadioPtt(radio);
        if (radio) voice.Stop();
        rendering = true;
    }

    private bool PushToTalkAssigned => Settings.Bindings.ContainsKey("ptt") ||
        CheckerenList.Core.JoystickButton.Parse(Settings.JoystickPtt) is not null;

    /// <summary>With push-to-talk the pilot can speak at any moment and in any mode; an open microphone is
    /// only used in voice mode while there is something to answer.</summary>
    private bool studioOpen;
    private bool MicrophoneWanted => !studioOpen && !session.RadioPttHeld && !RadioDown() && latest.Connected && (Settings.PushToTalk
        ? PushToTalkAssigned
        : Settings.Mode == CopilotMode.Voice && (session.Engine.Active || session.Offer is not null));

    private void UpdateChecklistPtt()
    {
        bool pushed = Settings.PushToTalk && MicrophoneWanted && practice is null && timingVoicePreview is null && PushDown();
        bool pressed = pushed && !pushWasDown;
        pushWasDown = pushed;
        if (!pressed) return;
        if (speech.Busy) speech.Stop();
        session.PressChecklistPtt();
        rendering = true;
    }

    private void UpdateMicrophone()
    {
        if (!MicrophoneWanted)
        {
            if (voice.Listening) voice.Stop();
            return;
        }
        voice.Start();
        bool pushed = Settings.PushToTalk && PushDown();
        // The word list is not swapped in the middle of a phrase.
        // Flow sentences are only listened for with push-to-talk: an open microphone must not open checklists.
        if (!pushed)
        {
            var item = session.Engine.Current?.Item;
            var grammar = VoiceCommands.Vocabulary(item, session.Profile,
                Settings.PushToTalk ? session.FlowsNow : null, voice.UsesContextualDecoys);
            if (Settings.PushToTalk) grammar = grammar.Concat(session.TimingVoicePhrases).Append(timingPreviewPhrase).Where(phrase => phrase.Length > 0).Distinct();
            if (RelaxedVoice && item is null) grammar = grammar.Concat(VoiceCommands.LooseStartPhrases(session.Profile)).Distinct();
            voice.SetVocabulary(grammar, item);
        }
    }

    private string MicrophoneState()
    {
        if (!Settings.PushToTalk && Settings.Mode != CopilotMode.Voice) return L("Mikrofon kapalı", "Microphone off");
        if (Settings.PushToTalk && !PushToTalkAssigned) return L("Bas-konuş tuşu atanmadı", "Assign push-to-talk");
        if (voice.Error.Length > 0 && voice.Error != "model") return "Mic: " + voice.Error;
        if (voice.ModelFolder() is null) return L("Ses tanıma modeli kurulu değil", "No speech model installed");
        if (!voice.Listening) return L("Mikrofon beklemede", "Microphone idle");
        if (speech.Busy) return L("Yardımcı pilot konuşuyor", "Copilot speaking");
        return voice.Accepting ? L("● Dinliyor", "● Listening") : L("Bas-konuş bekliyor", "Hold push-to-talk");
    }

    /// <summary>For a few seconds the mini panel shows this instead of the cockpit reading.</summary>
    private DateTimeOffset unsureUntil;

    private void OnUnsure(RecognizedSpeech result)
    {
        var (text, about, confidence) = result;
        if (RoutePracticeVoice(result, accepted: false)) return;
        if (timingVoicePreview is { } preview) { preview(new RecognizedSpeech(text, "", Math.Min(confidence, 0.79))); return; }
        if (closed || session.RadioPttHeld || RadioDown() || VoiceBlockedByAtc || (!Settings.PushToTalk && Settings.Mode != CopilotMode.Voice)) return;
        if (about != VoiceContext()) return;
        if (TryStartLoosely(result)) return;
        if (TryApplyChecklistCorrection(result)) return;
        if (TryApplyFlexibleVoiceConfirm(result, fromUnsure: true)) return;
        bool unknown = text.Contains("[unk]");
        // An open microphone hears the whole room: there, only a doubtful match is worth telling.
        if (unknown && !Settings.PushToTalk) return;
        string words = text.Replace("[unk]", "").Trim();
        heard = unknown && words.Length == 0
            ? L("Emin olamadım: söylediğin, beklenen sözlerden hiçbirine benzemedi. Tekrar söyle ya da Onayla tuşuna bas.",
                "Not sure: that matched none of the expected words. Say it again or press Confirm.")
            : unknown
                ? LF("Emin olamadım: “{0}” gibi duydum (%{1:0}), yanında tanımadığım söz var — kabul edilmedi. Tekrar söyle ya da Onayla tuşuna bas.",
                    "Not sure: it sounded like “{0}” ({1:0}%) — not accepted. Say it again or press Confirm.",
                    words, confidence * 100)
                : LF("Emin olamadım: “{0}” gibi duydum (%{1:0}) — kabul edilmedi. Tekrar söyle ya da Onayla tuşuna bas.",
                    "Not sure: it sounded like “{0}” ({1:0}%) — not accepted. Say it again or press Confirm.",
                    words, confidence * 100);
        unsureUntil = DateTimeOffset.UtcNow.AddSeconds(8);
        ShowMiniVoiceFeedback(words, about);
        Log.Flight(FormattableString.Invariant($"voice not accepted: {LogValue(text)} {confidence:0.00} while asking {VoiceContext()}"));
        rendering = true;
    }

    private string VoiceContext() =>
        session.Engine.Current is { } run ? session.Engine.Checklist!.Id + "/" + run.Item.Id : "";

    private bool TryApplyChecklistCorrection(RecognizedSpeech result)
    {
        if (session.Engine.State != RunState.Running || result.Context != VoiceContext() ||
            result.CorrectedChecklistAnswer(session.Engine.Current?.Item) is not { } answer) return false;
        unsureUntil = default;
        miniVoiceFeedback = default;
        heard = $"{L("Duyulan", "Heard")}: “{result.Text}” → {answer.ToUpperInvariant()}";
        Log.Flight(FormattableString.Invariant($"voice corrected: {LogValue(result.Text)} -> {answer} {result.Confidence:0.00} while asking {result.Context}"));
        session.Command(VoiceCommandKind.Confirm, true, DateTimeOffset.UtcNow, answer);
        rendering = true;
        return true;
    }

    private bool RelaxedVoice => Settings.PushToTalk && Settings.VoiceStrictness == VoiceStrictness.Relaxed;

    /// <summary>Relaxed mode: "start", "after start" or anything with "checklist" opens a list.</summary>
    private bool TryStartLoosely(RecognizedSpeech result)
    {
        if (!RelaxedVoice || !result.ClearForFlow || result.Context != VoiceContext() ||
            VoiceCommands.Parse(result.Text, session.Engine.Current?.Item) is not (VoiceCommandKind.None or VoiceCommandKind.Start))
            return false;
        bool idle = !session.Engine.Active;
        var list = session.StartLoosely(result.Text);
        if (list is null && !(idle && VoiceCommands.AsksForChecklist(result.Text))) return false;
        unsureUntil = default;
        miniVoiceFeedback = default;
        if (list is null)
        {
            heard = $"{L("Duyulan", "Heard")}: “{result.Text}” — {L("öyle bir checklist yok, sırada bekleyen de yok", "no such checklist, and none is waiting")}";
            unsureUntil = DateTimeOffset.UtcNow.AddSeconds(8);
        }
        else heard = $"{L("Duyulan", "Heard")}: “{result.Text}” → {list.Title}";
        Log.Flight(FormattableString.Invariant($"voice loose start: {LogValue(result.Text)} -> {list?.Id ?? "none"} {result.Confidence:0.00}"));
        rendering = true;
        return true;
    }

    private bool TryApplyFlexibleVoiceConfirm(RecognizedSpeech result, bool fromUnsure)
    {
        if (Settings.VoiceStrictness == VoiceStrictness.Strict || session.Engine.State != RunState.Running ||
            session.Engine.Current?.Item is not { } item) return false;
        if (result.Context != VoiceContext()) return false;

        string answer;
        if (RelaxedVoice)
        {
            if (VoiceCommands.RelaxedAnswer(result.Text, item, session.Engine.LastCheck.State == CheckState.Met, result.Seconds)
                is not { } relaxed) return false;
            answer = relaxed;
        }
        else
        {
            string? inside = VoiceCommands.AnswerInside(result.Text, item);
            // With push-to-talk an unsure phrase counts only when a whole answer is in it.
            if (fromUnsure && (result.Confidence < 0.45 || (Settings.PushToTalk
                    ? inside is null
                    : result.Text.Contains("[unk]", StringComparison.Ordinal)))) return false;
            if (!VoiceCommands.IsFlexibleConfirm(result.Text, item)) return false;
            answer = VoiceCommands.Parse(result.Text, item) == VoiceCommandKind.Confirm ? result.Text : inside ?? "checked";
        }
        unsureUntil = default;
        miniVoiceFeedback = default;
        heard = item.Options.Count == 0 && !string.IsNullOrWhiteSpace(item.Response)
            ? $"{L("Sesle onaylandı", "Voice confirmed")} ✓ ({item.Response})"
            : $"{L("Sesle onaylandı", "Voice confirmed")} ✓";
        Log.Flight(FormattableString.Invariant($"voice flexible confirm: {LogValue(result.Text)} -> {answer} {result.Confidence:0.00} while asking {result.Context}"));
        session.Command(VoiceCommandKind.Confirm, true, DateTimeOffset.UtcNow, answer);
        rendering = true;
        return true;
    }

    private void OnHeard(RecognizedSpeech result)
    {
        if (session.RadioPttHeld || RadioDown()) return;
        if (RoutePracticeVoice(result, accepted: true)) return;
        if (timingVoicePreview is { } preview) { preview(result); return; }
        var (text, about, confidence) = result;
        if (closed || VoiceBlockedByAtc || (!Settings.PushToTalk && Settings.Mode != CopilotMode.Voice)) return;
        Log.Flight(FormattableString.Invariant($"voice heard: {LogValue(text)} {confidence:0.00} while asking {about}"));
        unsureUntil = default;
        miniVoiceFeedback = default;
        if (session.TimingVoiceTarget(text) is { } timingList)
        {
            string feedback = !Settings.PushToTalk ? L("bas-konuş gerekiyor", "push-to-talk required")
                : !result.ClearForFlow ? L("emin olamadım, tekrar söyle", "not sure, say it again")
                : session.TimingByVoice(timingList, DateTimeOffset.UtcNow) switch
                {
                    FlowResult.Started => L("checklist açıldı", "checklist opened"),
                    FlowResult.Queued => L("checklist sıraya alındı", "checklist queued"),
                    _ => L("başlatma tercihini, uçuş safhasını ve ön koşulları kontrol et", "check the start mode, flight phase and prerequisites")
                };
            heard = $"{timingList.Title} — {feedback}";
            rendering = true;
            return;
        }
        if (!result.ClearForFlow && VoiceCommands.ParseChecklist(text, session.Profile) is not null)
        {
            heard = $"{L("Duyulan", "Heard")}: “{text}” — {L("emin olamadım, tekrar söyle", "not sure, say it again")}";
            rendering = true;
            return;
        }
        if (session.StartByName(text, queueIfActive: true))
        {
            heard = $"{L("Duyulan", "Heard")}: “{text}”";
            rendering = true;
            return;
        }
        if (VoiceCommands.ParseFlow(text, session.Profile).Any())
        {
            string feedback = !Settings.PushToTalk ? L("akış cümlesi için bas-konuş gerekir", "flow sentences need push-to-talk")
                : !result.ClearForFlow ? L("emin olamadım, tekrar söyle", "not sure, say it again")
                : session.FlowByVoice(text) switch
                {
                    FlowResult.Started => L("checklist açıldı", "checklist opened"),
                    FlowResult.Queued => L("sıradaki checklist bu", "queued next"),
                    _ => L("şu an geçerli değil", "not valid now")
                };
            heard = $"{L("Duyulan", "Heard")}: “{text}” — {feedback}";
            rendering = true;
            return;
        }
        if (TryStartLoosely(result)) return;
        if (TryApplyChecklistCorrection(result)) return;
        var command = VoiceCommands.Parse(text, session.Engine.Current?.Item);
        if (command == VoiceCommandKind.None && about == VoiceContext() && TryApplyFlexibleVoiceConfirm(result, fromUnsure: false)) return;
        if (command == VoiceCommandKind.None && about == VoiceContext()) ShowMiniVoiceFeedback(text, about);
        heard = $"{L("Duyulan", "Heard")}: “{text}”" + (command == VoiceCommandKind.None ? " — " + L("komut değil", "not a command") : "");
        // Starting over loses the progress, so it asks for the same certainty as opening a checklist.
        // The relaxed thresholds do not reach the commands that lose progress or pass over an item.
        if ((command == VoiceCommandKind.Start && !result.ClearForFlow) ||
            (command == VoiceCommandKind.Restart && result.Confidence < VoiceInput.FlowConfidence) ||
            (command is VoiceCommandKind.Skip or VoiceCommandKind.Undo && result.Confidence < VoiceInput.MinimumConfidence))
        {
            heard += " — " + L("emin olamadım, tekrar söyle", "not sure, say it again");
            rendering = true;
            return;
        }
        // An answer that started while another item was open is dropped.
        if (command != VoiceCommandKind.Confirm || about == VoiceContext()) session.Command(command, true, DateTimeOffset.UtcNow, text);
        else Log.Flight($"answer rejected (voice): item changed from {about} to {VoiceContext()}");
        rendering = true;
    }

    private void OnAction(string action)
    {
        if (practice is { } drill)
        {
            if (action == "confirm") drill.ConfirmInput.Text = L("Onay tuşu algılandı ✓", "Confirm input detected ✓");
            return;
        }
        var command = action switch
        {
            "confirm" => VoiceCommandKind.Confirm,
            "repeat" => VoiceCommandKind.Repeat,
            "skip" => VoiceCommandKind.Skip,
            "restart" => VoiceCommandKind.Restart,
            "undo" => VoiceCommandKind.Undo,
            "hold" => session.Engine.State == RunState.Holding ? VoiceCommandKind.Resume : VoiceCommandKind.Hold,
            _ => VoiceCommandKind.None
        };
        if (action == "goaround")
        {
            session.GoAround();
            rendering = true;
            return;
        }
        if (action == "turnaround")
        {
            StartTurnaround(confirmIfActive: false);
            return;
        }
        if (action == "flow")
        {
            session.FlowNext();
            rendering = true;
            return;
        }
        // The confirm button also accepts a waiting checklist offer.
        if (command == VoiceCommandKind.Confirm && !session.Engine.Active) session.AcceptOffer();
        else session.Command(command, false, DateTimeOffset.UtcNow);
        rendering = true;
    }

    private void OnRecorded(HistoryEntry entry)
    {
        miniVoiceFeedback = default;
        miniConfirmation = entry.Status is "Verified" or "PilotVoice" or "PilotManual" ? entry : null;
        if (miniConfirmation is not null)
        {
            bool listCompleted = session.Engine.State == RunState.Completed;
            Dispatcher.BeginInvoke(() =>
            {
                FlashHeroConfirm();
                mini?.FlashConfirm();
                noticeWindow?.FlashConfirm();
                if (Settings.CockpitChime) CockpitChime.Play(listCompleted);
            });
        }
        UpdateFlightLogContext();
        Log.Flight(FlightLogItem(entry));
        history.Add(entry);
        try
        {
            Directory.CreateDirectory(AppPaths.History);
            File.AppendAllText(Path.Combine(AppPaths.History, entry.Time.ToLocalTime().ToString("yyyy-MM-dd") + ".jsonl"),
                System.Text.Json.JsonSerializer.Serialize(entry) + Environment.NewLine);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("history", e); }
        RenderHistory();
    }

    private (bool Connected, bool Replay, SimKind Sim, string Version, AircraftIdentity Aircraft,
        AircraftProfile? Profile, string Session, string Flight)? loggedFlight;

    private void UpdateFlightLogContext()
    {
        var snapshot = session.Snapshot;
        var current = (snapshot.Connected, snapshot.Replay, snapshot.Sim, snapshot.SimVersion, snapshot.Aircraft,
            Profile: snapshot.Connected ? session.Profile : null, snapshot.Session, snapshot.Flight);
        if (loggedFlight == current) return;
        loggedFlight = current;
        Log.FlightContext(FlightLogContext(LaunchControl.Version.ToString(), snapshot, current.Profile));
    }

    private static readonly System.Text.Json.JsonSerializerOptions FlightLogJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static string LogValue(string value) => System.Text.Json.JsonSerializer.Serialize(value, FlightLogJson);

    internal static string FlightLogContext(string version, Snapshot snapshot, AircraftProfile? profile) =>
        $"--- context app={version} source={(snapshot.Replay ? "replay" : snapshot.Connected ? "live" : "disconnected")} " +
        $"sim={snapshot.Sim.Id()} simVersion={LogValue(snapshot.SimVersion)} " +
        $"aircraft={LogValue(snapshot.Aircraft.Title)} model={LogValue(snapshot.Aircraft.Model)} " +
        $"variant={LogValue(AircraftIdentity.AircraftFolder(snapshot.Aircraft.Path))} " +
        $"profile={LogValue(profile?.Id ?? "")} profileVersion={LogValue(profile?.Version ?? "")}";

    /// <summary>An update notice never un-minimises the window an MSFS start keeps out of the foreground.</summary>
    internal static bool RevealMainWindowForUpdate(bool fromMsfs, bool minimized, bool hidden) =>
        !fromMsfs && (minimized || hidden);

    internal static string FlightLogItem(HistoryEntry entry) =>
        $"item {entry.Checklist}/{entry.Item} {LogValue(entry.Challenge)} result={entry.Status} " +
        $"answer={LogValue(entry.Answer)} telemetry={LogValue(entry.Reading)} mismatch={entry.Mismatch} noData={entry.NoData}";

    private void OnProfileChanged()
    {
        loop?.SetProfile(session.Profile);
        seenValues.Clear();
        BuildSignalRows();
        rendering = true;
    }

    // ---------------- sources ----------------

    private void StartReplay(string file)
    {
        try
        {
            var script = ReplayScript.Load(file);
            loop?.Stop();
            replay = new ReplaySource(script, language: () => Settings.Language);
            latest = new();
            session.Engine.Stop();
            session.Phase.Reset();
            session.Scheduler.Reset();
            session.ClearOffers();
            autoAccepted = "";
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidDataException)
        {
            MessageBox.Show(e.Message, "CheckerenList");
        }
        rendering = true;
    }

    private void StopReplay()
    {
        if (replay is null) return;
        replay.Dispose();
        replay = null;
        latest = new();
        session.Engine.Stop();
        session.Phase.Reset();
        session.Scheduler.Reset();
        session.ClearOffers();
        loop?.Start(session.Profile);
        rendering = true;
    }

    private void ToggleMini(bool show)
    {
        Settings.ShowMiniPanel = show;
        if (show && mini is null)
        {
            mini = new MiniWindow(Settings, OnAction, store.Save);
            mini.Closed += (_, _) =>
            {
                mini = null;
                if (closed) return;
                Settings.ShowMiniPanel = false;
                store.Save();
            };
        }
        else if (!show) mini?.Close();
        RenderMini(DateTimeOffset.UtcNow);
        if (!closed) store.Save();
        rendering = true;
    }

    /// <summary>The corner notification follows the same state as the window, also while the window is in the tray.</summary>
    private void UpdateNotice(DateTimeOffset now)
    {
        // The board is asked even while the notification is off, so that turning it on does not replay old news.
        var notice = notices.Next(session.Engine, session.Offer, now);
        if (sample is not null && now < sampleUntil) notice = sample;
        else sample = null;
        if (!Settings.CornerNotice && sample is null)
        {
            noticeWindow?.Present(null);
            return;
        }
        if (notice is null)
        {
            noticeWindow?.Present(null);
            return;
        }
        if (noticeWindow is null)
        {
            noticeWindow = new NoticeWindow();
            noticeWindow.DisplayMoved += monitor =>
            {
                if (Settings.CornerNoticeMonitor == monitor) return;
                Settings.CornerNoticeMonitor = monitor;
                store.Save();
                Dispatcher.BeginInvoke(BuildSettings);
            };
        }
        noticeWindow.SetMonitor(Settings.CornerNoticeMonitor);
        noticeWindow.SetPlacement(sample is not null);
        var engine = session.Engine;
        double noticeProgress = engine.State == RunState.Stopped || engine.Items.Count == 0 ? 0.0
            : engine.State == RunState.Completed ? 1.0
            : (double)engine.Items.Count(i => i.Done) / engine.Items.Count;
        var words = Words(notice, now);
        if (notice.Kind != NoticeKind.Complete)
            words = words with { Progress = noticeProgress, Completed = engine.State == RunState.Completed };
        noticeWindow.Present(sample is null ? words : words with
        {
            Note = L("Tercihini kaydetmek için bu kartı istediğin ekrana sürükle.", "Drag this card to the display you want to save.")
        });
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(() =>
    {
        if (closed) return;
        noticeWindow?.RefreshMonitor();
        mini?.RefreshDisplay();
        BuildSettings();
    }));

    private NoticeText Words(Notice notice, DateTimeOffset now)
    {
        string prefix = latest.Replay ? L("ÖRNEK VERİ · ", "EXAMPLE · ") : "";
        string Key(string action) => Settings.Bindings.TryGetValue(action, out var key) ? key : "";
        string unsure = now < unsureUntil ? heard : "";
        switch (notice.Kind)
        {
            case NoticeKind.Complete:
                return new(prefix + notice.Checklist, "", LF("✓ {0} tamamlandı · {1}/{1}", "✓ {0} complete · {1}/{1}", notice.Checklist, notice.Total), "", "", "", false, 1.0, true);
            case NoticeKind.AllSkipped:
                return new(prefix + notice.Checklist, "", AllSkippedText(), "", "", "", true);
            case NoticeKind.Expired:
                return new(prefix + notice.Checklist, "", L("Zamanı geçti, okunmadı", "Too late, not read"), "", "", "", true);
            case NoticeKind.Offer:
                string start = Key("confirm");
                return new(prefix + L("Sıradaki checklist", "Next checklist"), "", LF("{0} hazır", "{0} ready", notice.Checklist), "", "",
                    unsure.Length > 0 ? unsure
                    : start.Length > 0 ? LF("Başlatmak için: {0}", "To start: {0}", start)
                    : L("Başlatmak için adını söyle ya da penceredeki Onayla'ya bas", "Say its name, or press Confirm in the window"), unsure.Length > 0);
        }
        bool readOnly = Settings.Mode == CopilotMode.ReadOnly;
        bool choose = session.Engine.Current?.Item.Options.Count > 0;
        string confirm = Key("confirm");
        string note = notice.Holding ? L("Beklemede", "On hold") + (Key("hold") is { Length: > 0 } hold ? LF(" — devam: {0}", " — resume: {0}", hold) : "")
            : unsure.Length > 0 ? unsure
            : notice.Mismatch ? L("Kokpit farklı gösteriyor, kontrol et", "The cockpit shows otherwise, please check")
            : readOnly ? ""
            : choose ? (confirm.Length > 0
                ? LF("Geçerli seçeneği söyle veya onayla ({0})", "Say the valid option or confirm ({0})", confirm)
                : L("Geçerli seçeneği söyle veya pencereden onayla", "Say the valid option or confirm in the window"))
            : Settings.Mode == CopilotMode.Manual && confirm.Length > 0 ? LF("Onayla: {0}", "Confirm: {0}", confirm)
            : session.Engine.CanAutoAdvance ? L("Kokpitte doğru görülünce kendiliğinden geçer", "Moves on once the cockpit shows it") : "";
        return new(prefix + $"{notice.Checklist}  •  {notice.Number}/{notice.Total}",
            L("OKUNAN", "READING"), notice.Challenge,
            readOnly ? L("CEVAP", "RESPONSE") : L("SEN SÖYLE", "YOU SAY"), notice.Response.ToUpperInvariant(),
            note, !notice.Holding && (notice.Mismatch || unsure.Length > 0));
    }

    /// <summary>Lets the pilot see where it appears without waiting for a checklist.</summary>
    private void ShowSampleNotice()
    {
        sample = new Notice(NoticeKind.Item, "sample", "Before start", 2, 4, "Parking brake?", "Set");
        sampleUntil = DateTimeOffset.UtcNow.AddSeconds(15);
        rendering = true;
    }

    private static void ExpandExpanders(DependencyObject parent)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Expander expander && !expander.IsExpanded) expander.IsExpanded = true;
            ExpandExpanders(child);
        }
    }

    private static TextBlock? FindTextBlock(DependencyObject parent, string text)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBlock block && block.Text == text) return block;
            if (FindTextBlock(child, text) is { } found) return found;
        }
        return null;
    }

    /// <summary>Screenshot helper only (--data-dir --tab settings-efb): opens "Advanced settings" and scrolls to the EFB section.</summary>
    private void ScrollSettingsToEfb()
    {
        ExpandExpanders(SettingsPanel);
        showAdvancedSettings = true;
        UpdateLayout();
        var element = FindTextBlock(SettingsPanel, L("MSFS 2024 EFB tablet uygulaması", "MSFS 2024 EFB tablet app"));
        if (element is null) return;
        DependencyObject? parent = VisualTreeHelper.GetParent(SettingsPanel);
        while (parent is not null && parent is not ScrollViewer) parent = VisualTreeHelper.GetParent(parent);
        if (parent is not ScrollViewer scroll) return;
        try
        {
            var position = element.TransformToAncestor(scroll).Transform(new Point(0, 0));
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + position.Y - 10);
        }
        catch (InvalidOperationException) { }
    }

    private void SaveScreenshot(string path)
    {
        var root = (FrameworkElement)Content;
        double width = root.ActualWidth + 28, height = root.ActualHeight + 28;
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            d.DrawRectangle(Theme.Brush("Bg"), null, new Rect(0, 0, width, height));
            d.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None }, null, new Rect(14, 14, root.ActualWidth, root.ActualHeight));
        }
        var bitmap = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        if (mini is not null) mini.SaveScreenshot(Path.ChangeExtension(path, ".mini.png"));
        card?.SaveScreenshot(Path.ChangeExtension(path, ".card.png"));
        noticeWindow?.SaveScreenshot(Path.ChangeExtension(path, ".notice.png"));
        efbOffer?.SaveScreenshot(Path.ChangeExtension(path, ".efb-offer.png"));
    }

    /// <summary>Really ends the program: microphone, keys and simulator connection are released.</summary>
    public void Quit()
    {
        quitting = true;
        Close();
    }

    /// <summary>Brings the window back from the tray or the taskbar.</summary>
    public void ShowFromTray()
    {
        if (closed) return;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        // Windows may refuse to hand over the foreground; a moment on top makes the window visible anyway.
        bool wasTopmost = Topmost;
        Topmost = true;
        Topmost = wasTopmost;
    }

    private void HideToTray()
    {
        if (closed) return;
        card?.Close();
        Hide();
        tray?.ExplainOnce(Settings.Language);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!quitting && options.Screenshot is null && Settings.CloseToTray && tray is not null)
        {
            e.Cancel = true;
            // WPF does not allow hiding a window while it is still deciding whether to close.
            Dispatcher.BeginInvoke(HideToTray);
            return;
        }
        closed = true;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        tray?.Dispose();
        timer.Stop();
        controllerButtons.Stop();
        lifetime.Cancel();
        card?.Close();
        bindings?.Dispose();    // hotkeys
        voice.Dispose();        // microphone
        speech.Dispose();
        loop?.Dispose();        // simulator connection
        replay?.Dispose();
        mini?.Close();
        noticeWindow?.Close();
        DisposeExtensions(!silentClose);
        if (options.Screenshot is null) store.Save();
    }
}
