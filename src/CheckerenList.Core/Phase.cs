namespace CheckerenList.Core;

public enum FlightPhase { Unknown, Parked, Pushback, EngineStart, Taxi, Takeoff, Climb, Cruise, Descent, Approach, Landing, AfterLanding }

public enum PhaseEventKind { Changed, MidAirStart, GoAround, TouchAndGo, RejectedTakeoff, NewLeg, Reset, RunwayStart }

public readonly record struct PhaseEvent(PhaseEventKind Kind, FlightPhase From, FlightPhase To);

/// <summary>
/// Flight phase from several signals. A new phase must hold for a while before it is accepted, durations are
/// measured on telemetry time and nothing advances while paused, slewing or without data.
/// </summary>
public sealed class PhaseEngine
{
    public FlightPhase Phase { get; private set; } = FlightPhase.Unknown;
    /// <summary>True once the aircraft has been airborne in the current leg.</summary>
    public bool HasFlown { get; private set; }
    /// <summary>When the wheels last touched the ground after flying; cleared when airborne again or parked.</summary>
    public DateTimeOffset? TouchdownAt { get; private set; }

    private FlightPhase candidate = FlightPhase.Unknown;
    private DateTimeOffset candidateSince;
    private DateTimeOffset? lastSample, airSince, firstSeen;
    private string session = "", aircraft = "", flight = "";
    private double? lastLat, lastLon;
    private bool lastOnGround;
    private double maxAltitude = double.MinValue;
    /// <summary>Highest AGL reached in this leg; keeps the first shallow sink after take-off from looking like an approach.</summary>
    private double maxAgl = double.MinValue;
    /// <summary>The lowest altitude of the approach being flown: a gentle go-around shows as height gained from it.</summary>
    private double approachLow = double.MaxValue;
    /// <summary>A restarted app was told that this aircraft has just flown.</summary>
    private bool expectArrival;
    private DateTimeOffset? expectedTouchdown;

    /// <summary>
    /// For the first reading on the ground only: with engines running this is the taxi in, not the taxi out.
    /// With the engines off the usual "parked" applies.
    /// </summary>
    public void ExpectArrival(DateTimeOffset? touchdown)
    {
        expectArrival = true;
        expectedTouchdown = touchdown;
    }

    public void ForgetArrival() => expectArrival = false;

    internal void StartNewLeg(bool enginesRunning)
    {
        HasFlown = false;
        TouchdownAt = null;
        expectArrival = false;
        expectedTouchdown = null;
        candidate = FlightPhase.Unknown;
        approachLow = double.MaxValue;
        maxAltitude = double.MinValue;
        maxAgl = double.MinValue;
        if (Phase == FlightPhase.AfterLanding)
            Phase = enginesRunning ? FlightPhase.EngineStart : FlightPhase.Parked;
    }
    /// <summary>While set: the flight has only just been joined on the ground and may turn out to be on a runway.
    /// The engines say nothing about that: an add-on may start them some seconds after loading.</summary>
    private DateTimeOffset? runwayLookUntil;
    /// <summary>Add-ons such as Fenix may take 20-30 s after loading before the runway signal (and the real engines) arrive.</summary>
    private const double RunwayLookSeconds = 45;
    private readonly Queue<(DateTimeOffset Time, double Speed)> speeds = new();
    private readonly List<PhaseEvent> events = [];

    public void Reset()
    {
        Phase = FlightPhase.Unknown;
        HasFlown = false;
        TouchdownAt = null;
        ResetTimers();
        runwayLookUntil = null;
        lastSample = null;
        lastLat = lastLon = null;
        session = aircraft = flight = "";
        maxAltitude = double.MinValue;
        maxAgl = double.MinValue;
    }

    private void ResetTimers()
    {
        firstSeen = null;
        candidate = FlightPhase.Unknown;
        airSince = null;
        speeds.Clear();
    }

    private readonly List<PhaseEvent> forced = [];

