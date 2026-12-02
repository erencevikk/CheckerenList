namespace CheckerenList.Core;

public enum FlowResult { NotAFlow, NotNow, Started, Queued }

/// <summary>User choices the session needs. The app stores them; tests use the defaults.</summary>
public sealed class SessionChoices
{
    /// <summary>aircraft key -> profile id picked by hand.</summary>
    public Dictionary<string, string> Aircraft { get; set; } = [];
    /// <summary>"profile|checklist" -> true: start by itself, false: ask first.</summary>
    public Dictionary<string, bool> AutoStart { get; set; } = [];
}

/// <summary>One pipeline for live and replayed telemetry: profile, flight phase, triggers and the checklist run.</summary>
public sealed class CopilotSession
{
    private readonly ISpeaker speaker;
    private readonly SignalMemory memory = new();
    private readonly SessionChoices choices;
    private DateTimeOffset askUntil, aircraftSince;
    private string settlingKey = "";
    /// <summary>Id of the pilot-only profile used for aircraft without their own checklist.</summary>
    public const string GenericProfileId = "generic-manual";
    /// <summary>True when the generic checklist was chosen because there is no profile for this aircraft.</summary>
    public bool UsingFallback { get; private set; }
    private string connectedSession = "", aircraftKey = "";
    private FlightPhase startedInPhase;
    private bool openedByHand;
    /// <summary>The flight was joined on a runway or on the ground with engines running: departure checklists are by hand.</summary>
    public bool StartedWithEnginesRunning { get; private set; }

    public Verifier Verifier { get; }
    public PhaseEngine Phase { get; } = new();
    public ChecklistScheduler Scheduler { get; }
    public CopilotEngine Engine { get; }
    public List<AircraftProfile> Profiles { get; set; } = [];
    public AircraftProfile? Profile { get; private set; }
    public ProfileMatch Match { get; private set; } = new(null, false, false, []);
    private readonly List<ChecklistDefinition> offers = [];
    private ChecklistDefinition? announcedOffer;
    /// <summary>Reported by a flow sentence while another checklist was being read: it starts right after.</summary>
    private readonly HashSet<ChecklistDefinition> cued = [];
    /// <summary>When the reader last became free; null while a checklist is open.</summary>
    private DateTimeOffset? idleSince;
    /// <summary>
    /// The least quiet time before a checklist that waited its turn is read by itself. The flow in front of it is
    /// usually done after the previous checklist, so reading it straight away comes before that flow.
    /// </summary>
    public const double QueuedGapSeconds = 20;
    /// <summary>The oldest checklist waiting for the pilot's yes.</summary>
    public ChecklistDefinition? Offer => offers.FirstOrDefault();
    public event Action<ChecklistDefinition>? Offered;
    public Snapshot Snapshot { get; private set; } = new();
    /// <summary>Last few phase events, for the screen and the log.</summary>
    public event Action<PhaseEvent>? PhaseEventRaised;
    public event Action? ProfileChanged;
    /// <summary>One line per decision (phase, checklist waiting, read, dropped), with the values it was made on.
    /// This is what a report of "it came at the wrong moment" is checked against.</summary>
    public event Action<string>? Trace;

    private void Note(string what, ChecklistDefinition? list = null)
    {
        if (Trace is null) return;
        var names = new[] { Sig.OnGround, Sig.GroundSpeed, Sig.ForwardSpeed, Sig.PushbackState, Sig.Engine1, Sig.Engine2, Sig.ParkBrake }
            .Concat(list?.Trigger?.When?.SignalNames() ?? []).Concat(list?.Trigger?.Requires?.SignalNames() ?? []).Distinct();
        var values = names.Select(n => Snapshot.Signals.TryGetValue(n, out var s)
            ? FormattableString.Invariant($"{n}={s.Value:0.##}") : n + "=?");
        Trace($"{what} | phase={Phase.Phase} | {string.Join(" ", values)}");
    }

    public CopilotSession(ISpeaker speaker, ITrustStore trust, SessionChoices choices)
    {
        this.speaker = speaker;
        this.choices = choices;
        Verifier = new Verifier(trust, memory);
        Scheduler = new ChecklistScheduler(Verifier);
        Engine = new CopilotEngine(speaker, Verifier);
    }

