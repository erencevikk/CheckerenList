namespace CheckerenList.Core;

public enum TenThousandCrossing { None, Climb, Descent }

/// <summary>One advisory per direction per airborne leg based on continuous indicated-altitude samples.</summary>
public sealed class TenThousandFlow
{
    public static readonly SpeechLine Announcement =
        new("sys.ten_thousand_flow", "Ten thousand flow.", BuiltInRecordingOnly: true);

    private double? previousAltitude;
    private DateTimeOffset previousSample;
    private string session = "", flight = "";
    private bool climbed, descended;

    public TenThousandCrossing Observe(Snapshot s, DateTimeOffset now)
    {
        if (!s.Connected)
        {
            previousAltitude = null;
            return TenThousandCrossing.None;
        }
        if (s.Flight != flight || s.Read(Sig.OnGround, now) is > 0.5)
        {
            climbed = descended = false;
            previousAltitude = null;
        }
        if (s.Session != session) previousAltitude = null;
        session = s.Session;
        flight = s.Flight;

        if (!s.Usable(now) || s.Replay || s.SimRate != 1 || s.Read(Sig.OnGround, now) is not <= 0.5 ||
            s.Read(Sig.IndicatedAltitude, now) is not { } altitude || s.Read(Sig.VerticalSpeed, now) is not { } verticalSpeed)
        {
            previousAltitude = null;
            return TenThousandCrossing.None;
        }
        var sample = s.Signals[Sig.IndicatedAltitude].Updated;
        if (previousAltitude.HasValue && sample <= previousSample) return TenThousandCrossing.None;
        var earlier = sample - previousSample <= Snapshot.MaxAge ? previousAltitude : null;
        previousAltitude = altitude;
        previousSample = sample;
        if (!climbed && earlier is < 9500 && altitude >= 9500 && verticalSpeed > 150)
        {
            climbed = true;
            return TenThousandCrossing.Climb;
        }
        if (!descended && earlier is > 10500 && altitude <= 10500 && verticalSpeed < -150)
        {
            descended = true;
            return TenThousandCrossing.Descent;
        }
        return TenThousandCrossing.None;
    }
}

public enum AdvisoryStep { Wait, Say, Expired }

/// <summary>
/// The crossing's one short advisory, waiting for a free moment. It outlives a busy frequency and an open checklist,
/// and remembers what held it back so the flight log can say why it was not heard.
/// </summary>
public sealed class PendingAdvisory
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(3);
    private DateTimeOffset deadline;

    public bool Pending { get; private set; }
    public string LastBlocker { get; private set; } = "";

    public void Arm(DateTimeOffset now)
    {
        Pending = true;
        deadline = now + Lifetime;
        LastBlocker = "";
    }

    public void Cancel() => Pending = false;

    /// <param name="blocker">What keeps the copilot quiet right now; null when it may speak.</param>
    public AdvisoryStep Tick(DateTimeOffset now, string? blocker)
    {
        if (!Pending) return AdvisoryStep.Wait;
        if (now >= deadline)
        {
            Pending = false;
            return AdvisoryStep.Expired;
        }
        if (blocker is not null)
        {
            LastBlocker = blocker;
            return AdvisoryStep.Wait;
        }
        Pending = false;
        return AdvisoryStep.Say;
    }
}