    /// <summary>
    /// The pilot corrects a phase that was detected wrongly (or reports a go-around). It has the same effects as a
    /// detected change; detection carries on from there. Not possible before the first phase is known.
    /// </summary>
    public bool SetByPilot(FlightPhase to)
    {
        if (Phase == FlightPhase.Unknown || to == FlightPhase.Unknown || to == Phase) return false;
        if (to is FlightPhase.Climb or FlightPhase.Cruise or FlightPhase.Descent or FlightPhase.Approach or FlightPhase.Landing)
        {
            HasFlown = true;
            TouchdownAt = null;
        }
        if (to == FlightPhase.AfterLanding)
        {
            HasFlown = true;
            TouchdownAt ??= lastSample;
        }
        events.Clear();
        Enter(to);
        forced.AddRange(events);
        events.Clear();
        approachLow = double.MaxValue;
        return true;
    }

    public IReadOnlyList<PhaseEvent> Update(Snapshot s, DateTimeOffset now)
    {
        events.Clear();
        events.AddRange(forced);
        forced.Clear();
        if (!s.Usable(now)) { ResetTimers(); return events; }
        if (lastSample == s.Time) return events;
        if (s.Read(Sig.OnGround, now) is not { } ground || s.Read(Sig.GroundSpeed, now) is not { } gs)
        {
            ResetTimers();
            return events;
        }

        bool onGround = ground > 0.5;
        double agl = s.Read(Sig.Agl, now) ?? double.NaN;
        double vs = s.Read(Sig.VerticalSpeed, now) ?? 0;
        bool gap = lastSample is { } previous && (s.Time - previous > TimeSpan.FromSeconds(10) || s.Time < previous);
        bool reloaded = flight.Length > 0 && s.Flight != flight;
        bool newSession = session.Length > 0 && s.Session != session;
        double? lat = s.Read(Sig.Latitude, now), lon = s.Read(Sig.Longitude, now);
        double? moved = lat is { } a && lon is { } b && lastLat is { } c && lastLon is { } d ? DistanceNm(c, d, a, b) : null;
        bool teleported = moved is { } far && lastSample is { } at && far > 2 + (s.Time - at).TotalSeconds * 0.5;
        string airframe = s.Aircraft.Key(s.Sim);
        // A reconnect gives a new session id. The same aircraft, close by and still on the same side of
        // the ground/air line, is the same flight: keep the leg and the checklist progress.
        bool resumed = newSession && !reloaded && airframe == aircraft && moved is <= 5 && lastOnGround == onGround;
        if (resumed) { newSession = false; ResetTimers(); }
        session = s.Session;
        flight = s.Flight;
        aircraft = airframe;
        lastOnGround = onGround;
        lastSample = s.Time;
        lastLat = lat;
        lastLon = lon;
        if (gap) ResetTimers();
        if (newSession || reloaded || teleported)
        {
            var old = Phase;
            Phase = FlightPhase.Unknown;
            HasFlown = false;
            TouchdownAt = null;
            maxAltitude = double.MinValue;
            maxAgl = double.MinValue;
            runwayLookUntil = null;
            ResetTimers();
            events.Add(new(PhaseEventKind.Reset, old, FlightPhase.Unknown));
        }

        bool airPhase = Phase is FlightPhase.Climb or FlightPhase.Cruise or FlightPhase.Descent or FlightPhase.Approach;
        // After a long data gap the old phase may no longer describe the aircraft.
        if (gap && airPhase && onGround && gs < 40) Enter(FlightPhase.AfterLanding);

        bool engines = (s.Read(Sig.Engine1, now) ?? 0) > 0.5 || (s.Read(Sig.Engine2, now) ?? 0) > 0.5;
        // Both must be readable: one unread engine is not a stopped engine.
        bool enginesKnown = s.Read(Sig.Engine1, now) is not null && s.Read(Sig.Engine2, now) is not null;
        bool parkBrake = (s.Read(Sig.ParkBrake, now) ?? 0) > 0.5;

        if (Phase == FlightPhase.Unknown)
        {
            // The engine values arrive a moment after the first packet; "not yet read" is not "off".
            firstSeen ??= s.Time;
            if (onGround && !enginesKnown && s.Time - firstSeen < TimeSpan.FromSeconds(10)) return events;
            Initialise(s, onGround, gs, vs, agl, engines, parkBrake);
            LookForRunwayStart(s, onGround, gs, now);
            return events;
        }
        LookForRunwayStart(s, onGround, gs, now);

        speeds.Enqueue((s.Time, gs));
        while (speeds.Count > 0 && s.Time - speeds.Peek().Time > TimeSpan.FromSeconds(4)) speeds.Dequeue();
        bool accelerating = speeds.Count > 1 && gs - speeds.Peek().Speed > 3;

        if (!onGround) airSince ??= s.Time;
        else airSince = null;
        // A short bounce or a single odd sample must not count as flight.
        bool airborne = !onGround && airSince is { } since && (s.Time - since).TotalSeconds >= 3 && gs > 30 &&
                        !(agl <= 20);
        if (onGround && HasFlown) TouchdownAt ??= s.Time;
        if (airborne)
        {
            TouchdownAt = null;
            HasFlown = true;
            if (s.Read(Sig.Altitude, now) is { } altitude) maxAltitude = Math.Max(maxAltitude, altitude);
            if (!double.IsNaN(agl)) maxAgl = Math.Max(maxAgl, agl);
        }

        if (Phase is not (FlightPhase.Approach or FlightPhase.Landing)) approachLow = double.MaxValue;
        else if (s.Read(Sig.Altitude, now) is { } low) approachLow = Math.Min(approachLow, low);

        var (next, hold) = Next(s, onGround, airborne, gs, vs, agl, engines, enginesKnown, parkBrake, accelerating);
        if (next == Phase) { candidate = FlightPhase.Unknown; return events; }
        if (next != candidate) { candidate = next; candidateSince = s.Time; }
        if ((s.Time - candidateSince).TotalSeconds >= hold) Enter(next);
        return events;
    }