    public void Tick(Snapshot snapshot, DateTimeOffset now)
    {
        Snapshot = snapshot;
        memory.Observe(snapshot);
        if (!snapshot.Connected)
        {
            Engine.Tick(snapshot, now);
            return;
        }

        if (snapshot.Aircraft.Known)
        {
            string key = snapshot.Aircraft.Key(snapshot.Sim);
            // Identity arrives in parts (title first, path a moment later), so keep matching until it settles.
            Match = ProfileMatcher.Match(Profiles, snapshot.Sim, snapshot.Aircraft, choices.Aircraft);
            if (Match.Profile is not null)
            {
                UsingFallback = false;
                if (!ReferenceEquals(Match.Profile, Profile)) Use(Match.Profile);
            }
            else
            {
                if (key != aircraftKey && Profile is not null) { UsingFallback = false; Use(null); }
                if (key != settlingKey) { settlingKey = key; aircraftSince = now; }
                // No own profile: take the pilot-only one by itself. Waits a little, because the aircraft path
                // arrives after the title. Several equal matches are still the pilot's call.
                if (Profile is null && Match.Candidates.Count == 0 && now - aircraftSince >= TimeSpan.FromSeconds(6) &&
                    Profiles.FirstOrDefault(p => p.Id == GenericProfileId) is { } generic)
                {
                    UsingFallback = true;
                    Use(generic);
                }
            }
            aircraftKey = key;
        }

        if (snapshot.Session != connectedSession)
        {
            connectedSession = snapshot.Session;
            // Right after connecting or loading, ask instead of starting to read by itself.
            askUntil = now.AddSeconds(snapshot.Replay ? 0 : 10);
        }

        var events = ConsiderRemembered(snapshot, now) ? [] : Phase.Update(snapshot, now).ToList();
        foreach (var e in events)
        {
            PhaseEventRaised?.Invoke(e);
            Note($"phase {e.Kind} {e.From}->{e.To}");
            if (e.Kind == PhaseEventKind.Reset) ClearOffers();
            // Shutting down must not drop the parking or securing checklist that is waiting its turn.
            if (e.Kind == PhaseEventKind.NewLeg)
                foreach (var old in offers.Where(o => o.Trigger?.AfterChecklist.Length is null or 0).ToList()) Drop(old);
            if (e.Kind is PhaseEventKind.NewLeg or PhaseEventKind.Reset) StartedWithEnginesRunning = false;
            if (e is { Kind: PhaseEventKind.Changed, From: FlightPhase.Unknown, To: FlightPhase.EngineStart or FlightPhase.Taxi })
                StartedWithEnginesRunning = true;
            if (e is { Kind: PhaseEventKind.Changed, To: FlightPhase.Takeoff }) StartedWithEnginesRunning = false;
            if (e.Kind == PhaseEventKind.Reset) Engine.Stop("reset");
            if (e.Kind == PhaseEventKind.RunwayStart)
            {
                StartedWithEnginesRunning = true;
                // Whatever was queued or began by itself in the first seconds belongs to a departure that is behind.
                foreach (var old in offers.Where(BeforeTakeoff).ToList()) Drop(old);
                if (!openedByHand && Engine.Active && Engine.Checklist is { } reading && BeforeTakeoff(reading))
                    Engine.Stop("runway-start:" + reading.Id);
            }
        }

        if (remembered is { } flight && Phase.Phase != FlightPhase.Unknown)
        {
            remembered = null;
            if (events.Any(e => e is { Kind: PhaseEventKind.Changed or PhaseEventKind.MidAirStart, From: FlightPhase.Unknown }))
                Resume(flight, snapshot, now);
        }

        var update = Scheduler.Process(snapshot, Phase.Phase, events, now, Phase.TouchdownAt);
        foreach (var list in update.Withdrawn)
        {
            Drop(list);
            // On a go-around the approach checklist still open belongs to the approach just abandoned, and would
            // keep the next one from being read. It is armed again, so closing it loses nothing even if the
            // "go-around" was a false alarm. One the pilot opened by hand stays.
            if (list.Trigger?.RearmOnGoAround == true && !openedByHand && Engine.Active && ReferenceEquals(Engine.Checklist, list) &&
                events.Any(e => e.Kind is PhaseEventKind.GoAround or PhaseEventKind.TouchAndGo))
            {
                Note($"closed {list.Id} (go-around; it comes again)", list);
                Engine.Stop("rearmed:" + list.Id);
            }
        }
        foreach (var list in update.Expired)
        {
            Drop(list);
            // Too late to read it: stop what was offered or auto-started. What the pilot opened by hand stays.
            if (!openedByHand && ReferenceEquals(Engine.Checklist, list) && Engine.Active &&
                list.Trigger?.ExpiresOn.Contains(startedInPhase) == false)
                Engine.Stop("expired:" + list.Id);
        }
        foreach (var list in update.Ready)
        {
            if (ReferenceEquals(Engine.Checklist, list) && Engine.Active) continue;
            // With an earlier one still waiting, this one joins the queue behind it: nothing is thrown away.
            if (AutoStarts(list) && !Engine.Active && now >= askUntil && !EarlierWaiting(list))
            {
                Note($"read {list.Id} (its moment)", list);
                Start(list, byHand: false);
            }
            else
            {
                offers.Remove(list);
                offers.Add(list);
                Note($"waiting {list.Id}" + (AutoStarts(list) ? " (reads itself later)" : " (ready, pilot starts it)"), list);
                Offered?.Invoke(list);
            }
        }

        Engine.Tick(snapshot, now);
        if (Engine.State == RunState.Completed && Engine.Checklist is { } done) Scheduler.MarkCompleted(done.Id);
        if (Engine.Active || snapshot.Paused) idleSince = null;
        else idleSince ??= now;
        // A checklist that had to wait its turn is read by itself only if its moment still stands and, unless the
        // pilot reported its flow as done, after a quiet stretch at least as long as its own waiting time.
        // A "ready" the pilot has not taken up must not hold back the ones behind it that read themselves.
        if (!Engine.Active && snapshot.Usable(now) && now >= askUntil &&
            offers.FirstOrDefault(o => cued.Contains(o) || AutoStarts(o)) is { } queued)
        {
            bool reported = cued.Contains(queued);
            if (!reported && AutoStarts(queued) && !Scheduler.StillApplies(queued, snapshot, Phase.Phase, now))
            {
                Note($"dropped {queued.Id} (its moment passed while waiting)", queued);
                Drop(queued);
                Scheduler.Withdraw(queued.Id);
            }
            else if (reported || Overtaken(queued) ||
                     (idleSince is { } idle && (now - idle).TotalSeconds >= QuietNeeded(queued)))
            {
                Note($"read {queued.Id} " + (reported ? "(flow reported)" : "(waited its turn)"), queued);
                Start(queued, byHand: false);
                Engine.Tick(snapshot, now);
            }
        }
        // "Ready" is never read between another checklist's question and answer.
        if (!Engine.Active && !snapshot.Paused && Offer is { } waiting && !ReferenceEquals(waiting, announcedOffer))
        {
            announcedOffer = waiting;
            speaker.Say(CopilotEngine.Phrases.Ready(waiting));
        }
    }

