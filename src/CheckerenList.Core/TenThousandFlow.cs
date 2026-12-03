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