    private (FlightPhase, double) Next(Snapshot s, bool onGround, bool airborne, double gs, double vs, double agl,
        bool engines, bool enginesKnown, bool parkBrake, bool accelerating)
    {
        var same = (Phase, 0d);
        bool pushbackActive = PushbackActive(s);
        double? forward = Forward(s, gs);
        // Add-on pushback tools may leave PUSHBACK STATE alone; rolling backwards gives them away. A tool may also
        // leave it set: an aircraft that is visibly rolling forwards is not being pushed back.
        bool pushed = (pushbackActive && gs > 0.5 && !(forward > 0.5)) || forward < -0.8 && gs > 0.8;
        bool gearDown = (s.Read(Sig.GearHandle) ?? 0) > 0.5;
        bool flapsOut = (s.Read(Sig.FlapsHandle) ?? 0) > 0.01;

        if (onGround)
        {
            switch (Phase)
            {
                case FlightPhase.Parked:
                case FlightPhase.Pushback:
                case FlightPhase.EngineStart:
                    if (pushed) return (FlightPhase.Pushback, 2);
                    if (gs > 40 && engines && accelerating) return (FlightPhase.Takeoff, 2);
                    if (Phase == FlightPhase.Pushback)
                    {
                        if (!pushbackActive && gs < 0.8) return (engines ? FlightPhase.EngineStart : FlightPhase.Parked, 4);
                        // A push ends with a stop (the tug is disconnected). Speed alone, which has no direction,
                        // must not turn a brisk push into a taxi. Without a stop it takes a lasting roll forwards
                        // (a tug straightening the aircraft is brief) or, with no direction, more than a tug's speed.
                        if (!pushbackActive && engines)
                        {
                            if (forward is { } ahead)
                            {
                                if (ahead >= 3) return (FlightPhase.Taxi, 20);
                            }
                            else if (gs > 12) return (FlightPhase.Taxi, 10);
                        }
                        return same;
                    }
                    // Without a pushback signal, slow movement before any engine runs is a tow.
                    if (enginesKnown && !engines && gs is > 1 and < 10) return (FlightPhase.Pushback, 4);
                    if (engines && gs >= 4 && !parkBrake && !(forward < 2)) return (FlightPhase.Taxi, 5);
                    if (engines && gs < 1 && Phase == FlightPhase.Parked) return (FlightPhase.EngineStart, 5);
                    if (enginesKnown && !engines && gs < 0.5 && Phase == FlightPhase.EngineStart) return (FlightPhase.Parked, 10);
                    return same;
                case FlightPhase.Taxi:
                    // Holding short or lining up stays in Taxi; only a take-off roll or shutting down leaves it.
                    if (gs > 40 && accelerating) return (FlightPhase.Takeoff, 2);
                    // Taken for taxi too early (a push that went unnoticed at first): go back.
                    if (!HasFlown && pushed) return (FlightPhase.Pushback, 4);
                    if (enginesKnown && !engines && gs < 0.5) return (FlightPhase.Parked, HasFlown && !parkBrake ? 30 : 10);
                    return same;
                case FlightPhase.Takeoff:
                    if (!HasFlown && gs < 30) return (FlightPhase.Taxi, 4); // rejected take-off
                    if (HasFlown && gs < 30) return (FlightPhase.AfterLanding, 5);
                    return same;
                case FlightPhase.Climb:
                case FlightPhase.Cruise:
                case FlightPhase.Descent:
                case FlightPhase.Approach:
                    return HasFlown ? (FlightPhase.Landing, 1) : same;
                case FlightPhase.Landing:
                    if (gs > 60 && accelerating) return (FlightPhase.Takeoff, 4); // touch-and-go
                    if (gs < 30) return (FlightPhase.AfterLanding, 6);
                    return same;
                case FlightPhase.AfterLanding:
                    if (gs > 40 && accelerating) return (FlightPhase.Takeoff, 3);
                    // Ending a flown leg is stricter: it re-arms every checklist.
                    if (enginesKnown && !engines && gs < 0.5) return (FlightPhase.Parked, parkBrake ? 10 : 30);
                    return same;
            }
            return same;
        }

        if (!airborne) return same;
        bool lowAndDown = !double.IsNaN(agl) && agl < 3000;
        double? alt = s.Read(Sig.Altitude);
        bool nearTop = alt is not { } h1 || h1 >= maxAltitude - 500;
        bool wellBelowTop = alt is not { } h2 || h2 <= maxAltitude - 1500;
        switch (Phase)
        {
            case FlightPhase.Parked:
            case FlightPhase.Pushback:
            case FlightPhase.EngineStart:
            case FlightPhase.Taxi:
            case FlightPhase.AfterLanding:
                return (FlightPhase.Takeoff, 0);
            case FlightPhase.Takeoff:
                if (agl > 1500 && vs > 100) return (FlightPhase.Climb, 4);
                if (agl > 800 && Math.Abs(vs) < 300 && !flapsOut) return (FlightPhase.Climb, 20);
                return same;
            case FlightPhase.Climb:
                // Only after a real climb: a shallow sink just after take-off with gear/flaps still out is not an approach.
                if (lowAndDown && vs < -300 && (gearDown || flapsOut) && maxAgl >= 3000) return (FlightPhase.Approach, 8);
                if (vs < -500) return (FlightPhase.Descent, wellBelowTop ? 30 : 90);
                if (Math.Abs(vs) < 300 && agl > 3000 && nearTop) return (FlightPhase.Cruise, 120);
                return same;
            case FlightPhase.Cruise:
                if (vs < -500) return (FlightPhase.Descent, wellBelowTop ? 30 : 90);
                if (vs > 500) return (FlightPhase.Climb, 30);
                if (lowAndDown && (gearDown || flapsOut)) return (FlightPhase.Approach, 10);
                return same;
            case FlightPhase.Descent:
                if (lowAndDown && (gearDown || flapsOut || vs < -300)) return (FlightPhase.Approach, 10);
                if (vs > 500) return (FlightPhase.Climb, 45);
                if (Math.Abs(vs) < 250 && agl > 10000 && nearTop) return (FlightPhase.Cruise, 180);
                return same;
            case FlightPhase.Approach:
                if (vs > 700 && agl < 4000 && !gearDown) return (FlightPhase.Climb, 5);   // go-around, gear retracted
                if (vs > 1000 && agl < 5000) return (FlightPhase.Climb, 10);              // go-around
                // Gentle (one engine, or levelled by ATC): a real climb away from the lowest point reached.
                if (vs > 300 && alt - approachLow >= 500) return (FlightPhase.Climb, 10);
                if (agl < 400 && vs < -100 && gearDown) return (FlightPhase.Landing, 3);
                return same;
            case FlightPhase.Landing:
                if (vs > 500 && agl > 150) return (FlightPhase.Climb, 4);                 // go-around or touch-and-go
                return same;
        }
        return same;
    }