    /// <summary>
    /// A moment the pilot made themselves (a switch moved, a touchdown count) has already waited long enough in the
    /// queue. One that only rests on a phase or a state says nothing about the flow, so it waits again.
    /// </summary>
    private static double QuietNeeded(ChecklistDefinition list) =>
        list.Trigger is { OnChange: false, AfterTouchdownSeconds: <= 0 } t ? Math.Max(QueuedGapSeconds, t.HoldSeconds) : 0;

    private int Order(ChecklistDefinition list) => Profile?.Checklists.IndexOf(list) ?? 0;

    /// <summary>An earlier checklist is still waiting to be read by itself.</summary>
    private bool EarlierWaiting(ChecklistDefinition list) =>
        offers.Any(o => !ReferenceEquals(o, list) && (cued.Contains(o) || AutoStarts(o)) && Order(o) < Order(list));

    /// <summary>
    /// A later checklist's moment has come too, so the flow in front of this one is over: it stops waiting and is
    /// read now, and the later one follows. It is never removed to make room.
    /// </summary>
    private bool Overtaken(ChecklistDefinition waiting) =>
        offers.Any(o => !ReferenceEquals(o, waiting) && (cued.Contains(o) || AutoStarts(o)) && Order(o) > Order(waiting));

    /// <summary>The pilot says what the flight phase really is.</summary>
    public bool SetPhase(FlightPhase phase)
    {
        if (!Snapshot.Connected || !Phase.SetByPilot(phase)) return false;
        Note($"phase set by the pilot: {phase}");
        return true;
    }

