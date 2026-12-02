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
    private bool PushDown() => bindings?.PushToTalkDown() == true ||
        (CheckerenList.Core.JoystickButton.Parse(Settings.JoystickPtt) is { } button && joysticks.IsDown(button));
    private TrayIcon? tray;
    private SimLoop? loop;
    private ReplaySource? replay;
    private Snapshot latest = new();
    private MiniWindow? mini;
    private CreatorCard? card;
    private ReleaseCheck? release;
    private bool checkingRelease;
    private readonly CancellationTokenSource lifetime = new();
    private List<string> profileErrors = [];
    private string heard = "", autoAccepted = "";
    private DateTimeOffset lastRender;
    private bool rendering = true, closed, quitting;

    private AppSettings Settings => store.Current;
    private string L(string tr, string en) => Settings.Language == "tr" ? tr : en;

    public MainWindow(StartOptions options)
    {
        this.options = options;
        Theme.Apply(Settings.DayTheme);
        InitializeComponent();
        var logo = Theme.Logo();
        Logo.Source = logo;

        speech = new SpeechService(() => Settings) { Muted = options.Muted };
        voice = new VoiceInput(() => Settings, MicrophoneGate);
        voice.Heard += (text, about) => Dispatcher.BeginInvoke(() => OnHeard(text, about));
        voice.Unsure += (text, confidence) => Dispatcher.BeginInvoke(() => OnUnsure(text, confidence));
        session = new CopilotSession(speech, store, Settings.Choices);
        session.Engine.SetMode(Settings.Mode);
        session.Engine.KeyAnswer = Settings.KeyAnswer;
        session.Engine.Recorded += OnRecorded;
        session.Engine.Changed += () => rendering = true;
        session.ProfileChanged += OnProfileChanged;
        session.Trace += line => Log.Flight($"[{session.Profile?.Id} {session.Snapshot.Sim.Id()}{(session.Snapshot.Replay ? " replay" : "")}] {line}");
        Log.Flight("--- started " + typeof(MainWindow).Assembly.GetName().Version?.ToString(3));
        session.PhaseEventRaised += e => { if (e.Kind != PhaseEventKind.Changed) Log.Write($"phase event {e.Kind} {e.From}->{e.To}"); };
        LoadProfiles();
        session.Remember(FlightStore.Load(options.Replay is not null));

        WireControls();
        ApplyLanguage();

        SourceInitialized += (_, _) =>
        {
            bindings = new Bindings((HwndSource)PresentationSource.FromVisual(this)!);
            bindings.Pressed += action => OnAction(action);
            bindings.Apply(Settings.Bindings);
        };
        Loaded += (_, _) => OnReady();
        Closing += OnClosing;
    }

    private void LoadProfiles()
    {
        var load = ProfileLibrary.Load(AppPaths.Shared("profiles"), AppPaths.UserProfiles);
        session.Profiles = load.Profiles;
        profileErrors = load.Errors;
        foreach (var error in load.Errors) Log.Write("profile " + error);
    }

    private void OnReady()
    {
        Topmost = Settings.AlwaysOnTop;
        if (Settings.ShowMiniPanel) ToggleMini(true);
        if (options.Screenshot is null)
        {
            try
            {
                tray = new TrayIcon(ShowFromTray, () => ToggleMini(mini is null), Quit);
                tray.Language(Settings.Language == "tr");
            }
            // Without an icon the window must not be able to hide: the X then quits.
            catch (Exception e) { Log.Write("tray icon", e); tray = null; }
        }
        loop = new SimLoop(Settings, s => Dispatcher.BeginInvoke(() => { if (replay is null) latest = s; }));
        if (options.Replay is { } file) StartReplay(file);
        else loop.Start(session.Profile);
        timer.Tick += (_, _) => Tick();
        timer.Start();
        // A short press must not fall between two screen ticks.
        controllerButtons.Tick += (_, _) => PollControllerButtons();
        controllerButtons.Start();
        if (options.Card) ShowCard(options.FromMsfs);
        if (options.CheckUpdates && Settings.CheckUpdates) _ = CheckForUpdates();
        if (options.Tab is { } tab && int.TryParse(tab, out int index)) Tabs.SelectedIndex = index;
        if (options.CardPhrases) { cardPhrases = true; rendering = true; }
        if (options.Screenshot is { } shot)
        {
            var once = new DispatcherTimer { Interval = TimeSpan.FromSeconds(options.AfterSeconds) };
            once.Tick += (_, _) => { once.Stop(); Render(); UpdateLayout(); SaveScreenshot(shot); Close(); };
            once.Start();
        }
    }

    /// <summary>The creator's card, on every start. The compact form never takes focus from the simulator.</summary>
    private void ShowCard(bool compact)
    {
        card?.Close();
        var shown = new CreatorCard(compact, Settings.Language == "tr", LaunchControl.Version.ToString(3),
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
        ShowCardUpdate();
        BuildSettings();
        rendering = true;
    }

    private string UpdateText() => release?.State switch
    {
        ReleaseCheckState.Current => L($"Güncel sürümü kullanıyorsun (v{LaunchControl.Version.ToString(3)}).", "You have the latest version."),
        ReleaseCheckState.NewRelease => L($"Yeni sürüm var: v{release.Version}", $"New version available: v{release.Version}"),
        ReleaseCheckState.NothingPublished => L("Güncelleme denetlendi: henüz yayımlanmış sürüm yok.", "Checked: no release has been published yet."),
        ReleaseCheckState.Unavailable => L("Güncelleme denetlenemedi (internet veya GitHub).", "Could not check for updates."),
        _ => checkingRelease ? L("Güncelleme denetleniyor…", "Checking for updates…")
            : L($"Sürüm v{LaunchControl.Version.ToString(3)}", $"Version {LaunchControl.Version.ToString(3)}")
    };

    private void ShowCardUpdate() => card?.ShowUpdate(UpdateText(), release?.State == ReleaseCheckState.NewRelease ? release.Page : null);

    private void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        if (replay is not null)
        {
            // Example data runs on the same one-second cadence as SimConnect.
            if (now - latest.Time >= TimeSpan.FromSeconds(0.5) || !latest.Replay) latest = replay.PollAsync(default).Result;
        }
        session.Tick(latest, now);
        if (session.Capture() is { } flight) flightStore.Save(flight);
        if (options.AutoAccept && session.Offer is { } offer && !session.Engine.Active && autoAccepted != offer.Id)
        {
            autoAccepted = offer.Id;
            session.AcceptOffer();
        }
        voice.Context = VoiceContext();
        UpdateMicrophone();
        MicLevel.Value = voice.Level;
        if (rendering || now - lastRender > TimeSpan.FromMilliseconds(500)) Render();
    }

    // ---------------- microphone and commands ----------------

    private bool MicrophoneGate()
    {
        // The copilot must never hear itself: nothing is accepted while it talks and shortly after.
        bool pushed = Settings.PushToTalk && PushDown();
        // With the key held the copilot has been told to be quiet, so a short pause for the echo is enough.
        // An open microphone waits longer, which includes the output device latency.
        bool talking = speech.SilentFor < (pushed ? 350 : 900);
        voice.SuppressedBySpeech = talking;
        return !talking && (!Settings.PushToTalk || pushed);
    }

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
        foreach (var (action, value) in new[] { ("confirm", Settings.JoystickConfirm), ("hold", Settings.JoystickHold) })
        {
            if (CheckerenList.Core.JoystickButton.Parse(value) is not { } button) continue;
            bool down = joysticks.IsDown(button);
            // The first look only notes the position: a switch that is already on is not a press.
            if (controllerHeld.TryGetValue(value, out bool was) && down && !was) OnAction(action);
            controllerHeld[value] = down;
        }
    }

    private bool PushToTalkAssigned => Settings.Bindings.ContainsKey("ptt") ||
        CheckerenList.Core.JoystickButton.Parse(Settings.JoystickPtt) is not null;

    /// <summary>With push-to-talk the pilot can speak at any moment and in any mode; an open microphone is
    /// only used in voice mode while there is something to answer.</summary>
    private bool MicrophoneWanted => latest.Connected && (Settings.PushToTalk
        ? PushToTalkAssigned
        : Settings.Mode == CopilotMode.Voice && (session.Engine.Active || session.Offer is not null));

    private void UpdateMicrophone()
    {
        if (!MicrophoneWanted)
        {
            if (voice.Listening) voice.Stop();
            pushWasDown = false;
            return;
        }
        voice.Start();
        bool pushed = Settings.PushToTalk && PushDown();
        // Pressing the key interrupts the copilot, so the pilot never has to wait to be heard.
        if (pushed && !pushWasDown && speech.Busy) speech.Stop();
        pushWasDown = pushed;
        // The word list is not swapped in the middle of a phrase.
        // Flow sentences are only listened for with push-to-talk: an open microphone must not open checklists.
        if (!pushed) voice.SetVocabulary(VoiceCommands.Vocabulary(session.Engine.Current?.Item, session.Profile,
            Settings.PushToTalk ? session.FlowsNow : null));
    }

    private string MicrophoneState()
    {
        if (!Settings.PushToTalk && Settings.Mode != CopilotMode.Voice) return L("Mikrofon kapalı", "Microphone off");
        if (Settings.PushToTalk && !PushToTalkAssigned) return L("Bas-konuş tuşu atanmadı", "Assign push-to-talk");
        if (voice.ModelFolder() is null) return L("Ses tanıma modeli kurulu değil", "No speech model installed");
        if (!voice.Listening) return L("Mikrofon beklemede", "Microphone idle");
        if (voice.Error.Length > 0 && voice.Error != "model") return "Mic: " + voice.Error;
        if (speech.Busy) return L("Yardımcı pilot konuşuyor", "Copilot speaking");
        return voice.Accepting ? L("● Dinliyor", "● Listening") : L("Bas-konuş bekliyor", "Hold push-to-talk");
    }

    /// <summary>For a few seconds the mini panel shows this instead of the cockpit reading.</summary>
    private DateTimeOffset unsureUntil;

    private void OnUnsure(string text, double confidence)
    {
        if (closed || (!Settings.PushToTalk && Settings.Mode != CopilotMode.Voice)) return;
        bool unknown = text.Contains("[unk]");
        // An open microphone hears the whole room: there, only a doubtful match is worth telling.
        if (unknown && !Settings.PushToTalk) return;
        string words = text.Replace("[unk]", "").Trim();
        heard = unknown && words.Length == 0
            ? L("Emin olamadım: söylediğin, beklenen sözlerden hiçbirine benzemedi. Tekrar söyle ya da Onayla tuşuna bas.",
                "Not sure: that matched none of the expected words. Say it again or press Confirm.")
            : L($"Emin olamadım: “{words}” gibi duydum (%{confidence * 100:0}){(unknown ? ", yanında tanımadığım söz var" : "")} — kabul edilmedi. Tekrar söyle ya da Onayla tuşuna bas.",
                $"Not sure: it sounded like “{words}” ({confidence * 100:0}%) — not accepted. Say it again or press Confirm.");
        unsureUntil = DateTimeOffset.UtcNow.AddSeconds(8);
        Log.Flight(FormattableString.Invariant($"voice not accepted: '{text}' {confidence:0.00} while asking {VoiceContext()}"));
        rendering = true;
    }

    private string VoiceContext() =>
        session.Engine.Current is { } run ? session.Engine.Checklist!.Id + "/" + run.Item.Id : "";

    private void OnHeard(string text, string about)
    {
        if (closed || (!Settings.PushToTalk && Settings.Mode != CopilotMode.Voice)) return;
        unsureUntil = default;
        if (session.StartByName(text))
        {
            heard = $"{L("Duyulan", "Heard")}: “{text}”";
            rendering = true;
            return;
        }
        if (VoiceCommands.ParseFlow(text, session.Profile).Any())
        {
            string result = !Settings.PushToTalk ? L("akış cümlesi için bas-konuş gerekir", "flow sentences need push-to-talk")
                : voice.LastConfidence < VoiceInput.FlowConfidence ? L("emin olamadım, tekrar söyle", "not sure, say it again")
                : session.FlowByVoice(text) switch
                {
                    FlowResult.Started => L("checklist açıldı", "checklist opened"),
                    FlowResult.Queued => L("sıradaki checklist bu", "queued next"),
                    _ => L("şu an geçerli değil", "not valid now")
                };
            heard = $"{L("Duyulan", "Heard")}: “{text}” — {result}";
            rendering = true;
            return;
        }
        var command = VoiceCommands.Parse(text, session.Engine.Current?.Item);
        heard = $"{L("Duyulan", "Heard")}: “{text}”" + (command == VoiceCommandKind.None ? " — " + L("komut değil", "not a command") : "");
        // Starting over loses the progress, so it asks for the same certainty as opening a checklist.
        if (command == VoiceCommandKind.Restart && voice.LastConfidence < VoiceInput.FlowConfidence)
        {
            heard += " — " + L("emin olamadım, tekrar söyle", "not sure, say it again");
            rendering = true;
            return;
        }
        // An answer that started while another item was open is dropped.
        if (command != VoiceCommandKind.Confirm || about == VoiceContext()) session.Command(command, true, DateTimeOffset.UtcNow, text);
        rendering = true;
    }

    private void OnAction(string action)
    {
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
            replay = new ReplaySource(script);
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
            mini = new MiniWindow(Settings, OnAction);
            mini.Closed += (_, _) => { mini = null; if (!closed) Settings.ShowMiniPanel = false; };
            mini.Show();
        }
        else if (!show) mini?.Close();
        rendering = true;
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
        tray?.ExplainOnce(Settings.Language == "tr");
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
        if (options.Screenshot is null) store.Save();
    }
}
