// Reused unchanged from PilotPing 1.0.6 (src/PilotPing.Core/PauseDetector.cs); only the namespace differs.
namespace CheckerenList.Sim;

/// <summary>
/// Decides whether MSFS is paused. ABSOLUTE TIME keeps running during some pauses (measured in MSFS 2024),
/// so the pause flags are the first source and the aircraft position is the proof: an airborne aircraft that
/// reports speed but does not move is stopped, and one that keeps moving is not.
/// </summary>
public sealed class PauseDetector
{
    /// <summary>Pause_EX1 bit set by the "Active Pause" function.</summary>
    public const uint ActivePauseFlag = 4;
    private const double ProofSeconds = 3, SamePosition = 1e-7, MinSpeedKt = 50;

    private bool pauseEvent, running = true;
    private DateTimeOffset? flaggedSince, stillSince, movingSince, lastSample, simTimeAdvanced;
    private double latitude, longitude, simTime = double.NaN;

    /// <summary>Last Pause_EX1 value, or null while the simulator has not sent one.</summary>
    public uint? PauseEx1 { get; private set; }

    public void Reset()
    {
        PauseEx1 = null;
        pauseEvent = false;
        running = true;
        flaggedSince = null;
        ResetSamples();
    }

    /// <summary>A new flight or aircraft: the earlier positions prove nothing. Pause flags stay as last reported.</summary>
    public void ResetSamples()
    {
        stillSince = movingSince = lastSample = simTimeAdvanced = null;
        simTime = double.NaN;
    }

    public void SetPauseEx1(uint flags, DateTimeOffset now) { PauseEx1 = flags; TrackFlag(now); }
    public void SetPauseEvent(bool value, DateTimeOffset now) { pauseEvent = value; TrackFlag(now); }
    public void SetRunning(bool value) => running = value;

    private bool Flagged => PauseEx1 is { } flags ? flags != 0 : pauseEvent;

    private void TrackFlag(DateTimeOffset now)
    {
        if (!Flagged) flaggedSince = null;
        else flaggedSince ??= now;
    }

    public void Sample(double lat, double lon, double groundSpeedKt, bool onGround, double absoluteTime, DateTimeOffset now)
    {
        if (!double.IsFinite(simTime) || Math.Abs(absoluteTime - simTime) > 0.0005)
        {
            simTime = absoluteTime;
            simTimeAdvanced = now;
            running = true;
        }

        bool usable = !onGround && groundSpeedKt > MinSpeedKt && lastSample is { } previous && now - previous < TimeSpan.FromSeconds(10);
        if (!usable) stillSince = movingSince = null;
        else if (Math.Abs(lat - latitude) < SamePosition && Math.Abs(lon - longitude) < SamePosition)
        {
            stillSince ??= lastSample;
            movingSince = null;
        }
        else
        {
            movingSince ??= lastSample;
            stillSince = null;
        }
        latitude = lat;
        longitude = lon;
        lastSample = now;
    }

    public bool IsPaused(DateTimeOffset now)
    {
        // Position proof only counts while samples keep arriving.
        bool recent = lastSample is { } sample && now - sample < TimeSpan.FromSeconds(2.5);
        if (recent && stillSince is { } still && lastSample - still >= TimeSpan.FromSeconds(ProofSeconds)) return true;
        if (Flagged)
        {
            // A flag that stays set while the aircraft keeps flying is stale.
            bool stale = recent && movingSince is { } moving && flaggedSince is { } flagged &&
                         lastSample - (moving > flagged ? moving : flagged) >= TimeSpan.FromSeconds(ProofSeconds);
            return !stale;
        }
        // Older signal for pauses that raise no flag: the simulation stopped and its clock stands still.
        return (pauseEvent || !running) && simTimeAdvanced is { } advanced && now - advanced > TimeSpan.FromSeconds(3.5);
    }
}
