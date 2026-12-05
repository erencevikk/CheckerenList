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

    public void Observe(Snapshot snapshot, DateTimeOffset? observedAt = null)
    {
        string key = snapshot.Session + "|" + snapshot.Aircraft.Path + "|" + snapshot.Sim;
        if (key != session)
        {
            session = key;
            proven.Clear();
        }
        if (!snapshot.Connected) return;
        var now = observedAt ?? snapshot.Time;
        foreach (var (name, sample) in snapshot.Signals)
        {
            if (proven.Contains(name) || now - sample.Updated > Snapshot.MaxAge ||
                sample.Updated - now > TimeSpan.FromSeconds(1)) continue;
            double raw = sample.RawValue ?? sample.Value;
            if (double.IsFinite(raw) && Math.Abs(raw) > 1e-9) proven.Add(name);
        }
    }

    public bool Proven(string name) => proven.Contains(name);

    /// <summary>Another profile may give the same name a different variable.</summary>
    public void Reset() { session = ""; proven.Clear(); }
}

public sealed class Verifier(ITrustStore trust, SignalMemory memory)
{
    public static string TrustKey(AircraftProfile profile, SimKind sim, string signal) =>
        $"{profile.Id}|{sim.Id()}|{signal}|{(profile.Signals.TryGetValue(signal, out var d) ? d.TrustMapping(sim) : "standard")}";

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
        // With changed simulation rate the reading is shown but never closes an item by itself.
        return Math.Abs(snapshot.SimRate - 1) > 0.05 ? result with { Trusted = false, Detail = result.Detail + " (sim rate)" } : result;
    }

    /// <summary>
    /// The current comparison before trust and the default L:Var existence check. Lets the scheduler distinguish
    /// a visible opposite position from missing data. Conditions explicitly requiring observation still honor that guard.
    /// A reading on its own cannot close an item or start a checklist.
    /// </summary>
    public CheckState EvaluateReading(AircraftProfile profile, Condition condition, Snapshot snapshot, DateTimeOffset now) =>
        snapshot.Connected && !snapshot.Paused && !snapshot.Slew
            ? Walk(profile, condition, snapshot, now, rawReading: true).State : CheckState.Unknown;

    private CheckResult Walk(AircraftProfile profile, Condition c, Snapshot snapshot, DateTimeOffset now, bool rawReading = false)
    {
        if (c.All is { Count: > 0 } all)
        {
            var parts = all.Select(x => Walk(profile, x, snapshot, now, rawReading)).ToList();
            var failed = parts.Where(p => p.State == CheckState.NotMet).ToList();
            if (failed.Count > 0) return Decisive(CheckState.NotMet, failed, parts);
            if (parts.Any(p => p.State == CheckState.Unknown)) return new(CheckState.Unknown, false, Join(parts));
            return new(CheckState.Met, parts.All(p => p.Trusted), Join(parts)) { SampleTime = parts.Min(p => p.SampleTime) };
        }
        if (c.Any is { Count: > 0 } any)
        {
            var parts = any.Select(x => Walk(profile, x, snapshot, now, rawReading)).ToList();
            var met = parts.Where(p => p.State == CheckState.Met).ToList();
            if (met.Count > 0) return Decisive(CheckState.Met, met, parts);
            if (parts.Any(p => p.State == CheckState.Unknown)) return new(CheckState.Unknown, false, Join(parts));
            return new(CheckState.NotMet, parts.All(p => p.Trusted), Join(parts)) { SampleTime = parts.Min(p => p.SampleTime) };
        }

        string name = c.Signal ?? "";
        if (snapshot.Read(name, now) is not { } value) return CheckResult.Unreadable(name + ": no current data");
        double raw = snapshot.Signals[name].RawValue ?? value;
        if (!snapshot.Replay && (!rawReading || c.RequireObserved) && NeedsExistenceProof(profile, snapshot.Sim, name) &&
            Math.Abs(raw) < 1e-9 && !memory.Proven(name))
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
            FormattableString.Invariant($"{name}={value:0.##}")) { SampleTime = snapshot.Signals[name].Updated };
    }

    private static CheckResult Decisive(CheckState state, List<CheckResult> decisive, List<CheckResult> parts)
    {
        bool trusted = decisive.Any(p => p.Trusted);
        return new(state, trusted, Join(parts))
        {
            SampleTime = decisive.Where(p => p.Trusted == trusted).Max(p => p.SampleTime)
        };
    }

    private static string Join(IEnumerable<CheckResult> parts) => string.Join(", ", parts.Select(p => p.Detail));
}

/// <summary>Requires the same result on several samples spread over a minimum time.</summary>
public sealed class StabilityGate(double seconds = 2.0)
{
    private CheckState? state;
    private DateTimeOffset since, last;
    private int samples;
    internal DateTimeOffset Since => since;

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