    private void Initialise(Snapshot s, bool onGround, double gs, double vs, double agl, bool engines, bool parkBrake)
    {
        if (!onGround)
        {
            // Wait for the same confirmation as for lift-off: loading screens can report a short airborne sample.
            airSince ??= s.Time;
            if ((s.Time - airSince.Value).TotalSeconds < 3 || gs <= 30 || double.IsNaN(agl)) return;
            HasFlown = true;
            var phase = vs > 300 ? FlightPhase.Climb
                : agl < 3000 ? FlightPhase.Approach
                : vs < -300 ? FlightPhase.Descent : FlightPhase.Cruise;
            Phase = phase;
            events.Add(new(PhaseEventKind.MidAirStart, FlightPhase.Unknown, phase));
            return;
        }
        airSince = null;
        // A fast ground roll at start can be either a take-off or a landing: wait until it is clear.
        if (gs > 40) return;
        if (expectArrival && engines)
        {
            expectArrival = false;
            HasFlown = true;
            // Not seen by anyone if the app died before touching down: count from now.
            TouchdownAt = expectedTouchdown ?? s.Time;
            Phase = FlightPhase.AfterLanding;
            events.Add(new(PhaseEventKind.Changed, FlightPhase.Unknown, Phase));
            return;
        }
        expectArrival = false;
        runwayLookUntil = s.Time.AddSeconds(RunwayLookSeconds);
        double? ahead = Forward(s, gs);
        var start = (PushbackActive(s) && gs > 0.5 && !(ahead > 0.5)) || ahead < -0.8 && gs > 0.8 ? FlightPhase.Pushback
            : gs >= 3 && engines ? FlightPhase.Taxi
            : !engines ? FlightPhase.Parked
            : parkBrake ? FlightPhase.EngineStart : FlightPhase.Taxi;
        Phase = start;
        events.Add(new(PhaseEventKind.Changed, FlightPhase.Unknown, start));
    }

