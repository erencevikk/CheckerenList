using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Interop;
using CheckerenList.Core;
using NAudio.Wave;
using Vosk;

namespace CheckerenList.App;

public sealed record RecognizedSpeech(string Text, string Context, double Confidence)
{
    /// <summary>Relaxed mode with push-to-talk: less certainty is enough.</summary>
    public bool Relaxed { get; init; }
    /// <summary>How long the recognised sounds lasted, unknown ones included.</summary>
    public double Seconds { get; init; }
    internal double Minimum => Relaxed ? VoiceInput.RelaxedMinimumConfidence : VoiceInput.MinimumConfidence;
    public bool ClearForFlow => Confidence >= (Relaxed ? VoiceInput.RelaxedFlowConfidence : VoiceInput.FlowConfidence);
    internal bool IsClear => Confidence >= Minimum && !Text.Contains("[unk]") && !string.IsNullOrWhiteSpace(Text);

    internal string? CorrectedChecklistAnswer(ChecklistItem? item)
    {
        if (Text.Contains("[unk]")) return null;
        var corrected = VoiceCommands.CorrectedAnswer(Text, item);
        // The shipped NAV clip repeatedly returns "now" at 0.53–0.57.
        double minimum = corrected == "nav" && VoiceCommands.Normalize(Text) == "now" ? Math.Min(0.50, Minimum) : Minimum;
        return Confidence >= minimum ? corrected : null;
    }
}

/// <summary>
/// Offline speech recognition (Vosk) restricted to the words the current item can accept. The microphone is
/// only open in voice mode, and audio heard while the copilot talks is thrown away.
/// </summary>
public sealed class VoiceInput : IDisposable
{
    private readonly Func<AppSettings> settings;
    private readonly Func<bool> gateOpen;
    private readonly Func<IWaveIn> createCapture;
    private readonly Func<long> clock;
    private readonly object sync = new();
    private volatile IWaveIn? microphone;
    private Model? model;
    private readonly Dictionary<string, bool> knownWords = new(StringComparer.Ordinal);
    private VoskRecognizer? recognizer;
    private VoskRecognizer? variantRecognizer;
    private ChecklistItem? variantItem;
    private string variantGrammar = "";
    private readonly MemoryStream phraseAudio = new();
    private bool phraseTooLong;
    private int tail;
    private const int MaxPhraseBytes = 16_000 * 2 * 15;
    /// <summary>0.3 s of audio kept after push-to-talk is released.</summary>
    internal const int TailBytes = 16_000 * 2 * 3 / 10;
    private string grammar = "", loadedModel = "", openDevice = "";
    private bool wasOpen;
    private long retryAfter;
    private long grammarRetryAfter;

    public event Action<RecognizedSpeech>? Heard;
    public volatile string Context = "";
    private string? phraseContext;
    public float Level { get; private set; }
    public bool Listening => microphone is not null;
    public bool Accepting { get; private set; }
    private volatile string captureError = "", grammarError = "";
    public string Error => captureError.Length > 0 ? captureError : grammarError;
    internal string LoadedModel => loadedModel;

    // The recording matrix showed a gain only with the small model. Keep the full decoy set for other models.
    internal bool UsesContextualDecoys => Path.GetFileName(Path.TrimEndingDirectorySeparator(loadedModel))
        .Equals("vosk-model-small-en-us-0.15", StringComparison.OrdinalIgnoreCase);

    public VoiceInput(Func<AppSettings> settings, Func<bool> gateOpen)
        : this(settings, gateOpen, null, () => Environment.TickCount64) { }

    internal VoiceInput(Func<AppSettings> settings, Func<bool> gateOpen, Func<IWaveIn>? createCapture, Func<long> clock)
    {
        this.settings = settings;
        this.gateOpen = gateOpen;
        this.createCapture = createCapture ?? CreateCapture;
        this.clock = clock;
    }

    private IWaveIn CreateCapture()
    {
        int number = CaptureDevice(Devices(), settings().InputDevice, settings().Language);
        return new WaveInEvent { DeviceNumber = number, WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 60 };
    }

    internal static int CaptureDevice(IReadOnlyList<(int Number, string Name)> devices, string selected, bool turkish) =>
        CaptureDevice(devices, selected, turkish ? "tr" : "en");

    internal static int CaptureDevice(IReadOnlyList<(int Number, string Name)> devices, string selected, string? language)
    {
        if (devices.Count == 0)
            throw new InvalidOperationException(I18n.T(language, "Mikrofon bulunamadı.", "No microphone found."));
        if (selected.Length == 0) return -1; // Windows default input device
        foreach (var (number, name) in devices)
            if (name == selected) return number;
        throw new InvalidOperationException(I18n.F(language,
            "Seçili mikrofon bağlı değil: {0}. Ayarlar'dan bir mikrofon seç.",
            "The selected microphone is disconnected: {0}. Select a microphone in Settings.",
            selected));
    }

