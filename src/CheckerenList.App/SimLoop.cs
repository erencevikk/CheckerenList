using CheckerenList.Core;
using CheckerenList.Sim;

namespace CheckerenList.App;

/// <summary>
/// Polls the simulator on one background task. While nothing is connected it only tries now and then; when a
/// simulator closes, data requests stop with it.
/// </summary>
public sealed class SimLoop(AppSettings settings, Action<Snapshot> publish, Func<string, ISimSource[]>? sourceFactory = null) : IDisposable
{
    private CancellationTokenSource? stop;
    private Task? task;
    private volatile AircraftProfile? profile;
    private Func<string> status = () => "";
    public string Status => status();

    public void SetProfile(AircraftProfile? value) => profile = value;

    public void Start(AircraftProfile? current)
    {
        Stop();
        profile = current;
        stop = new CancellationTokenSource();
        var token = stop.Token;
        string choice = settings.Source;
        task = Task.Run(() => Run(choice, token));
    }

    private async Task Run(string choice, CancellationToken token)
    {
        using var msfs = sourceFactory is null ? new MsfsSource(() => settings.SimConnectPath, () => settings.Language) : null;
        using var xplane = sourceFactory is null ? new XPlaneSource(language: () => settings.Language) : null;
        ISimSource[] sources = sourceFactory?.Invoke(choice) ?? (choice switch { "msfs" => [msfs!], "xplane" => [xplane!], _ => [msfs!, xplane!] });
        ISimSource? active = null;
        bool wasConnected = false;
        while (!token.IsCancellationRequested)
        {
            try
            {
                Snapshot snapshot = new() { Time = DateTimeOffset.UtcNow };
                foreach (var source in active is null ? sources : [active])
                {
                    source.SetProfile(profile);
                    snapshot = await source.PollAsync(token).ConfigureAwait(false);
                    if (snapshot.Connected) { active = source; break; }
                }
                if (!snapshot.Connected) active = null;
                var activeCopy = active;
                status = () => activeCopy?.Status ?? string.Join("  |  ", sources.Select(s => s.Status));
                // Disconnected states are only published once, so the screen is not woken for nothing.
                if (snapshot.Connected || wasConnected) publish(snapshot);
                wasConnected = snapshot.Connected;
                await Task.Delay(snapshot.Connected ? 400 : 2000, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception e)
            {
                Log.Write("sim loop", e);
                status = () => e.Message;
                active = null;
                if (wasConnected) publish(new Snapshot { Time = DateTimeOffset.UtcNow });
                wasConnected = false;
                try { await Task.Delay(5000, token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        }
        if (wasConnected) publish(new Snapshot { Time = DateTimeOffset.UtcNow });
    }

    public void Stop()
    {
        if (stop is null) return;
        stop.Cancel();
        try { task?.Wait(4000); } catch (AggregateException) { }
        stop.Dispose();
        stop = null;
        task = null;
    }

    public void Dispose() => Stop();
}
