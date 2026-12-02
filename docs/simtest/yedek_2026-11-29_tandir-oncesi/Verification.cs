namespace CheckerenList.Core;

public enum CheckState { Met, NotMet, Unknown }

/// <param name="Trusted">Every mapping used by the result has been confirmed for this simulator and profile.</param>
public readonly record struct CheckResult(CheckState State, bool Trusted, string Detail)
{
    /// <summary>When the oldest value behind this result was read.</summary>
    public DateTimeOffset SampleTime { get; init; }
    public static CheckResult Unreadable(string detail) => new(CheckState.Unknown, false, detail);
}

/// <summary>Mapping confirmations made by the user in the cockpit. Replay data is never recorded here.</summary>
public interface ITrustStore
{
    bool IsConfirmed(string key);
    void Set(string key, bool confirmed);
}

public sealed class MemoryTrustStore : ITrustStore
{
    private readonly HashSet<string> keys = [];
    public bool IsConfirmed(string key) => keys.Contains(key);
    public void Set(string key, bool confirmed) { if (confirmed) keys.Add(key); else keys.Remove(key); }
}

/// <summary>
/// Remembers which add-on variables have proven that they exist. MSFS returns 0 for an L:var that does not
/// exist, so a zero is only believed after the same variable has shown a different value in this session.
/// </summary>
public sealed class SignalMemory
{
    private readonly HashSet<string> proven = [];
    private string session = "";

    public void Observe(Snapshot snapshot)
    {
        string key = snapshot.Session + "|" + snapshot.Aircraft.Path + "|" + snapshot.Sim;
        if (key != session)
        {
            session = key;
            proven.Clear();
        }
        if (!snapshot.Connected) return;
        foreach (var (name, sample) in snapshot.Signals)
        {
            if (proven.Contains(name) || !double.IsFinite(sample.Value)) continue;
            if (Math.Abs(sample.Value) > 1e-9) proven.Add(name);
        }
    }

    public bool Proven(string name) => proven.Contains(name);

    /// <summary>Another profile may give the same name a different variable.</summary>
    public void Reset() { session = ""; proven.Clear(); }
}

public sealed class Verifier(ITrustStore trust, SignalMemory memory)
{
    public static string TrustKey(AircraftProfile profile, SimKind sim, string signal) =>
        $"{profile.Id}|{sim.Id()}|{signal}|{(profile.Signals.TryGetValue(signal, out var d) ? d.Mapping(sim) : "standard")}";

    public bool IsTrusted(AircraftProfile profile, Snapshot snapshot, string signal)
    {
        if (snapshot.Replay) return true; // example data proves the flow only; the screen says so
        if (profile.Signals.TryGetValue(signal, out var d) && d.VerifiedOn.Contains(snapshot.Sim.Id())) return true;
        return trust.IsConfirmed(TrustKey(profile, snapshot.Sim, signal));
    }

    public static bool NeedsExistenceProof(AircraftProfile profile, SimKind sim, string signal) =>
        sim != SimKind.XPlane12 && profile.Signals.TryGetValue(signal, out var d) &&
        d.Msfs?.Var.StartsWith("L:", StringComparison.OrdinalIgnoreCase) == true;

    public CheckResult Evaluate(AircraftProfile profile, Condition condition, Snapshot snapshot, DateTimeOffset now)
    {
        if (!snapshot.Connected) return CheckResult.Unreadable("not connected");
        if (snapshot.Paused) return CheckResult.Unreadable("simulator paused");
        if (snapshot.Slew) return CheckResult.Unreadable("slew active");
        var result = Walk(profile, condition, snapshot, now);
        var times = condition.SignalNames().Where(snapshot.Signals.ContainsKey).Select(n => snapshot.Signals[n].Updated).ToList();
        if (times.Count > 0) result = result with { SampleTime = times.Min() };
        // With changed simulation rate the reading is shown but never closes an item by itself.
        return Math.Abs(snapshot.SimRate - 1) > 0.05 ? result with { Trusted = false, Detail = result.Detail + " (sim rate)" } : result;
    }

    /// <summary>
    /// What the numbers say right now, without trust or the existence rule. Used only to notice that a switch
    /// has been in the other position; it can never close an item or start a checklist by itself.
    /// </summary>
    public CheckState EvaluateReading(AircraftProfile profile, Condition condition, Snapshot snapshot, DateTimeOffset now) =>
        snapshot.Connected && !snapshot.Paused && !snapshot.Slew
            ? Walk(profile, condition, snapshot with { Replay = true }, now).State : CheckState.Unknown;

    private CheckResult Walk(AircraftProfile profile, Condition c, Snapshot snapshot, DateTimeOffset now)
    {
        if (c.All is { Count: > 0 } all)
        {
            var parts = all.Select(x => Walk(profile, x, snapshot, now)).ToList();
            var failed = parts.Where(p => p.State == CheckState.NotMet).ToList();
            if (failed.Count > 0) return new(CheckState.NotMet, failed.Any(p => p.Trusted), Join(parts));
            if (parts.Any(p => p.State == CheckState.Unknown)) return new(CheckState.Unknown, false, Join(parts));
            return new(CheckState.Met, parts.All(p => p.Trusted), Join(parts));
        }
        if (c.Any is { Count: > 0 } any)
        {
            var parts = any.Select(x => Walk(profile, x, snapshot, now)).ToList();
            var met = parts.Where(p => p.State == CheckState.Met).ToList();
            if (met.Count > 0) return new(CheckState.Met, met.Any(p => p.Trusted), Join(parts));
            if (parts.Any(p => p.State == CheckState.Unknown)) return new(CheckState.Unknown, false, Join(parts));
            return new(CheckState.NotMet, parts.All(p => p.Trusted), Join(parts));
        }

        string name = c.Signal ?? "";
        if (snapshot.Read(name, now) is not { } value) return CheckResult.Unreadable(name + ": no current data");
        if (!snapshot.Replay && NeedsExistenceProof(profile, snapshot.Sim, name) && Math.Abs(value) < 1e-9 && !memory.Proven(name))
            return CheckResult.Unreadable(name + ": reads 0 and has not proven that it exists yet");
        bool holds = c.Op switch
        {
            "eq" => Math.Abs(value - c.Value) <= c.Tolerance,
            "ne" => Math.Abs(value - c.Value) > c.Tolerance,
            "gt" => value > c.Value,
            "ge" => value >= c.Value,
            "lt" => value < c.Value,
            "le" => value <= c.Value,
            "between" => value >= c.Value && value <= c.Value2,
            _ => false
        };
        return new(holds ? CheckState.Met : CheckState.NotMet, IsTrusted(profile, snapshot, name),
            FormattableString.Invariant($"{name}={value:0.##}"));
    }

    private static string Join(IEnumerable<CheckResult> parts) => string.Join(", ", parts.Select(p => p.Detail));
}

/// <summary>Requires the same result on several samples spread over a minimum time.</summary>
public sealed class StabilityGate(double seconds = 2.0)
{
    private CheckState? state;
    private DateTimeOffset since, last;
    private int samples;

    public void Reset() { state = null; samples = 0; }

    /// <summary>Returns true once <paramref name="current"/> has held. Repeated ticks on one packet do not count.</summary>
    public bool Observe(CheckState current, DateTimeOffset sampleTime)
    {
        if (state != current || sampleTime < last || sampleTime - last > Snapshot.MaxAge)
        {
            state = current;
            since = last = sampleTime;
            samples = 1;
            return false;
        }
        if (sampleTime > last) { samples++; last = sampleTime; }
        return samples >= 2 && (last - since).TotalSeconds >= seconds;
    }
}
