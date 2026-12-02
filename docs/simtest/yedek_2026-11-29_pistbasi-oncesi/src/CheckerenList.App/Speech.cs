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
    private readonly Queue<SpeechLine> queue = new();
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
        lock (gate) queue.Enqueue(line);
        wake.Set();
    }

    public void Stop()
    {
        lock (gate)
        {
            queue.Clear();
            epoch++;
            interrupt.Set();
        }
    }

    public static string[] Voices()
    {
        using var synth = new SpeechSynthesizer();
        return synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name).ToArray();
    }

    public string RecordingsFolder =>
        settings().RecordingsFolder is { Length: > 0 } custom ? custom : AppPaths.DefaultRecordings();

    /// <summary>The user's own recording for a line, if present.</summary>
    public string? Recording(string audioId)
    {
        if (audioId.Length == 0 || audioId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        string file = Path.Combine(RecordingsFolder, audioId + ".wav");
        return File.Exists(file) && new FileInfo(file).Length > 1000 ? file : null;
    }

    private void Run()
    {
        while (!disposed)
        {
            SpeechLine? line = null;
            int mine = 0;
            lock (gate)
            {
                if (queue.Count > 0)
                {
                    line = queue.Dequeue();
                    speaking = true;
                    mine = epoch;
                    interrupt.Reset();
                }
            }
            if (line is null) { wake.WaitOne(500); continue; }
            try
            {
                string? recording = line.SystemVoice ? null : Recording(line.AudioId);
                Speaking?.Invoke(line, recording is not null);
                if (!Muted)
                {
                    try { Play(recording ?? Synthesize(line), mine); }
                    catch (Exception e) when (recording is not null)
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
                LastError = e.Message;
                Log.Write("speech", e);
            }
            finally
            {
                // The silence clock starts before anyone can see that speaking has ended.
                lock (gate)
                {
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
        var volume = new VolumeSampleProvider(reader) { Volume = (float)Math.Clamp(settings().Volume, 0, 1) };
        using var done = new ManualResetEventSlim(false);
        output.PlaybackStopped += (_, _) => done.Set();
        output.Init(volume);
        lock (gate) if (mine != epoch) return;
        output.Play();
        WaitHandle.WaitAny([done.WaitHandle, interrupt.WaitHandle], reader.TotalTime + TimeSpan.FromSeconds(3));
        output.Stop();
        done.Wait(500);
    }

    public void Dispose()
    {
        disposed = true;
        Stop();
        wake.Set();
        worker.Join(1500);
    }
}
