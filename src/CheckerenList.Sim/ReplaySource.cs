using System.Text.Json;
using CheckerenList.Core;

namespace CheckerenList.Sim;

public sealed class ReplayScript
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Which simulator the example pretends to be. The screen always says that it is example data.</summary>
    public string Sim { get; set; } = "msfs2024";
    public ReplayAircraft Aircraft { get; set; } = new();
    public Dictionary<string, double> Initial { get; set; } = [];
    public List<ReplayStep> Steps { get; set; } = [];
    public double Length => Steps.Count == 0 ? 0 : Steps.Max(s => s.T);

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
    };

    public static ReplayScript Load(string file) =>
        JsonSerializer.Deserialize<ReplayScript>(File.ReadAllText(file), Json) ?? throw new InvalidDataException("Empty replay");

    /// <summary>Signal values at a script time. Values named in a step's ramp change gradually until that step.</summary>
    public Dictionary<string, double> At(double t)
    {
        var values = new Dictionary<string, double>(Initial);
        double previous = 0;
        foreach (var step in Steps.OrderBy(s => s.T))
        {
            if (step.T <= t)
            {
                foreach (var (k, v) in step.Set) values[k] = v;
                previous = step.T;
                continue;
            }
            double share = step.T > previous ? Math.Clamp((t - previous) / (step.T - previous), 0, 1) : 0;
            foreach (string name in step.Ramp)
                if (step.Set.TryGetValue(name, out var target) && values.TryGetValue(name, out var from))
                    values[name] = from + (target - from) * share;
            break;
        }
        return values;
    }
}

public sealed class ReplayAircraft
{
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Icao { get; set; } = "";
}

public sealed class ReplayStep
{
    public double T { get; set; }
    public string Label { get; set; } = "";
    public Dictionary<string, double> Set { get; set; } = [];
    public List<string> Ramp { get; set; } = [];
}

/// <summary>Plays recorded or example telemetry through the same pipeline as a live simulator.</summary>
public sealed class ReplaySource(ReplayScript script, Func<DateTimeOffset>? clock = null, Func<string?>? language = null) : ISimSource
{
    private readonly Func<DateTimeOffset> now = clock ?? (() => DateTimeOffset.UtcNow);
    private readonly string session = "replay-" + Guid.NewGuid().ToString("N");
    private DateTimeOffset? last;

    public double Position { get; private set; }
    public bool Frozen { get; set; }
    public double Speed { get; set; } = 1;
    public ReplayScript Script => script;
    public string Status => I18n.F(language?.Invoke(), "ÖRNEK VERİ • {0} • {1:0}/{2:0} sn", "EXAMPLE • {0} • {1:0}/{2:0} s", script.Name, Position, script.Length);
    public string Label => script.Steps.Where(s => s.T <= Position && s.Label.Length > 0).OrderBy(s => s.T).LastOrDefault()?.Label ?? "";

    public void SetProfile(AircraftProfile? profile) { }

    public void Seek(double position) => Position = Math.Clamp(position, 0, script.Length);

    public Task<Snapshot> PollAsync(CancellationToken cancellationToken)
    {
        var time = now();
        if (last is { } previous && !Frozen) Position = Math.Min(script.Length, Position + (time - previous).TotalSeconds * Speed);
        last = time;
        return Task.FromResult(new Snapshot
        {
            Time = time,
            Connected = true,
            Replay = true,
            Sim = SimKinds.Parse(script.Sim),
            SimVersion = "replay",
            Session = session,
            Aircraft = new(script.Aircraft.Title, script.Aircraft.Path, script.Aircraft.Icao),
            Signals = script.At(Position).ToDictionary(p => p.Key, p => new SignalSample(p.Value, time))
        });
    }

    public void Dispose() { }
}