    /// <summary>"I am going around": for a go-around the app did not notice. Only from approach or landing.</summary>
    public bool GoAround() => Phase.Phase is FlightPhase.Approach or FlightPhase.Landing && SetPhase(FlightPhase.Climb);

    private FlightState? remembered;

    /// <summary>The flight saved before the app was closed or died. Looked at once, at the first reading.</summary>
    public void Remember(FlightState? saved)
    {
        remembered = saved;
        rememberedSince = null;
    }

    private DateTimeOffset? rememberedSince;
    /// <summary>The simulator names the aircraft in parts, a little after the first readings.</summary>
    private static readonly TimeSpan NameWait = TimeSpan.FromSeconds(15);

    /// <summary>What a restart would need; null unless this leg has flown.</summary>
    public FlightState? Capture()
    {
        if (Profile is null || !Snapshot.Connected || Phase.Phase == FlightPhase.Unknown || !(Phase.HasFlown || Scheduler.Arrived))
            return null;
        if (!Snapshot.Signals.TryGetValue(Sig.Latitude, out var lat) || !Snapshot.Signals.TryGetValue(Sig.Longitude, out var lon))
            return null;
        return new(Snapshot.Time, Profile.Id, Snapshot.Aircraft.Key(Snapshot.Sim), Snapshot.Sim.Id(), Snapshot.Replay,
            lat.Value, lon.Value, Phase.HasFlown, Scheduler.Arrived, Phase.TouchdownAt,
            [.. Scheduler.CompletedIds.Order()], Engine.Active ? Engine.Checklist!.Id : "",
            Snapshot.Signals.TryGetValue(Sig.Altitude, out var height) ? height.Value : 0);
    }

    /// <summary>Before the first phase is decided: keeps the saved flight only while it can be this one.</summary>
    /// <returns>True while the first phase should not be decided yet.</returns>
    private bool ConsiderRemembered(Snapshot snapshot, DateTimeOffset now)
    {
        if (remembered is not { } saved || Phase.Phase != FlightPhase.Unknown || !snapshot.Usable(now)) return false;
        // Deciding the phase before the saved aircraft is recognised would throw the saved flight away.
        rememberedSince ??= now;
        if (Profile?.Id != saved.Profile && now - rememberedSince < NameWait) return true;
        if (Profile is null) return false;
        if (snapshot.Read(Sig.OnGround, now) is not { } ground || snapshot.Read(Sig.Latitude, now) is not { } lat ||
            snapshot.Read(Sig.Longitude, now) is not { } lon) return false;
        var age = snapshot.Time - saved.Saved;
        double north = (lat - saved.Latitude) * 60, east = (lon - saved.Longitude) * 60 * Math.Cos(lat * Math.PI / 180);
        bool airborne = ground <= 0.5;
        // In the air the aircraft has moved on while the app was gone, but a flight loaded again for another try at
        // the same approach starts higher up: that must read its checklists again.
        double reach = FlightState.MaxDistanceNm + (airborne ? Math.Max(0, age.TotalSeconds) * 0.15 : 0);
        string? no = airborne && (!saved.HasFlown || age > FlightState.MaxAgeInAir ||
                !(snapshot.Read(Sig.Altitude, now) <= saved.Altitude + 500)) ? "in the air, and not a continuation"
            : saved.Profile != Profile.Id || saved.Aircraft != snapshot.Aircraft.Key(snapshot.Sim) || saved.Sim != snapshot.Sim.Id() ? "another aircraft"
            : saved.Replay != snapshot.Replay ? "example data and live data do not mix"
            : age < TimeSpan.FromSeconds(-5) || age > FlightState.MaxAge ? "too old"
            : !(Math.Sqrt(north * north + east * east) <= reach) ? "somewhere else"
            : null;
        if (no is not null)
        {
            Note("saved flight not used: " + no);
            remembered = null;
            Phase.ForgetArrival();
        }
        else if (saved.HasFlown && !airborne) Phase.ExpectArrival(saved.Touchdown);
        return false;
    }