    public string? ModelFolder() =>
        ChooseModelFolder(settings().VoiceModelFolder, [AppPaths.Models, AppPaths.Shared("models")]);

    internal static string? ChooseModelFolder(string custom, IEnumerable<string> roots)
    {
        if (custom is { Length: > 0 } && IsModel(custom)) return custom;
        var candidates = roots
            .Where(Directory.Exists)
            .SelectMany(root => Directory.GetDirectories(root).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            .Where(IsModel)
            .ToList();
        return candidates.FirstOrDefault(f => !Path.GetFileName(f).Contains("small", StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault();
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
            if (folder != loadedModel && (folder is not null || model is not null))
            {
                recognizer?.Dispose();
                recognizer = null;
                variantRecognizer?.Dispose();
                variantRecognizer = null;
                variantGrammar = "";
                ClearPhraseAudio();
                model?.Dispose();
                model = null;
                loadedModel = "";
                knownWords.Clear();
                grammar = "";
                grammarRetryAfter = 0;
                grammarError = "";
                if (folder is not null)
                {
                    global::Vosk.Vosk.SetLogLevel(-1);
                    model = new Model(folder);
                    loadedModel = folder;
                }
            }
        }
        return folder;
    }

    public void Start()
    {
        if (microphone is not null && openDevice == settings().InputDevice) return;
        if (clock() < Interlocked.Read(ref retryAfter)) return;
        Stop();
        try
        {
            openDevice = settings().InputDevice;
            string? folder = LoadModel();
            var capture = createCapture();
            capture.DataAvailable += OnAudio;
            capture.RecordingStopped += OnRecordingStopped;
            captureError = folder is null ? "model" : "";
            microphone = capture;
            capture.StartRecording();
        }
        catch (Exception e)
        {
            Log.Write("microphone", e);
            captureError = e.Message;
            Interlocked.Exchange(ref retryAfter, clock() + 5000);
            Stop();
        }
    }

    private bool KnowsWord(string word)
    {
        if (!knownWords.TryGetValue(word, out bool known))
            knownWords[word] = known = model!.FindWord(word) >= 0;
        return known;
    }

    internal static string[] MissingWords(string phrase, Func<string, bool> knowsWord) =>
        VoiceCommands.Normalize(phrase).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => !knowsWord(word)).Distinct().ToArray();

    internal IReadOnlyList<string>? MissingWords(string phrase)
    {
        lock (sync) return model is null ? null : MissingWords(phrase, KnowsWord);
    }

    internal static IEnumerable<string> SayablePhrases(IEnumerable<string> phrases, Func<string, bool> knowsWord) =>
        phrases.Select(VoiceCommands.Normalize).Where(phrase => phrase.Length > 0 && MissingWords(phrase, knowsWord).Length == 0).Distinct();

    internal string[] SayablePhrases(IEnumerable<string> phrases)
    {
        lock (sync) return model is null ? [] : SayablePhrases(phrases, KnowsWord).ToArray();
    }

    internal static string VariantGrammar(ChecklistItem? item, string[] primary, Func<string, bool> knowsWord)
    {
        string[] extra = item is null ? [] : SayablePhrases(VoiceCommands.SpeechVariantVocabulary(item), knowsWord)
            .Except(primary).ToArray();
        return extra.Length == 0 ? "" : JsonSerializer.Serialize(primary.Concat(extra));
    }

    /// <summary>Limits recognition to complete phrases the installed model can recognize.</summary>
    public void SetVocabulary(IEnumerable<string> phrases, ChecklistItem? item = null)
    {
        lock (sync)
        {
            if (model is null || clock() < grammarRetryAfter) return;
            // A phrase still being heard keeps its recogniser.
            if (wasOpen && settings().PushToTalk) return;
            // Vosk silently drops unknown tokens from a grammar. Filter entire phrases before that can happen.
            var primary = SayablePhrases(phrases, KnowsWord).Append("[unk]").ToArray();
            string next = JsonSerializer.Serialize(primary);
            string nextVariant = VariantGrammar(item, primary, KnowsWord);
            if (variantGrammar != nextVariant || !ReferenceEquals(item, variantItem))
            {
                variantRecognizer?.Dispose();
                variantRecognizer = null;
                variantGrammar = nextVariant;
                variantItem = item;
                ClearPhraseAudio();
            }
            if (recognizer is not null && next == grammar) return;
            recognizer?.Dispose();
            recognizer = null;
            ClearPhraseAudio();
            try
            {
                recognizer = new VoskRecognizer(model, 16000f, next);
                recognizer.SetWords(true);
                grammar = next;
                grammarError = "";
            }
            catch (Exception e)
            {
                recognizer?.Dispose();
                recognizer = null;
                grammarRetryAfter = clock() + 5000;
                grammarError = e.Message;
                Log.Write("grammar", e);
            }
        }
    }

    private void OnAudio(object? sender, WaveInEventArgs e) => Feed(e.Buffer, e.BytesRecorded, sender as IWaveIn);

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (sender is not IWaveIn capture) return;
        lock (sync)
        {
            if (!ReferenceEquals(capture, microphone)) return;
            captureError = e.Exception?.Message ?? "Mikrofon kaydı kesildi";
            Interlocked.Exchange(ref retryAfter, clock() + 5000);
            microphone = null;
            ResetPhrase();
        }
        Log.Write("microphone stopped unexpectedly", e.Exception);
        ReleaseCapture(capture, stop: false);
    }

