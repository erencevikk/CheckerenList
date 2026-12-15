using System.IO;
using System.Security.Cryptography;
using System.Speech.Synthesis;
using System.Text;
using CheckerenList.Core;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace CheckerenList.App;

/// <summary>
/// Speaks queued lines. The pilot's own recording (recordings/&lt;id&gt;.wav) wins; otherwise a local Windows
/// voice creates the line once and keeps it in a cache. Nothing here needs the internet.
/// </summary>
public sealed class SpeechService : ISpeaker, IDisposable
{
    private readonly Func<AppSettings> settings;
    private sealed record QueuedLine(SpeechLine Line, TaskCompletionSource<SpeechPlayback>? Completion);
    private readonly Queue<QueuedLine> queue = new();
    private readonly object gate = new();
    private readonly AutoResetEvent wake = new(false);
    private readonly ManualResetEventSlim interrupt = new(false);
    private readonly Thread worker;
    private volatile bool speaking, disposed;
    private long silentSince = Environment.TickCount64 - 10_000;
    private int epoch;

    public event Action<SpeechLine, bool>? Speaking;
    public string LastError { get; private set; } = "";
    public bool Muted { get; set; }

    public SpeechService(Func<AppSettings> settings)
    {
        this.settings = settings;
        worker = new Thread(Run) { IsBackground = true, Name = "CheckerenList speech" };
        worker.Start();
    }

    public bool Busy { get { lock (gate) return speaking || queue.Count > 0; } }
    /// <summary>Milliseconds since the copilot stopped talking; 0 while it talks.</summary>
    public long SilentFor => Busy ? 0 : Environment.TickCount64 - Interlocked.Read(ref silentSince);

    public void Say(SpeechLine line)
    {
        lock (gate) queue.Enqueue(new(line, null));
        wake.Set();
    }