    /// <summary>The first phase is known: put the saved arrival back, and queue what could no longer start by itself.</summary>
    private void Resume(FlightState saved, Snapshot snapshot, DateTimeOffset now)
    {
        if (snapshot.Read(Sig.OnGround, now) <= 0.5)
        {
            if (Profile is null) return;
            // Only what was finished comes back, so it is not read twice. Anything half read starts by itself again.
            Scheduler.Restore(false, saved.Completed);
            Note("saved flight picked up in the air");
            return;
        }
        bool taxiingIn = Phase.Phase == FlightPhase.AfterLanding;
        bool enginesOff = snapshot.Read(Sig.Engine1, now) < 0.5 && snapshot.Read(Sig.Engine2, now) < 0.5;
        // Engines running after the flight had already ended is the next departure.
        if (Profile is null || !(taxiingIn || enginesOff))
        {
            Note("saved flight not used: engines running after the flight had ended");
            return;
        }
        Scheduler.Restore(!taxiingIn, saved.Completed);
        int reached = saved.Completed.Select(id => Profile.Checklists.FindIndex(l => l.Id == id)).DefaultIfEmpty(-1).Max();
        for (int i = 0; i < Profile.Checklists.Count; i++)
        {
            var list = Profile.Checklists[i];
            if (list.Trigger is not { } trigger || saved.Completed.Contains(list.Id)) continue;
            bool halfRead = list.Id == saved.Open && trigger.Phases.Contains(Phase.Phase);
            // At the stand the roll-out is over, so "After landing" can no longer start by itself, and Parking
            // waits both for it and for a parking brake that is already set.
            bool missed = !taxiingIn && i > reached && (trigger.AfterTouchdownSeconds > 0 ||
                !trigger.AfterCompleted && Profile.Checklists.FirstOrDefault(l => l.Id == trigger.AfterChecklist)?.Trigger?.AfterTouchdownSeconds > 0);
            if (!halfRead && !missed) continue;
            Scheduler.MarkFired(list.Id);
            offers.Add(list);
            cued.Add(list);
            Note($"after restart: {list.Id} is read " + (halfRead ? "again (it was left unfinished)" : "now (not read before)"), list);
        }
        Note("saved flight picked up");
    }

    public bool AutoStarts(ChecklistDefinition list) =>
        choices.AutoStart.TryGetValue(Profile?.Id + "|" + list.Id, out bool value) ? value : list.Trigger?.AutoStart == true;

    /// <param name="byHand">Picked from the list by the pilot, in whatever phase.</param>
    public void Start(ChecklistDefinition list, bool byHand = true)
    {
        if (byHand) Note($"read {list.Id} (opened by the pilot)", list);
        openedByHand = byHand;
        offers.Remove(list);
        startedInPhase = Phase.Phase;
        cued.Remove(list);
        idleSince = null;
        Scheduler.MarkOpened(list.Id);
        Engine.Start(list);
    }

    /// <summary>The checklists a flow sentence (or the flow key) can report at this moment, in flight order.</summary>
    public IEnumerable<ChecklistDefinition> FlowsNow => Profile?.Checklists.Where(FlowValid) ?? [];

    private bool FlowValid(ChecklistDefinition list) =>
        list.Trigger is { FlowPhrases.Count: > 0 } t && t.FlowPhases.Contains(Phase.Phase) && !t.ExpiresOn.Contains(Phase.Phase) &&
        (!t.FlowAfterFlight || Phase.Phase != FlightPhase.Parked || Scheduler.Arrived) &&
        // "After start" cannot be reported while an engine is visibly not running.
        (t.Requires is null || Verifier.EvaluateReading(Profile!, t.Requires, Snapshot, Snapshot.Time) != CheckState.NotMet) &&
        // "After landing" cannot be reported before the wheels have touched.
        (t.AfterTouchdownSeconds <= 0 || Phase.TouchdownAt is not null) &&
        !Scheduler.Done(list.Id) && !cued.Contains(list);