    /// <summary>16 kHz mono 16-bit audio: from the microphone, or from a file in the voice check tool.</summary>
    public void Feed(byte[] buffer, int count) => Feed(buffer, count, null);

    private void Feed(byte[] buffer, int count, IWaveIn? capture)
    {
        int peak = 0;
        for (int i = 0; i + 1 < count; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(buffer, i)));
        bool open = gateOpen();
        RecognizedSpeech? result = null;
        lock (sync)
        {
            if (capture is not null && !ReferenceEquals(capture, microphone)) return;
            Level = peak / 32768f;
            Accepting = open;
            if (recognizer is null) return;
            if (open)
            {
                if (!wasOpen) phraseContext = Context;
                wasOpen = true;
                tail = 0;
                bool ptt = settings().PushToTalk;
                if ((ptt || variantGrammar.Length > 0) && !phraseTooLong)
                {
                    if (phraseAudio.Length + count <= MaxPhraseBytes) phraseAudio.Write(buffer, 0, count);
                    else phraseTooLong = true;
                }
                if (ptt)
                {
                    phraseContext ??= Context;
                }
                else if (recognizer.AcceptWaveform(buffer, count))
                {
                    result = FinishPhrase(recognizer.Result());
                    phraseContext = null;
                }
                else phraseContext ??= Context;
            }
            else if (wasOpen && !HoldForTail(buffer, count))
            {
                // Releasing push-to-talk ends the phrase. If the copilot started talking, drop it instead.
                wasOpen = false;
                if (settings().PushToTalk)
                {
                    // Speech that starts after the release does not spoil what was already heard.
                    if ((!SuppressedBySpeech || tail > 0) && phraseAudio.Length > 0)
                    {
                        var primary = DecodeWhole(recognizer, phraseAudio.GetBuffer(), checked((int)phraseAudio.Length), phraseContext ?? Context);
                        result = FinishPhraseFromPrimary(primary);
                    }
                    else
                    {
                        recognizer.Reset();
                        ClearPhraseAudio();
                    }
                }
                else
                {
                    string final = recognizer.FinalResult();
                    recognizer.Reset();
                    if (!SuppressedBySpeech) result = FinishPhrase(final);
                    else ClearPhraseAudio();
                }
                phraseContext = null;
                tail = 0;
            }
        }
        if (result is null || string.IsNullOrWhiteSpace(result.Text)) return;
        result = result with
        {
            Relaxed = settings() is { PushToTalk: true, VoiceStrictness: VoiceStrictness.Relaxed }
        };
        if (result.IsClear) Heard?.Invoke(result);
        else Unsure?.Invoke(result);
    }

    /// <summary>The last word is usually still on its way when the key comes up, so keep listening a little.</summary>
    private bool HoldForTail(byte[] buffer, int count)
    {
        if (!settings().PushToTalk || SuppressedBySpeech || phraseTooLong || tail >= TailBytes ||
            phraseAudio.Length == 0 || phraseAudio.Length + count > MaxPhraseBytes) return false;
        phraseAudio.Write(buffer, 0, count);
        tail += count;
        return true;
    }

    internal static RecognizedSpeech PreferVariant(RecognizedSpeech primary, ChecklistItem? item, Func<RecognizedSpeech> secondPass)
    {
        if (item is null || primary.IsClear || primary.CorrectedChecklistAnswer(item) is not null) return primary;
        var alternate = secondPass();
        return alternate.CorrectedChecklistAnswer(item) is not null ? alternate : primary;
    }

    private RecognizedSpeech FinishPhrase(string json) =>
        FinishPhraseFromPrimary(Decode(json, phraseContext ?? Context));

    private RecognizedSpeech FinishPhraseFromPrimary(RecognizedSpeech primary)
    {
        try
        {
            if (phraseTooLong || phraseAudio.Length == 0 || variantGrammar.Length == 0 || model is null) return primary;
            return PreferVariant(primary, variantItem, () =>
            {
                if (variantRecognizer is null)
                {
                    variantRecognizer = new VoskRecognizer(model, 16000f, variantGrammar);
                    variantRecognizer.SetWords(true);
                }
                return DecodeWhole(variantRecognizer, phraseAudio.GetBuffer(), checked((int)phraseAudio.Length), primary.Context);
            });
        }
        catch (Exception e)
        {
            Log.Write("voice variant recognition", e);
            return primary;
        }
        finally
        {
            ClearPhraseAudio();
        }
    }

    private static RecognizedSpeech DecodeWhole(VoskRecognizer rec, byte[] buffer, int length, string context)
    {
        rec.Reset();
        bool ended = rec.AcceptWaveform(buffer, length);
        var first = Decode(ended ? rec.Result() : rec.FinalResult(), context);
        if (!ended) return first;
        var rest = Decode(rec.FinalResult(), context);
        if (string.IsNullOrWhiteSpace(rest.Text)) return first;
        if (string.IsNullOrWhiteSpace(first.Text)) return rest;
        return new RecognizedSpeech(first.Text + " " + rest.Text, context, (first.Confidence + rest.Confidence) / 2.0)
        { Seconds = first.Seconds + rest.Seconds };
    }

    private void ClearPhraseAudio()
    {
        phraseAudio.SetLength(0);
        phraseTooLong = false;
    }

    /// <summary>Something was said but not accepted: too uncertain, or not among the words asked for.</summary>
    public event Action<RecognizedSpeech>? Unsure;

    /// <summary>Set by the host while the copilot's own voice could reach the microphone.</summary>
    public volatile bool SuppressedBySpeech;

    /// <summary>Measured with synthetic voices: correct answers 0.77 and up, a mumble taken for "up" 0.44.</summary>
    internal const double MinimumConfidence = 0.6;
    internal const double RelaxedMinimumConfidence = 0.4, RelaxedFlowConfidence = 0.6;
    /// <summary>Opening a checklist by a flow sentence asks for more certainty than answering an item.</summary>
    public const double FlowConfidence = 0.8;
    internal static RecognizedSpeech Decode(string json, string context)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        double confidence = 0, seconds = 0;
        if (root.TryGetProperty("result", out var words) && words.GetArrayLength() > 0)
        {
            seconds = words.EnumerateArray().Sum(w => w.TryGetProperty("start", out var start) &&
                w.TryGetProperty("end", out var end) ? end.GetDouble() - start.GetDouble() : 0);
            int wordCount = words.GetArrayLength();
            confidence = wordCount >= 3
                ? words.EnumerateArray().Average(w => w.GetProperty("conf").GetDouble())
                : words.EnumerateArray().Min(w => w.GetProperty("conf").GetDouble());
        }
        return new(root.TryGetProperty("text", out var text) ? text.GetString() ?? "" : "", context, confidence)
        { Seconds = seconds };
    }

    public void Stop()
    {
        IWaveIn? current;
        lock (sync)
        {
            current = microphone;
            microphone = null;
            ResetPhrase();
        }
        if (current is not null) ReleaseCapture(current, stop: true);
    }

    private void ResetPhrase()
    {
        Accepting = false;
        Level = 0;
        wasOpen = false;
        phraseContext = null;
        tail = 0;
        ClearPhraseAudio();
        recognizer?.Reset();
    }

    private void ReleaseCapture(IWaveIn current, bool stop)
    {
        current.DataAvailable -= OnAudio;
        current.RecordingStopped -= OnRecordingStopped;
        try { if (stop) current.StopRecording(); } catch (Exception e) { Log.Write("microphone stop", e); }
        try { current.Dispose(); } catch (Exception e) { Log.Write("microphone dispose", e); }
    }

    public void Dispose()
    {
        Stop();
        lock (sync)
        {
            recognizer?.Dispose();
            recognizer = null;
            variantRecognizer?.Dispose();
            variantRecognizer = null;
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
    public const string RadioPtt = "radio-ptt";
    public static readonly string[] Actions = ["ptt", RadioPtt, "confirm", "flow", "repeat", "skip", "undo", "hold", "restart", "goaround", "turnaround"];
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
        TryParseKey(map.GetValueOrDefault(RadioPtt, ""), out _, out uint radioKey);
        foreach (var (action, text) in map)
        {
            if (action is "ptt" or RadioPtt || text.Length == 0) continue;
            if (TryParseKey(text, out uint modifiers, out uint key) && key != radioKey && RegisterHotKey(window.Handle, ++id, modifiers | NoRepeat, key))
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

    public bool PushToTalkDown() => PassiveDown("ptt");

    public bool RadioPttDown() => PassiveDown(RadioPtt);

    private bool PassiveDown(string action)
    {
        if (!map.TryGetValue(action, out var text) || text.Length == 0) return false;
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
