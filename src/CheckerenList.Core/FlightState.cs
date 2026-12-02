namespace CheckerenList.Core;

/// <summary>
/// What a restarted app cannot see from the cockpit: that this aircraft has just flown, and which checklists were
/// finished. Saved on this PC while a flight is in progress and used to carry on after a restart.
/// </summary>
/// <param name="Completed">Finished checklists.</param>
/// <param name="Open">The checklist that was being read and not finished; empty when none.</param>
public sealed record FlightState(DateTimeOffset Saved, string Profile, string Aircraft, string Sim, bool Replay,
    double Latitude, double Longitude, bool HasFlown, bool Arrived, DateTimeOffset? Touchdown, List<string> Completed, string Open,
    double Altitude = 0)
{
    public bool CardOpened { get; init; }

    /// <summary>Older than this, or farther away, and it is taken to be another flight.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(20);
    public const double MaxDistanceNm = 5;
    public static readonly TimeSpan MaxAgeInAir = TimeSpan.FromMinutes(10);
}