    public Task<SpeechPlayback> SayTracked(SpeechLine line)
    {
        var completion = new TaskCompletionSource<SpeechPlayback>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate) queue.Enqueue(new(line, completion));
        wake.Set();
        return completion.Task;
    }

    public void Stop()
    {
        lock (gate)
        {
            while (queue.TryDequeue(out var line)) line.Completion?.TrySetResult(SpeechPlayback.Interrupted);
            epoch++;
            interrupt.Set();
        }
    }

    public static string[] Voices()
    {
        using var synth = new SpeechSynthesizer();
        return synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name).ToArray();
    }

    public string RecordingsFolder
    {
        get
        {
            var s = settings();
            if (s.RecordingsFolder is { Length: > 0 } custom) return custom;
            if (VoiceProfileManager.TryGetCustomFolder(s.VoiceProfile) is { } profileFolder) return profileFolder;
            return AppPaths.DefaultRecordings();
        }
    }

    public bool IsCustomVoiceProfile =>
        settings().RecordingsFolder.Length == 0 && VoiceProfileManager.TryGetCustomFolder(settings().VoiceProfile) is not null;

    /// <summary>Recording present directly inside the active voice profile folder (without fallback).</summary>
    public string? OwnRecording(string audioId)
    {
        if (audioId.Length == 0 || audioId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        string file = Path.Combine(RecordingsFolder, audioId + ".wav");
        return File.Exists(file) && new FileInfo(file).Length > 1000 ? file : null;
    }

    /// <summary>The active profile's recording for a line, or built-in Eren fallback when enabled.</summary>
    public string? Recording(string audioId)
    {
        if (OwnRecording(audioId) is { } own) return own;
        var s = settings();
        return IsCustomVoiceProfile && s.CustomProfileFallbackToDefault ? BuiltInRecording(audioId) : null;
    }

    private static string? BuiltInRecording(string audioId)
    {
        if (audioId.Length == 0 || audioId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        string path = Path.Combine(AppPaths.DefaultRecordings(), audioId + ".wav");
        return File.Exists(path) && new FileInfo(path).Length > 1000 ? path : null;
    }

    internal string? ResolveRecording(SpeechLine line) => line.BuiltInRecordingOnly
        ? BuiltInRecording(line.AudioId)
        : line.SystemVoice ? null : Recording(line.AudioId);

    private void Run()
    {
        while (!disposed)
        {
            QueuedLine? request = null;
            int mine = 0;
            lock (gate)
            {
                if (queue.Count > 0)
                {
                    request = queue.Dequeue();
                    speaking = true;
                    mine = epoch;
                    interrupt.Reset();
                }
            }
            if (request is null) { wake.WaitOne(500); continue; }
            SpeechLine line = request.Line;
            SpeechPlayback result = Muted ? SpeechPlayback.Simulated : SpeechPlayback.Played;
            try
            {
                string? recording = ResolveRecording(line);
                if (line.BuiltInRecordingOnly && recording is null)
                    throw new FileNotFoundException($"Bundled recording missing: {line.AudioId}.wav");
                Speaking?.Invoke(line, recording is not null);
                if (!Muted)
                {
                    try { Play(recording ?? Synthesize(line), mine); }
                    catch (Exception e) when (recording is not null && !line.BuiltInRecordingOnly)
                    {
                        // A damaged recording must not silence the item.
                        Log.Write("recording " + line.AudioId, e);
                        Play(Synthesize(line), mine);
                    }
                }
                LastError = "";
            }
            catch (Exception e)
            {
                result = SpeechPlayback.Failed;
                LastError = e.Message;
                Log.Write("speech", e);
            }
            finally
            {
                // The silence clock starts before anyone can see that speaking has ended.
                lock (gate)
                {
                    if (mine != epoch) result = SpeechPlayback.Interrupted;
                    request.Completion?.TrySetResult(result);
                    Interlocked.Exchange(ref silentSince, Environment.TickCount64);
                    speaking = false;
                }
            }
        }
    }

    public string Synthesize(SpeechLine line)
    {
        var s = settings();
        using var synth = new SpeechSynthesizer();
        var voices = synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo).ToList();
        // Checklist wording is English: prefer an English voice unless the user picked another.
        var voice = voices.FirstOrDefault(v => v.Name == s.VoiceName) ??
                    voices.FirstOrDefault(v => v.Culture.Name.StartsWith("en")) ?? voices.FirstOrDefault() ??
                    throw new InvalidOperationException("No Windows voice installed");
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{voice.Name}|{s.SpeechRate}|{line.Text}")))[..20];
        Directory.CreateDirectory(AppPaths.TtsCache);
        string file = Path.Combine(AppPaths.TtsCache, hash + ".wav");
        if (File.Exists(file) && new FileInfo(file).Length > 100) return file;
        synth.SelectVoice(voice.Name);
        synth.Rate = Math.Clamp(s.SpeechRate, -5, 5);
        string temp = file + ".tmp";
        synth.SetOutputToWaveFile(temp);
        synth.Speak(line.Text);
        synth.SetOutputToNull();
        File.Move(temp, file, true);
        return file;
    }

    public static List<(int Number, string Name)> OutputDevices()
    {
        List<(int, string)> result = [];
        for (int i = 0; i < WaveOut.DeviceCount; i++) result.Add((i, WaveOut.GetCapabilities(i).ProductName));
        return result;
    }

    private void Play(string file, int mine)
    {
        using var reader = new AudioFileReader(file);
        int device = -1; // Windows default
        foreach (var (number, name) in OutputDevices())
            if (name == settings().OutputDevice) device = number;
        using var output = new WaveOutEvent { DeviceNumber = device, DesiredLatency = 150 };
        ISampleProvider chain = settings().Intercom is var intercom && intercom != IntercomEffect.Off
            ? new IntercomSampleProvider(reader, intercom)
            : reader;
        var volume = new BoostSampleProvider(chain, settings().Volume);
        var ended = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        output.PlaybackStopped += (_, e) => ended.TrySetResult(e.Exception);
        output.Init(volume);
        lock (gate) if (mine != epoch) return;
        output.Play();
        int outcome = WaitHandle.WaitAny([((IAsyncResult)ended.Task).AsyncWaitHandle, interrupt.WaitHandle],
            reader.TotalTime + TimeSpan.FromSeconds(3));
        if (outcome != 0) output.Stop();
        if (outcome == WaitHandle.WaitTimeout) throw new TimeoutException("Audio playback timed out");
        if (outcome == 0 && ended.Task.Result is { } error) throw new IOException("Audio playback failed", error);
    }

    private sealed class BoostSampleProvider(ISampleProvider source, double volume) : ISampleProvider
    {
        private readonly VolumeBoost boost = new(volume, source.WaveFormat.SampleRate, source.WaveFormat.Channels);
        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            int got = source.Read(buffer, offset, count);
            boost.ProcessInPlace(buffer.AsSpan(offset, got));
            return got;
        }
    }

    private sealed class IntercomSampleProvider(ISampleProvider source, IntercomEffect effect) : ISampleProvider
    {
        private readonly IntercomProcessor dsp = new(effect, source.WaveFormat.SampleRate, source.WaveFormat.Channels);
        private bool sourceDone;
        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            if (count <= 0) return 0;
            if (!sourceDone)
            {
                int got = source.Read(buffer, offset, count);
                if (got > 0)
                {
                    dsp.ProcessInPlace(buffer.AsSpan(offset, got), got);
                    return got;
                }
                sourceDone = true;
            }
            return dsp.ReadTail(buffer.AsSpan(offset, count));
        }
    }

    public void Dispose()
    {
        disposed = true;
        Stop();
        wake.Set();
        worker.Join(1500);
    }
}
