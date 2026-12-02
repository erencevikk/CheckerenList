using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Interop;
using CheckerenList.Core;
using NAudio.Wave;
using Vosk;

namespace CheckerenList.App;

/// <summary>
/// Offline speech recognition (Vosk) restricted to the words the current item can accept. The microphone is
/// only open in voice mode, and audio heard while the copilot talks is thrown away.
/// </summary>
public sealed class VoiceInput : IDisposable
{
    private readonly Func<AppSettings> settings;
    private readonly Func<bool> gateOpen;
    private readonly object sync = new();
    private WaveInEvent? microphone;
    private Model? model;
    private VoskRecognizer? recognizer;
    private string grammar = "", loadedModel = "", openDevice = "";
    private bool wasOpen;
    private long retryAfter;

    /// <summary>Text, and the context that was current when the phrase began.</summary>
    public event Action<string, string>? Heard;
    public volatile string Context = "";
    private string? phraseContext;
    public float Level { get; private set; }
    public bool Listening => microphone is not null;
    public bool Accepting { get; private set; }
    public string Error { get; private set; } = "";

    public VoiceInput(Func<AppSettings> settings, Func<bool> gateOpen)
    {
        this.settings = settings;
        this.gateOpen = gateOpen;
    }

    public string? ModelFolder()
    {
        if (settings().VoiceModelFolder is { Length: > 0 } custom && IsModel(custom)) return custom;
        foreach (var root in new[] { AppPaths.Models, AppPaths.Shared("models") })
            if (Directory.Exists(root) && Directory.GetDirectories(root).FirstOrDefault(IsModel) is { } found)
                return found;
        return null;
    }

    private static bool IsModel(string folder) =>
        Directory.Exists(Path.Combine(folder, "am")) && Directory.Exists(Path.Combine(folder, "conf"));

    public static List<(int Number, string Name)> Devices()
    {
        List<(int, string)> result = [];
        for (int i = 0; i < WaveInEvent.DeviceCount; i++) result.Add((i, WaveInEvent.GetCapabilities(i).ProductName));
        return result;
    }

    /// <summary>Loads the installed model once; returns its folder, or null when none is installed.</summary>
    public string? LoadModel()
    {
        string? folder = ModelFolder();
        lock (sync)
        {
            if (folder is not null && folder != loadedModel)
            {
                recognizer?.Dispose();
                recognizer = null;
                model?.Dispose();
                global::Vosk.Vosk.SetLogLevel(-1);
                model = new Model(folder);
                loadedModel = folder;
                grammar = "";
            }
        }
        return folder;
    }

    public void Start()
    {
        if (microphone is not null && openDevice == settings().InputDevice) return;
        if (Environment.TickCount64 < retryAfter) return;
        Stop();
        try
        {
            var devices = Devices();
            if (devices.Count == 0) { Error = "Mikrofon bulunamadı"; return; }
            int number = devices.Where(d => d.Name == settings().InputDevice).Select(d => d.Number).DefaultIfEmpty(0).First();
            openDevice = settings().InputDevice;
            string? folder = LoadModel();
            microphone = new WaveInEvent { DeviceNumber = number, WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 60 };
            microphone.DataAvailable += OnAudio;
            microphone.StartRecording();
            Error = folder is null ? "model" : "";
        }
        catch (Exception e)
        {
            Log.Write("microphone", e);
            Error = e.Message;
            retryAfter = Environment.TickCount64 + 5000;
            Stop();
        }
    }

    /// <summary>Limits recognition to the phrases that mean something right now.</summary>
    public void SetVocabulary(IEnumerable<string> phrases)
    {
        string next = JsonSerializer.Serialize(phrases.Append("[unk]"));
        lock (sync)
        {
            if (model is null || next == grammar) return;
            grammar = next;
            recognizer?.Dispose();
            try
            {
                recognizer = new VoskRecognizer(model, 16000f, grammar);
                recognizer.SetWords(true);
            }
            catch (Exception e) { Log.Write("grammar", e); recognizer = null; }
        }
    }

    private void OnAudio(object? sender, WaveInEventArgs e) => Feed(e.Buffer, e.BytesRecorded);

