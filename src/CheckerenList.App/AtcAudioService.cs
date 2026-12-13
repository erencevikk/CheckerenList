using System.Diagnostics;
using CheckerenList.Core;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace CheckerenList.App;

/// <summary>
/// Passively monitors Windows WASAPI render sessions for ATC client audio (vPilot, Altitude, TrackAudio,
/// BeyondATC, SayIntentions, etc.) on a background worker so the copilot never speaks over incoming radio calls.
/// </summary>
public sealed class AtcAudioService : IDisposable
{
    private readonly Func<AppSettings> settings;
    private readonly AtcAudioGate gate = new();
    private readonly CancellationTokenSource cts = new();
    private readonly Dictionary<int, (string Name, DateTimeOffset At)> pidCache = [];
    private DateTimeOffset lastPruneUtc;

    public bool Active => gate.Active;
    public string ActiveClient => gate.ActiveSource;
    public float LastPeak => gate.LastPeak;
    public bool HeardWithin(TimeSpan quiet) => gate.HeardWithin(quiet, DateTimeOffset.UtcNow);

    public AtcAudioService(Func<AppSettings> settings)
    {
        this.settings = settings;
        _ = Task.Run(() => LoopAsync(cts.Token));
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            bool waitForReply = false;
            try
            {
                var current = settings();
                if (current.AtcListen == AtcListenMode.Off)
                {
                    gate.Reset();
                    await Task.Delay(500, ct);
                    continue;
                }
                waitForReply = current.AtcListen == AtcListenMode.AutoResume;
                var (peak, source) = SamplePeak(current.AtcExtraProcesses);
                gate.Observe(peak, source, DateTimeOffset.UtcNow, waitForReply);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch { gate.Observe(0f, null, DateTimeOffset.UtcNow, waitForReply); }

            try { await Task.Delay(150, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private (float Peak, string Source) SamplePeak(string extraCsv)
    {
        var now = DateTimeOffset.UtcNow;
        if (now - lastPruneUtc > TimeSpan.FromSeconds(15))
        {
            lastPruneUtc = now;
            foreach (var stale in pidCache.Where(kv => now - kv.Value.At > TimeSpan.FromSeconds(15)).Select(kv => kv.Key).ToList())
                pidCache.Remove(stale);
        }

        float bestPeak = 0f;
        string bestSource = "";
        using var enumerator = new MMDeviceEnumerator();
        var seenDevices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roles = new[] { Role.Communications, Role.Multimedia, Role.Console };

        foreach (var role in roles)
        {
            MMDevice? device = null;
            try
            {
                if (!enumerator.HasDefaultAudioEndpoint(DataFlow.Render, role)) continue;
                device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, role);
                if (!seenDevices.Add(device.ID)) continue;

                var sessions = device.AudioSessionManager.Sessions;
                for (int i = 0; i < sessions.Count; i++)
                {
                    using var session = sessions[i];
                    if (session.State != AudioSessionState.AudioSessionStateActive) continue;
                    int pid = unchecked((int)session.GetProcessID);
                    if (pid <= 0) continue;
                    string procName = ResolveProcessName(pid, now);
                    if (!AtcProcessMatcher.IsAtcProcess(procName, extraCsv)) continue;
                    float peak = session.AudioMeterInformation.MasterPeakValue;
                    if (float.IsFinite(peak) && peak > bestPeak)
                    {
                        bestPeak = peak;
                        bestSource = procName;
                    }
                }
            }
            catch { }
            finally { device?.Dispose(); }
        }
        return (bestPeak, bestSource);
    }

    private string ResolveProcessName(int pid, DateTimeOffset now)
    {
        if (pidCache.TryGetValue(pid, out var cached) && now - cached.At < TimeSpan.FromSeconds(5))
            return cached.Name;
        string name = "";
        try
        {
            using var proc = Process.GetProcessById(pid);
            name = proc.ProcessName ?? "";
        }
        catch { }
        pidCache[pid] = (name, now);
        return name;
    }

    public void Dispose() => cts.Cancel();
}