    /// <summary>
    /// The pilot reports that the flow before a checklist is done. Unlike naming a checklist this never
    /// interrupts, repeats or restarts one: it starts now if nothing is being read, otherwise right after.
    /// </summary>
    public FlowResult Flow(ChecklistDefinition list)
    {
        if (!FlowValid(list)) return FlowResult.NotNow;
        Note($"flow reported for {list.Id}", list);
        if (!Engine.Active)
        {
            Start(list, byHand: false);
            return FlowResult.Started;
        }
        Scheduler.MarkFired(list.Id);
        offers.Remove(list);
        // Two reports during one checklist are read in the order they were given.
        offers.Insert(offers.TakeWhile(cued.Contains).Count(), list);
        cued.Add(list);
        return FlowResult.Queued;
    }

    public FlowResult FlowByVoice(string utterance)
    {
        var meant = VoiceCommands.ParseFlow(utterance, Profile).ToList();
        if (meant.Count == 0) return FlowResult.NotAFlow;
        return meant.FirstOrDefault(FlowValid) is { } list ? Flow(list) : FlowResult.NotNow;
    }

    /// <summary>The flow key, for pilots without a microphone: the first checklist whose moment can be reported.</summary>
    public FlowResult FlowNext() => FlowsNow.FirstOrDefault() is { } list ? Flow(list) : FlowResult.NotNow;

    /// <summary>
    /// Reads the open (or last) checklist again from its first item, after a long interruption or when the place
    /// was lost. Only ever on the pilot's own request.
    /// </summary>
    public bool Restart()
    {
        if (Engine.Checklist is not { } list) return false;
        Start(list);
        return true;
    }

    public void AcceptOffer()
    {
        if (Offer is not { } list) return;
        Note($"read {list.Id} (offer accepted)", list);
        Start(list, byHand: false);
    }
    private static bool BeforeTakeoff(ChecklistDefinition list) =>
        list.Trigger is { Phases.Count: > 0, AfterFlightOnly: false } t && t.Phases.All(p => p <= FlightPhase.Taxi);

    public void DismissOffer() { if (Offer is { } list) Drop(list); }
    private void Drop(ChecklistDefinition list) { offers.Remove(list); cued.Remove(list); }
    public void ClearOffers() { offers.Clear(); cued.Clear(); announcedOffer = null; }

    /// <summary>The pilot picked a profile; remembered for this aircraft.</summary>
    public void Choose(AircraftProfile profile)
    {
        if (Snapshot.Aircraft.Known) choices.Aircraft[Snapshot.Aircraft.Key(Snapshot.Sim)] = profile.Id;
        UsingFallback = false;
        Use(profile);
    }

    private void Use(AircraftProfile? profile)
    {
        if (ReferenceEquals(profile, Profile)) return;
        Profile = profile;
        memory.Reset();
        if (Snapshot.Connected) memory.Observe(new Snapshot { Time = Snapshot.Time, Session = Snapshot.Session });
        ClearOffers();
        Engine.SetProfile(profile);
        Scheduler.SetProfile(profile);
        ProfileChanged?.Invoke();
    }

    /// <summary>
    /// Starts the checklist the pilot named, in any phase and over whatever is running. Naming the one that is
    /// already open only repeats its current item, so no progress is lost.
    /// </summary>
    public bool StartByName(string utterance)
    {
        if (VoiceCommands.ParseChecklist(utterance, Profile) is not { } list) return false;
        if (ReferenceEquals(Engine.Checklist, list) && Engine.Active) Engine.Repeat();
        else Start(list);
        return true;
    }

    /// <summary>One entry point for voice, keys and buttons.</summary>
    public void Command(VoiceCommandKind command, bool byVoice, DateTimeOffset now, string said = "")
    {
        switch (command)
        {
            case VoiceCommandKind.Confirm:
                if (Engine.Active) Engine.Confirm(byVoice, now, said);
                break;
            case VoiceCommandKind.Repeat: Engine.Repeat(); break;
            case VoiceCommandKind.Hold: Engine.Hold(); break;
            case VoiceCommandKind.Resume:
                if (Engine.State == RunState.Holding) Engine.Resume();
                else if (!Engine.Active) AcceptOffer();
                break;
            case VoiceCommandKind.Undo: Engine.Undo(now); break;
            case VoiceCommandKind.Skip: Engine.Skip(now); break;
            case VoiceCommandKind.Start: AcceptOffer(); break;
            case VoiceCommandKind.Restart: Restart(); break;
        }
    }
}
