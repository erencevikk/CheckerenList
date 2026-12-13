namespace CheckerenList.Core;

public enum AtcListenMode
{
    Off = 0,
    AutoResume = 1,
    HoldUntilManual = 2
}

/// <summary>
/// Recognises VATSIM, IVAO and AI ATC pilot clients (adapted from PilotPing's VatsimSupport and IvaoDetection)
/// together with any user-specified extra process names, while never matching the simulator or CheckerenList itself.
/// </summary>
public static class AtcProcessMatcher
{
    private static readonly string[] BuiltInExact =
    [
        // VATSIM (PilotPing VatsimSupport + standalone AFV clients)
        "vPilot", "xPilot", "swiftguistd", "swiftcore", "TrackAudio", "AudioForVATSIM", "VectorAudio",
        // IVAO (PilotPing IvaoDetection)
        "PilotUI", "Altitude", "ivap", "xivap",
        // AI / Offline ATC
        "BeyondATC", "BeyondATC.Player", "SayIntentions", "SayIntentionsAI", "FSHud", "Pilot2ATC"
    ];

    private static readonly string[] Excluded =
    [
        "CheckerenList", "FlightSimulator", "FlightSimulator2024", "X-Plane"
    ];

    public static bool IsAtcProcess(string? processName, string? extraCsv = null)
    {
        if (string.IsNullOrWhiteSpace(processName)) return false;
        string clean = Path.GetFileNameWithoutExtension(processName.Trim());
        if (clean.Length == 0) return false;
        foreach (var blocked in Excluded)
            if (clean.Equals(blocked, StringComparison.OrdinalIgnoreCase)) return false;

        if (clean.StartsWith("pilot_core_", StringComparison.OrdinalIgnoreCase)) return true;
        foreach (var known in BuiltInExact)
            if (clean.Equals(known, StringComparison.OrdinalIgnoreCase)) return true;

        if (!string.IsNullOrWhiteSpace(extraCsv))
        {
            foreach (var part in extraCsv.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string custom = Path.GetFileNameWithoutExtension(part);
                if (custom.Length > 0 &&
                    !Excluded.Any(b => custom.Equals(b, StringComparison.OrdinalIgnoreCase)) &&
                    clean.Equals(custom, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }
}

/// <summary>
/// Fast-attack, hangover-release gate for ATC audio activity so natural word gaps inside an ATC transmission
/// do not cause premature checklist resumption.
/// </summary>
public sealed class AtcAudioGate(float threshold = 0.015f, double hangoverSeconds = 2.2)
{
    private static readonly TimeSpan ReplyWindow = TimeSpan.FromSeconds(40);
    private DateTimeOffset? lastAboveUtc;
    private long heardTicks; // last audible sample; read from the UI thread

    /// <summary>
    /// ATC was actually audible within the last <paramref name="quiet"/>. Unlike <see cref="Active"/> this ignores
    /// the window that waits for the pilot's reply.
    /// </summary>
    public bool HeardWithin(TimeSpan quiet, DateTimeOffset nowUtc) =>
        Interlocked.Read(ref heardTicks) is var ticks && ticks != 0 && nowUtc.UtcTicks - ticks < quiet.Ticks;
    public float Threshold { get; } = Math.Clamp(threshold, 0.002f, 0.5f);
    public TimeSpan Hangover { get; } = TimeSpan.FromSeconds(Math.Clamp(hangoverSeconds, 0.3, 10.0));
    public bool Active { get; private set; }
    public string ActiveSource { get; private set; } = "";
    public float LastPeak { get; private set; }

    public bool Observe(float peak, string? sourceName, DateTimeOffset nowUtc, bool waitForReply = false)
    {
        LastPeak = float.IsFinite(peak) && peak > 0 ? peak : 0f;
        if (LastPeak >= Threshold)
        {
            lastAboveUtc = nowUtc;
            Interlocked.Exchange(ref heardTicks, nowUtc.UtcTicks);
            Active = true;
            if (!string.IsNullOrWhiteSpace(sourceName)) ActiveSource = sourceName;
            return true;
        }
        if (Active && lastAboveUtc is { } last && nowUtc - last < (waitForReply ? ReplyWindow : Hangover))
            return true;

        Active = false;
        ActiveSource = "";
        lastAboveUtc = null;
        return false;
    }

    public void Reset()
    {
        Active = false;
        ActiveSource = "";
        LastPeak = 0f;
        lastAboveUtc = null;
        Interlocked.Exchange(ref heardTicks, 0);
    }
}
