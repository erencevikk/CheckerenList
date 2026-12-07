using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CheckerenList.Core;

public enum JournalState { InProgress, Completed, Incomplete, Interrupted, Legacy }
public enum JournalMark
{
    Ground, Takeoff, ObservedAirborne, Cruise, Tod, Descent, Approach, GoAround, Touchdown, Finished, Interrupted,
    Parked, EngineOn, EngineOff
}

public sealed record JournalPoint(DateTimeOffset Time, double Latitude, double Longitude, bool Break = false);
public sealed record JournalEvent(DateTimeOffset Time, JournalMark Kind);
public sealed record JournalLanding(DateTimeOffset Time, double? Rate, double? Ias, double? Pitch, double? Bank,
    LandingAssessment? Assessment, LandingReplayFrame[]? Replay);
public sealed record JournalResult(DateTimeOffset Time, double? Rate, int? Score);
public sealed record JournalWaypoint(string Ident, string Name, double Latitude, double Longitude, bool IsSidStar = false, string Type = "wpt");

public sealed record JournalHeader(Guid Id, DateTimeOffset Started, DateTimeOffset LastSeen, DateTimeOffset? Landed,
    string Departure, string Arrival, string Aircraft, string Callsign, string Network, string Simulator, JournalState State,
    double DistanceNm, double AirSeconds, int LandingCount, double? Rate, double? PeakG, int? Score)
{
    public bool PartialStart { get; init; }
    public JournalResult[] Results { get; init; } = [];
    public int ChecklistsDone { get; init; }
    public int ChecklistsTotal { get; init; }
    public int VerifiedItems { get; init; }
    public int Mismatches { get; init; }
    public int PilotItems { get; init; }
    public int VoiceItems { get; init; }
    public int SkippedItems { get; init; }
    public bool AllRequiredChecklistsCompleted { get; init; }
    public string[] CompletedChecklistNames { get; init; } = [];
    public string[] SkippedChecklistNames { get; init; } = [];

    public bool HasSopAward => (AllRequiredChecklistsCompleted || (ChecklistsTotal > 0 && ChecklistsDone >= ChecklistsTotal)) && SkippedItems == 0;
    public bool HasZeroMismatchAward => (VerifiedItems + PilotItems) > 0 && Mismatches == 0;
    public bool HasPerfectAward => Score is >= 90 && HasSopAward && Mismatches == 0;
}

public sealed record JournalFlight(JournalHeader Header, JournalPoint[] Track, JournalWaypoint[] Planned,
    JournalEvent[] Timeline, JournalLanding[] Landings, string? LegacyReport = null)
{
    public int SchemaVersion { get; init; } = 1;
}

public sealed record JournalQuery(string Search, string Network, int ScoreBand, int Sort)
{
    public JournalHeader[] Apply(IEnumerable<JournalHeader> records)
    {
        var tokens = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var filtered = records.Where(h =>
        {
            string searchable = $"{h.Departure} {h.Arrival} {h.Aircraft} {h.Callsign}";
            return tokens.All(t => searchable.Contains(t, StringComparison.OrdinalIgnoreCase)) &&
                (Network.Length == 0 || h.Network.Equals(Network, StringComparison.OrdinalIgnoreCase)) &&
                (ScoreBand switch { 1 => h.Score is >= 90, 2 => h.Score is >= 75 and < 90, 3 => h.Score is < 75, 4 => h.Score is null, _ => true });
        });
        return (Sort switch
        {
            1 => filtered.OrderBy(h => h.Started),
            2 => filtered.OrderByDescending(h => h.Score ?? -1).ThenByDescending(h => h.Started),
            3 => filtered.OrderBy(h => h.Score ?? 101).ThenByDescending(h => h.Started),
            4 => filtered.OrderBy(h => h.Aircraft, StringComparer.OrdinalIgnoreCase).ThenByDescending(h => h.Started),
            _ => filtered.OrderByDescending(h => h.Started)
        }).ToArray();
    }
}