    /// <summary>16 kHz mono 16-bit audio: from the microphone, or from a file in the voice check tool.</summary>
    public void Feed(byte[] buffer, int count)
    {
        int peak = 0;
        for (int i = 0; i + 1 < count; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(buffer, i)));
        Level = peak / 32768f;
        bool open = gateOpen();
        Accepting = open;
        string? text = null;
        string spokenAbout = "";
        (string Text, double Confidence)? doubtful = null;
        lock (sync)
        {
            if (recognizer is null) return;
            rejected = null;
            if (open)
            {
                if (!wasOpen) phraseContext = Context;
                wasOpen = true;
                if (recognizer.AcceptWaveform(buffer, count))
                {
                    text = Text(recognizer.Result());
                    spokenAbout = phraseContext ?? Context;
                    phraseContext = null;
                }
                else phraseContext ??= Context;
            }
            else if (wasOpen)
            {
                // Releasing push-to-talk ends the phrase. If the copilot started talking, drop it instead.
                wasOpen = false;
                string final = Text(recognizer.FinalResult());
                recognizer.Reset();
                if (!SuppressedBySpeech) { text = final; spokenAbout = phraseContext ?? Context; }
                else rejected = null;   // the copilot's own voice is not something the pilot said
                phraseContext = null;
            }
        }
        if (!string.IsNullOrWhiteSpace(text) && !text.Contains("[unk]")) Heard?.Invoke(text, spokenAbout);
        else
        {
            // Nothing is accepted here; it is only told, so "it does not hear me" can be seen for what it is.
            doubtful = !string.IsNullOrWhiteSpace(text) ? (text, LastConfidence) : rejected;
            if (doubtful is { } heardBut) Unsure?.Invoke(heardBut.Text, heardBut.Confidence);
        }
    }

    private (string Text, double Confidence)? rejected;

    /// <summary>Something was said but not accepted: too uncertain, or not among the words asked for.</summary>
    public event Action<string, double>? Unsure;

    /// <summary>Set by the host while the copilot's own voice could reach the microphone.</summary>
    public volatile bool SuppressedBySpeech;

    /// <summary>Measured with synthetic voices: correct answers 0.77 and up, a mumble taken for "up" 0.44.</summary>
    private const double MinimumConfidence = 0.6;
    /// <summary>Opening a checklist by a flow sentence asks for more certainty than answering an item.</summary>
    public const double FlowConfidence = 0.8;
    /// <summary>Lowest word confidence of the last result.</summary>
    public double LastConfidence { get; private set; }

    private string Text(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("result", out var words) && words.GetArrayLength() > 0)
        {
            LastConfidence = words.EnumerateArray().Min(w => w.GetProperty("conf").GetDouble());
            if (LastConfidence < MinimumConfidence)
            {
                if (document.RootElement.TryGetProperty("text", out var weak) && weak.GetString() is { Length: > 0 } said)
                    rejected = (said, LastConfidence);
                return "";
            }
        }
        return document.RootElement.TryGetProperty("text", out var text) ? text.GetString() ?? "" : "";
    }

    public void Stop()
    {
        var current = microphone;
        microphone = null;
        Accepting = false;
        Level = 0;
        if (current is null) return;
        current.DataAvailable -= OnAudio;
        try { current.StopRecording(); } catch (Exception e) { Log.Write("microphone stop", e); }
        current.Dispose();
    }

    public void Dispose()
    {
        Stop();
        lock (sync)
        {
            recognizer?.Dispose();
            recognizer = null;
            model?.Dispose();
            model = null;
        }
    }
}

/// <summary>
/// Optional keyboard keys. They use RegisterHotKey; the push-to-talk key is only sampled while the
/// microphone is open. No keyboard or mouse hooks and no raw input, so nothing sits in the input path.
/// </summary>
public sealed class Bindings : IDisposable
{
    public static readonly string[] Actions = ["ptt", "confirm", "flow", "repeat", "skip", "undo", "hold", "restart", "goaround"];
    private const uint NoRepeat = 0x4000;
    private readonly HwndSource window;
    private readonly Dictionary<int, string> registered = [];
    private Dictionary<string, string> map = [];

    public event Action<string>? Pressed;
    public List<string> Failed { get; } = [];

    public Bindings(HwndSource window)
    {
        this.window = window;
        window.AddHook(Hook);
    }

    public void Apply(Dictionary<string, string> bindings)
    {
        Release();
        map = new(bindings);
        int id = 100;
        foreach (var (action, text) in map)
        {
            if (action == "ptt" || text.Length == 0) continue;
            if (TryParseKey(text, out uint modifiers, out uint key) && RegisterHotKey(window.Handle, ++id, modifiers | NoRepeat, key))
                registered[id] = action;
            else Failed.Add(action + " = " + text);
        }
    }

    private void Release()
    {
        foreach (int id in registered.Keys) UnregisterHotKey(window.Handle, id);
        registered.Clear();
        Failed.Clear();
    }

    private nint Hook(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == 0x0312 && registered.TryGetValue((int)wParam, out var action))
        {
            Pressed?.Invoke(action);
            handled = true;
        }
        return 0;
    }

    public static bool TryParseKey(string text, out uint modifiers, out uint key)
    {
        modifiers = 0;
        key = 0;
        foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) modifiers |= 2;
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) modifiers |= 1;
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) modifiers |= 4;
            else if (Enum.TryParse(part, true, out Key parsed)) key = (uint)KeyInterop.VirtualKeyFromKey(parsed);
            else return false;
        }
        return key != 0;
    }

    public bool PushToTalkDown()
    {
        if (!map.TryGetValue("ptt", out var text) || text.Length == 0) return false;
        if (!TryParseKey(text, out uint modifiers, out uint key)) return false;
        return Down((int)key) && ((modifiers & 2) == 0 || Down(0x11)) && ((modifiers & 1) == 0 || Down(0x12)) &&
               ((modifiers & 4) == 0 || Down(0x10));
    }

    private static bool Down(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    public void Dispose()
    {
        Release();
        window.RemoveHook(Hook);
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
}