    /// <summary>First seen standing on a runway: the departure is already behind, whatever the engines say.</summary>
    private void LookForRunwayStart(Snapshot s, bool onGround, double gs, DateTimeOffset now)
    {
        if (runwayLookUntil is not { } until || Phase == FlightPhase.Unknown) return;
        if (!onGround || HasFlown || gs > 1 || s.Time > until || Phase == FlightPhase.Takeoff) { runwayLookUntil = null; return; }
        if ((s.Read(Sig.OnRunway, now) ?? 0) <= 0.5) return;
        runwayLookUntil = null;
        events.Add(new(PhaseEventKind.RunwayStart, Phase, Phase));
    }

    private static bool PushbackActive(Snapshot s) => s.Read(Sig.PushbackState) is { } push && push < 2.5;

    /// <summary>Speed along the nose, or null. A reading that stays at zero while the aircraft is plainly moving is
    /// not being driven: believed, it would keep a taxiing aircraft from ever counting as taxiing.</summary>
    private static double? Forward(Snapshot s, double gs) =>
        s.Read(Sig.ForwardSpeed) is { } v && !(gs > 3 && Math.Abs(v) < 0.5) ? v : null;

    private void Enter(FlightPhase next)
    {
        var old = Phase;
        Phase = next;
        candidate = FlightPhase.Unknown;
        // A new take-off (also touch-and-go) starts its own climb profile.
        if (next == FlightPhase.Takeoff && old != FlightPhase.Takeoff) maxAgl = double.MinValue;
        if (old is FlightPhase.Approach or FlightPhase.Landing && next == FlightPhase.Climb)
            events.Add(new(PhaseEventKind.GoAround, old, next));
        if (old is FlightPhase.Landing or FlightPhase.AfterLanding && next == FlightPhase.Takeoff && HasFlown)
            events.Add(new(PhaseEventKind.TouchAndGo, old, next));
        if (old == FlightPhase.Takeoff && next == FlightPhase.Taxi)
            events.Add(new(PhaseEventKind.RejectedTakeoff, old, next));
        events.Add(new(PhaseEventKind.Changed, old, next));
        if (next == FlightPhase.Parked && HasFlown)
        {
            HasFlown = false;
            TouchdownAt = null;
            events.Add(new(PhaseEventKind.NewLeg, old, next));
        }
    }

    internal static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        double north = (lat2 - lat1) * 60;
        double longitudeDelta = Math.IEEERemainder(lon2 - lon1, 360);
        double east = longitudeDelta * 60 * Math.Cos((lat1 + lat2) * Math.PI / 360);
        return Math.Sqrt(north * north + east * east);
    }
}