public sealed record JournalStatistics(int Flights, double Seconds, int Touchdowns, double? AverageScore, double? AverageRate,
    (JournalHeader Flight, JournalResult Landing)? Best, (JournalHeader Flight, JournalResult Landing)? Lowest,
    (string Name, int Count)[] Aircraft, (string Name, int Count)[] Airports)
{
    public int SopAwards { get; init; }
    public int ZeroMismatchAwards { get; init; }
    public int PerfectAwards { get; init; }
    public int CurrentSopStreak { get; init; }
    public int BestSopStreak { get; init; }

    public static JournalStatistics Create(JournalHeader[] entries)
    {
        var flights = entries.Where(h => h.State != JournalState.InProgress).ToArray();
        var results = flights.SelectMany(h => (h.Results.Length > 0 ? h.Results :
            h.LandingCount > 0 ? [new JournalResult(h.Landed ?? h.LastSeen, h.Rate, h.Score)] : [])
            .Select(r => (Flight: h, Landing: r))).OrderBy(x => x.Landing.Time).ToArray();
        var scores = results.Where(r => r.Landing.Score is >= 0 and <= 100).OrderBy(r => r.Landing.Score).ToArray();
        var rates = results.Select(x => x.Landing.Rate).Where(r => r is < 0 and >= -10000).ToArray();

        int sopCount = 0, zeroCount = 0, perfectCount = 0, curStreak = 0, bestStreak = 0;
        foreach (var f in flights.OrderBy(h => h.Started))
        {
            if (f.HasSopAward) { sopCount++; curStreak++; bestStreak = Math.Max(bestStreak, curStreak); }
            else if (f.ChecklistsTotal > 0) curStreak = 0;
            if (f.HasZeroMismatchAward) zeroCount++;
            if (f.HasPerfectAward) perfectCount++;
        }

        return new(
            flights.Length,
            flights.Sum(h => h.AirSeconds),
            flights.Sum(h => h.LandingCount),
            scores.Length > 0 ? scores.Average(x => (double)x.Landing.Score!.Value) : null,
            rates.Length > 0 ? rates.Average(x => x!.Value) : null,
            scores.Length > 0 ? scores[^1] : null,
            scores.Length > 0 ? scores[0] : null,
            Top(flights.Select(h => h.Aircraft)),
            Top(flights.SelectMany(h => new[] { h.Departure, h.Arrival })))
        {
            SopAwards = sopCount,
            ZeroMismatchAwards = zeroCount,
            PerfectAwards = perfectCount,
            CurrentSopStreak = curStreak,
            BestSopStreak = bestStreak
        };
    }

    private static (string, int)[] Top(IEnumerable<string> values) => values
        .Where(v => !string.IsNullOrWhiteSpace(v) && v is not ("UNKNOWN" or "ORIG" or "DEST" or "—"))
        .GroupBy(v => v, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
        .Take(5).Select(g => (g.Key, g.Count())).ToArray();
}

/// <summary>
/// Tracks live simulator flights from takeoff to arrival/shutdown (adapted from PilotPing's FlightJournal)
/// and records both PilotPing's 7-component landing assessment and CheckerenList's checklist completion stats.
/// </summary>
public sealed class FlightJournalTracker
{
    private JournalHeader? header;
    private readonly List<JournalPoint> track = [];
    private readonly List<JournalEvent> timeline = [];
    private readonly List<JournalLanding> landings = [];
    private readonly List<JournalEvent> groundEvents = [];
    private Snapshot? previous;
    private FlightPhase lastPhase;
    private DateTimeOffset? airborneSince, groundSince, connectionLost, lastCheckpoint;
    private (Snapshot Sample, DateTimeOffset Time)? groundContact;
    private (int Index, DateTimeOffset Time, Func<LandingReplayFrame[]> Read)? pendingReplay;
    private DateTimeOffset? lastNativeContact;
    private JournalPoint? firstAirPoint;
    private string session = "";
    private bool partialAirStart, breakTrack, parkedFinished;
    private double trackInterval = 3;
    private JournalFlight? recovery;

    public FlightJournalTracker(JournalFlight? recovery = null) => this.recovery = recovery;

    public event Action<JournalFlight>? LandingCompleted;

    public IReadOnlyList<JournalFlight> Observe(
        Snapshot s,
        FlightPhase phase,
        SimBriefPlan? plan,
        string network,
        ChecklistDebrief debrief,
        DateTimeOffset now)
    {
        var writes = new List<JournalFlight>(2);
        if (s.Replay) return writes;

        bool onGround = (s.Read(Sig.OnGround, now) ?? 1) > 0.5;
        double gs = s.Read(Sig.GroundSpeed, now) ?? 0;
        double agl = s.Read(Sig.Agl, now) ?? 0;
        bool healthy = s.Usable(now) && Math.Abs(s.SimRate - 1) < 0.05;

        if (!healthy)
        {
            if (recovery is { } old && now - old.Header.LastSeen > TimeSpan.FromSeconds(90))
            {
                writes.Add(Interrupted(old));
                recovery = null;
            }
            if (header is not null && !s.Connected)
            {
                connectionLost ??= now;
                if (now - connectionLost >= TimeSpan.FromSeconds(25)) writes.Add(Finish(JournalState.Interrupted, debrief));
            }
            breakTrack = true;
            return writes;
        }
        connectionLost = null;
        if (previous is not null && s.Time == previous.Time && s.Session == session) return writes;
        if (header is not null && s.Session != session)
            writes.Add(Finish(JournalState.Interrupted, debrief));
        if (session != s.Session)
        {
            previous = null; airborneSince = null; lastNativeContact = null; groundEvents.Clear(); parkedFinished = false;
        }
        session = s.Session;

        string aircraftLabel = AircraftCatalog.Describe(s.Aircraft);
        if (recovery is { } saved)
        {
            recovery = null;
            var point = saved.Track.LastOrDefault();
            double lat = s.Read(Sig.Latitude, now) ?? 0, lon = s.Read(Sig.Longitude, now) ?? 0;
            if (!onGround && aircraftLabel == saved.Header.Aircraft && s.Sim.Display() == saved.Header.Simulator &&
                now - saved.Header.LastSeen is { TotalSeconds: >= 0 and <= 90 } && point is not null && ValidPoint(lat, lon) &&
                LandingAnalysis.DistanceNm(point.Latitude, point.Longitude, lat, lon) < 5)
            {
                header = saved.Header;
                track.AddRange(saved.Track); timeline.AddRange(saved.Timeline); landings.AddRange(saved.Landings);
                breakTrack = true;
            }
            else writes.Add(Interrupted(saved));
        }

        double curLat = s.Read(Sig.Latitude, now) ?? 0, curLon = s.Read(Sig.Longitude, now) ?? 0;
        bool prevGround = previous is null || (previous.Read(Sig.OnGround, previous.Time) ?? 1) > 0.5;

        if (!onGround && airborneSince is null) partialAirStart = previous is null;
        airborneSince = onGround ? null : airborneSince ?? s.Time;

        if (onGround)
        {
            bool pb = (s.Read(Sig.ParkBrake, now) ?? 0) > 0.5;
            bool prevPb = previous is not null && (previous.Read(Sig.ParkBrake, previous.Time) ?? 0) > 0.5;
            if (pb && gs < 2 && !prevPb) ObserveGroundEvent(new(s.Time, JournalMark.Parked));
        }

        // Confirm airborne after >= 3 seconds off ground above 35 ft AGL
        if (header is null && !onGround && airborneSince is { } since && (s.Time - since).TotalSeconds >= 3 && agl > 25)
        {
            var origin = firstAirPoint ?? new JournalPoint(s.Time, curLat, curLon);
            header = new(Guid.NewGuid(), since, s.Time, null,
                Icao(plan?.Origin), Icao(plan?.Destination),
                aircraftLabel, plan?.Callsign ?? "", network, s.Sim.Display(),
                JournalState.InProgress, 0, (s.Time - since).TotalSeconds, 0, null, null, null)
            {
                PartialStart = partialAirStart,
                ChecklistsDone = debrief.CompletedLists,
                ChecklistsTotal = debrief.TotalLists,
                VerifiedItems = debrief.VerifiedItems,
                Mismatches = debrief.Mismatches,
                PilotItems = debrief.PilotItems,
                VoiceItems = debrief.VoiceItems,
                SkippedItems = debrief.SkippedItems,
                AllRequiredChecklistsCompleted = debrief.AllRequiredCompleted,
                CompletedChecklistNames = debrief.CompletedNames,
                SkippedChecklistNames = debrief.SkippedNames
            };
            parkedFinished = false;
            Mark(since, partialAirStart ? JournalMark.ObservedAirborne : JournalMark.Takeoff);
            if (!partialAirStart) timeline.AddRange(groundEvents.Where(e => since - e.Time <= TimeSpan.FromHours(2)));
            groundEvents.Clear();
            if (firstAirPoint is { } init) track.Add(init);
        }

        if (header is not null)
        {
            double elapsed = previous is null ? 0 : (s.Time - previous.Time).TotalSeconds;
            double prevLat = previous?.Read(Sig.Latitude, previous.Time) ?? 0;
            double prevLon = previous?.Read(Sig.Longitude, previous.Time) ?? 0;
            double leg = !breakTrack && !prevGround && !onGround && elapsed is > 0 and <= 10 &&
                ValidPoint(prevLat, prevLon) && ValidPoint(curLat, curLon)
                ? LandingAnalysis.DistanceNm(prevLat, prevLon, curLat, curLon) : 0;

            header = header with
            {
                LastSeen = s.Time,
                DistanceNm = header.DistanceNm + (leg is > 0 and < 5 ? leg : 0),
                AirSeconds = header.AirSeconds + (!breakTrack && !prevGround && elapsed is > 0 and <= 10 ? elapsed : 0),
                Network = network is "VATSIM" or "IVAO" || header.Network == "Offline" ? network : header.Network,
                Callsign = header.Callsign.Length == 0 ? plan?.Callsign ?? "" : header.Callsign,
                Departure = header.Departure.Length == 0 ? Icao(plan?.Origin) : header.Departure,
                ChecklistsDone = debrief.CompletedLists,
                ChecklistsTotal = debrief.TotalLists,
                VerifiedItems = debrief.VerifiedItems,
                Mismatches = debrief.Mismatches,
                PilotItems = debrief.PilotItems,
                VoiceItems = debrief.VoiceItems,
                SkippedItems = debrief.SkippedItems,
                AllRequiredChecklistsCompleted = debrief.AllRequiredCompleted,
                CompletedChecklistNames = debrief.CompletedNames,
                SkippedChecklistNames = debrief.SkippedNames
            };

            if (!header.PartialStart && s.Time - header.Started < TimeSpan.FromMinutes(2) &&
                track.FirstOrDefault() is { } depPt && AirportAt(depPt.Latitude, depPt.Longitude, s.LandingRunways) is { } depIcao)
                header = header with { Departure = depIcao };

            if (pendingReplay is { } cap && (s.Time - cap.Time).TotalSeconds >= 8)
            {
                landings[cap.Index] = landings[cap.Index] with { Replay = cap.Read() };
                pendingReplay = null;
            }

            if (!onGround && ValidPoint(curLat, curLon) && (track.Count == 0 || breakTrack || (s.Time - track[^1].Time).TotalSeconds >= trackInterval))
            {
                track.Add(new(s.Time, curLat, curLon, breakTrack));
                if (track.Count >= 16000)
                {
                    for (int i = track.Count - 2; i > 0; i -= 2)
                        if (!track[i].Break && !track[i + 1].Break) track.RemoveAt(i);
                    trackInterval *= 2;
                }
            }

            if (!prevGround && onGround && groundContact is null && groundSince is null)
            {
                groundSince = s.Time;
                groundContact = (s, s.Time);
            }
            if (s.LandingContact is not null && s.LandingContactStamp is { } native &&
                lastNativeContact != native && native >= header.Started)
            {
                lastNativeContact = native;
                if (groundSince is null)
                {
                    groundSince = native;
                    groundContact = (s, native);
                }
            }
            if (groundContact is { } pending)
            {
                if (s.LandingContact is not null && s.LandingContactStamp is { } stamp &&
                    (stamp - pending.Time).Duration() <= TimeSpan.FromSeconds(2))
                    pending.Sample = s;
                groundContact = pending;
                if ((s.Time - pending.Time).TotalSeconds >= 2)
                {
                    if (onGround || pending.Sample.LandingContact is not null)
                    {
                        var ldg = BuildLanding(pending.Sample, pending.Time, aircraftLabel);
                        landings.Add(ldg);
                        Mark(pending.Time, JournalMark.Touchdown);
                        string arr = ldg.Assessment?.Geometry?.Airport
                            ?? AirportAt(curLat, curLon, s.LandingRunways)
                            ?? Icao(plan?.Destination);
                        header = header with { Landed = ldg.Time, Arrival = arr };
                        if (pending.Sample is { LandingContact: not null, ReadLandingReplay: { } read })
                            pendingReplay = (landings.Count - 1, pending.Time, read);
                        var snap = BuildSnapshot();
                        writes.Add(snap);
                        LandingCompleted?.Invoke(snap);
                    }
                    groundContact = null;
                }
            }

            if (groundSince.HasValue && !onGround && (s.Time - (airborneSince ?? s.Time)).TotalSeconds >= 3)
            {
                groundSince = null;
                Mark(airborneSince!.Value, JournalMark.GoAround);
            }
            if (!onGround && phase != lastPhase)
            {
                if (phase is FlightPhase.Climb or FlightPhase.Takeoff && lastPhase is FlightPhase.Approach or FlightPhase.Landing && groundSince is null)
                    Mark(now, JournalMark.GoAround);
                if (phase is FlightPhase.Cruise or FlightPhase.Descent or FlightPhase.Approach)
                    Mark(now, phase switch { FlightPhase.Cruise => JournalMark.Cruise, FlightPhase.Descent => JournalMark.Descent, _ => JournalMark.Approach });
            }

            // Finalize the flight once landed and slowed/stopped or engines shut down at the stand
            bool enginesOff = (s.Read(Sig.Engine1, now) ?? 1) < 0.5 && (s.Read(Sig.Engine2, now) ?? 1) < 0.5;
            bool stoppedAfterLanding = landings.Count > 0 && onGround && gs < 2 &&
                ((s.Time - landings[^1].Time).TotalSeconds >= 45 || enginesOff || phase == FlightPhase.Parked);
            if (stoppedAfterLanding && !parkedFinished)
            {
                parkedFinished = true;
                if (pendingReplay is { } flushCap)
                {
                    landings[flushCap.Index] = landings[flushCap.Index] with { Replay = flushCap.Read() };
                    pendingReplay = null;
                }
                var done = Finish(landings[^1].Assessment?.Score is null || header.PartialStart ? JournalState.Incomplete : JournalState.Completed, debrief);
                writes.Add(done);
                LandingCompleted?.Invoke(done);
            }
            else if (header is not null && (lastCheckpoint is null || (now - lastCheckpoint.Value).TotalSeconds >= 10))
            {
                writes.Add(BuildSnapshot());
                lastCheckpoint = now;
            }
        }

        if (onGround) firstAirPoint = null;
        else if (firstAirPoint is null && ValidPoint(curLat, curLon)) firstAirPoint = new(s.Time, curLat, curLon);
        if (!onGround) breakTrack = false;
        lastPhase = phase;
        previous = s;
        return writes;
    }

    public JournalFlight? Checkpoint(ChecklistDebrief debrief)
    {
        if (header is null) return null;
        header = header with
        {
            ChecklistsDone = debrief.CompletedLists,
            ChecklistsTotal = debrief.TotalLists,
            VerifiedItems = debrief.VerifiedItems,
            Mismatches = debrief.Mismatches,
            PilotItems = debrief.PilotItems,
            VoiceItems = debrief.VoiceItems,
            SkippedItems = debrief.SkippedItems,
            AllRequiredChecklistsCompleted = debrief.AllRequiredCompleted,
            CompletedChecklistNames = debrief.CompletedNames,
            SkippedChecklistNames = debrief.SkippedNames
        };
        return BuildSnapshot();
    }

    public static JournalFlight Interrupted(JournalFlight flight) => flight with
    {
        Header = flight.Header with { State = JournalState.Interrupted },
        Timeline = [.. flight.Timeline, new(flight.Header.LastSeen, JournalMark.Interrupted)]
    };

    private JournalFlight Finish(JournalState state, ChecklistDebrief debrief)
    {
        header = header! with
        {
            State = state,
            ChecklistsDone = debrief.CompletedLists,
            ChecklistsTotal = debrief.TotalLists,
            VerifiedItems = debrief.VerifiedItems,
            Mismatches = debrief.Mismatches,
            PilotItems = debrief.PilotItems,
            VoiceItems = debrief.VoiceItems,
            SkippedItems = debrief.SkippedItems,
            AllRequiredChecklistsCompleted = debrief.AllRequiredCompleted,
            CompletedChecklistNames = debrief.CompletedNames,
            SkippedChecklistNames = debrief.SkippedNames
        };
        Mark(header.LastSeen, state == JournalState.Interrupted ? JournalMark.Interrupted : JournalMark.Finished);
        var result = BuildSnapshot();
        header = null; lastCheckpoint = null; track.Clear(); timeline.Clear(); landings.Clear();
        groundSince = null; groundContact = null; pendingReplay = null; breakTrack = false; trackInterval = 3;
        lastPhase = FlightPhase.Unknown; firstAirPoint = null; airborneSince = null; previous = null; parkedFinished = false;
        return result;
    }

    private JournalFlight BuildSnapshot()
    {
        var landing = landings.LastOrDefault();
        return new(header! with
        {
            LandingCount = landings.Count,
            Rate = landing?.Rate,
            PeakG = landing?.Assessment?.PeakG,
            Score = landing?.Assessment?.Score,
            Results = landings.Select(l => new JournalResult(l.Time, l.Rate, l.Assessment?.Score)).ToArray()
        }, track.ToArray(), [], timeline.OrderBy(e => e.Time).ToArray(), landings.ToArray());
    }

    private void Mark(DateTimeOffset time, JournalMark mark)
    {
        if (timeline.Count == 0 || timeline[^1].Kind != mark || mark == JournalMark.Touchdown)
            timeline.Add(new(time, mark));
    }

    private void ObserveGroundEvent(JournalEvent item)
    {
        if (header is not null) { Mark(item.Time, item.Kind); return; }
        if (groundEvents.Count >= 20) groundEvents.RemoveAt(0);
        groundEvents.Add(item);
    }

    private static JournalLanding BuildLanding(Snapshot sample, DateTimeOffset time, string aircraft)
    {
        var c = sample.LandingContact;
        var assessment = c is null ? null : LandingAnalysis.Assess(c, sample.LandingRunways, aircraft);
        double? fallbackVs = sample.Read(Sig.VerticalSpeed, sample.Time);
        double? fallbackIas = sample.Read(Sig.Ias, sample.Time);
        double? rate = c?.RateFpm ?? (fallbackVs is < 0 and >= -10000 ? fallbackVs : null);
        double? ias = c?.IasKt ?? (fallbackIas is > 0 and <= 450 ? fallbackIas : null);
        return new(time, rate, ias, c?.PitchDeg, c?.BankDeg, assessment, c is null ? null : sample.ReadLandingReplay?.Invoke());
    }

    private static string? AirportAt(double lat, double lon, IReadOnlyList<LandingRunway> runways)
    {
        if (!ValidPoint(lat, lon)) return null;
        var near = runways.Where(r => LandingAnalysis.DistanceNm(lat, lon, r.Latitude, r.Longitude) < r.LengthM / 3704.0 + 0.2)
            .Select(r => r.Airport).Distinct().Take(2).ToArray();
        return near.Length == 1 ? near[0] : null;
    }

    private static bool ValidPoint(double lat, double lon) => Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180 && (Math.Abs(lat) > 0.001 || Math.Abs(lon) > 0.001);
    private static string Icao(string? value) => value is { Length: 4 } && value.All(char.IsAsciiLetterOrDigit) ? value.ToUpperInvariant() : "";
}

/// <summary>
/// Atomic two-line .flight store compatible with PilotPing's %LOCALAPPDATA%\PilotPing\flights-v1 format,
/// including read-only import of existing PilotPing flight records without modifying PilotPing's folder.
/// </summary>
public sealed class FlightJournalStore
{
    private readonly string directory;
    private readonly object gate = new();
    private readonly Dictionary<Guid, JournalHeader> index = [];

    public FlightJournalStore(string root)
    {
        directory = Path.Combine(root, "flights-v1");
    }

    public JournalFlight? Initialize()
    {
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(directory);
                index.Clear();
                foreach (string path in Directory.EnumerateFiles(directory, "*.flight"))
                {
                    try
                    {
                        using var stream = File.OpenText(path);
                        if (JsonSerializer.Deserialize<JournalHeader>(stream.ReadLine() ?? "") is { } h)
                            index[h.Id] = h;
                    }
                    catch { }
                }
                var active = index.Values.Where(h => h.State == JournalState.InProgress).OrderByDescending(h => h.LastSeen).ToArray();
                foreach (var old in active.Skip(1))
                    if (ReadCore(old.Id) is { } flight) WriteCore(FlightJournalTracker.Interrupted(flight));
                return active.Length > 0 ? ReadCore(active[0].Id) : null;
            }
            catch { return null; }
        }
    }

    public IReadOnlyList<(JournalFlight Flight, Exception Error)> Save(IReadOnlyList<JournalFlight> writes)
    {
        if (writes.Count == 0) return [];
        lock (gate)
        {
            try { Directory.CreateDirectory(directory); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return writes.Select(f => (f, e)).ToArray();
            }
            List<(JournalFlight, Exception)> failures = [];
            foreach (var f in writes)
            {
                try { WriteCore(f); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
                {
                    failures.Add((f, e));
                }
            }
            return failures;
        }
    }

    public JournalHeader[] List()
    {
        lock (gate) return index.Values.ToArray();
    }

    public JournalFlight? Read(Guid id)
    {
        lock (gate) return ReadCore(id);
    }

    public bool Delete(Guid id)
    {
        lock (gate)
        {
            string path = PathFor(id);
            if (!File.Exists(path)) return false;
            try { File.Delete(path); index.Remove(id); return true; }
            catch { return false; }
        }
    }

    /// <summary>Counts completed .flight files in PilotPing's folder not yet imported (strictly read-only).</summary>
    public int CountPilotPingAvailable(string? customPilotPingFlightsDir = null)
    {
        string srcDir = customPilotPingFlightsDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PilotPing", "flights-v1");
        if (!Directory.Exists(srcDir)) return 0;
        lock (gate)
        {
            int count = 0;
            foreach (string file in Directory.EnumerateFiles(srcDir, "*.flight"))
            {
                string dest = Path.Combine(directory, Path.GetFileName(file));
                if (!File.Exists(dest)) count++;
            }
            return count;
        }
    }

    /// <summary>Imports .flight records from PilotPing's flights-v1 folder (strictly read-only on PilotPing).</summary>
    public int ImportFromPilotPing(string? customPilotPingFlightsDir = null)
    {
        string srcDir = customPilotPingFlightsDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PilotPing", "flights-v1");
        if (!Directory.Exists(srcDir)) return 0;

        int imported = 0;
        lock (gate)
        {
            Directory.CreateDirectory(directory);
            foreach (string file in Directory.EnumerateFiles(srcDir, "*.flight"))
            {
                try
                {
                    string name = Path.GetFileName(file);
                    string dest = Path.Combine(directory, name);
                    if (File.Exists(dest)) continue;
                    using var stream = File.OpenText(file);
                    string? first = stream.ReadLine();
                    string rest = stream.ReadToEnd();
                    var h = JsonSerializer.Deserialize<JournalHeader>(first ?? "");
                    var full = JsonSerializer.Deserialize<JournalFlight>(rest);
                    if (h is null || full is null || h.State == JournalState.InProgress) continue;
                    File.Copy(file, dest, overwrite: false);
                    index[h.Id] = h;
                    imported++;
                }
                catch { }
            }
        }
        return imported;
    }

    public void ExportCsv(string path, IEnumerable<JournalHeader> headers)
    {
        static string Csv(string s) => s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        static string Num(double? v) => v is { } n && double.IsFinite(n) ? n.ToString("0.##", CultureInfo.InvariantCulture) : "";
        var sb = new StringBuilder();
        sb.AppendLine("id,departure,arrival,start_utc,landing_utc,air_minutes,distance_nm,aircraft,callsign,network,status,vertical_speed_fpm,peak_g,score,checklists_done,checklists_total,mismatches");
        foreach (var h in headers)
        {
            string[] cols =
            [
                h.Id.ToString(), Csv(h.Departure), Csv(h.Arrival), h.Started.ToString("O"), h.Landed?.ToString("O") ?? "",
                Num(h.AirSeconds / 60.0), Num(h.DistanceNm), Csv(h.Aircraft), Csv(h.Callsign), Csv(h.Network),
                h.State.ToString(), Num(h.Rate), Num(h.PeakG), h.Score?.ToString(CultureInfo.InvariantCulture) ?? "",
                h.ChecklistsDone.ToString(CultureInfo.InvariantCulture), h.ChecklistsTotal.ToString(CultureInfo.InvariantCulture),
                h.Mismatches.ToString(CultureInfo.InvariantCulture)
            ];
            sb.AppendLine(string.Join(",", cols));
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private string PathFor(Guid id) => Path.Combine(directory, id.ToString("N") + ".flight");

    private JournalFlight? ReadCore(Guid id)
    {
        try
        {
            string path = PathFor(id);
            if (!File.Exists(path)) return null;
            using var stream = File.OpenText(path);
            stream.ReadLine();
            return JsonSerializer.Deserialize<JournalFlight>(stream.ReadToEnd());
        }
        catch { return null; }
    }

    private void WriteCore(JournalFlight flight)
    {
        string path = PathFor(flight.Header.Id);
        using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
        {
            writer.WriteLine(JsonSerializer.Serialize(flight.Header));
            writer.Write(JsonSerializer.Serialize(flight));
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }
        File.Move(path + ".tmp", path, overwrite: true);
        index[flight.Header.Id] = flight.Header;
    }
}
