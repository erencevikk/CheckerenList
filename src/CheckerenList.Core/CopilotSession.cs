using System.Text.Json;
using System.Text.Json.Serialization;

namespace CheckerenList.Core;

public enum FlowResult { NotAFlow, NotNow, Started, Queued }

/// <summary>User choices the session needs. The app stores them; tests use the defaults.</summary>
public sealed class SessionChoices
{
    [JsonExtensionData] public Dictionary<string, JsonElement> Extra { get; set; } = [];
    /// <summary>aircraft key -> profile id picked by hand.</summary>
    public Dictionary<string, string> Aircraft { get; set; } = [];
    /// <summary>"profile|checklist" -> true: start by itself, false: ask first.</summary>
    public Dictionary<string, bool> AutoStart { get; set; } = [];
    public Dictionary<string, List<TimingPreset>> TimingPresets { get; set; } = [];
    public Dictionary<string, string> ActiveTimingPreset { get; set; } = [];
}

/// <summary>One pipeline for live and replayed telemetry: profile, flight phase, triggers and the checklist run.</summary>
public sealed class CopilotSession
{
    private readonly ISpeaker speaker;
    private readonly SignalMemory memory = new();
    private readonly Dictionary<Condition, CheckState> triggerReadings = [];
    private readonly SessionChoices choices;
    private TimingPreset? customTiming;
    private string? defaultTiming;
    private readonly Dictionary<AircraftProfile, string> originalTiming = [];
    private DateTimeOffset askUntil, aircraftSince;
    private string settlingKey = "";
    /// <summary>Id of the pilot-only profile used for aircraft without their own checklist.</summary>
    public const string GenericProfileId = "generic-manual";
    /// <summary>True when the generic checklist was chosen because there is no profile for this aircraft.</summary>
    public bool UsingFallback { get; private set; }
    private string connectedSession = "", aircraftKey = "";
    private FlightPhase startedInPhase;
    private bool openedByHand;
    private bool openedFromCard;
    /// <summary>The flight was joined on a runway or on the ground with engines running: departure checklists are by hand.</summary>
    public bool StartedWithEnginesRunning { get; private set; }

    public Verifier Verifier { get; }
    public PhaseEngine Phase { get; } = new();
    public ChecklistScheduler Scheduler { get; }
    public CopilotEngine Engine { get; }
    public bool ObserveAutomaticTiming { get; private set; }

    public void SetObserveAutomaticTiming(bool enabled)
    {
        if (ObserveAutomaticTiming == enabled) return;
        ObserveAutomaticTiming = enabled;
        ResetPendingTiming();
        Note(enabled ? "shadow enabled" : "shadow disabled");
    }
    public List<AircraftProfile> Profiles { get; set; } = [];
    public AircraftProfile? Profile { get; private set; }
    public ProfileMatch Match { get; private set; } = new(null, false, false, []);
    private readonly List<ChecklistDefinition> offers = [];
    private readonly HashSet<ChecklistDefinition> reminders = [];
    private ChecklistDefinition? announcedOffer;
    private Task<SpeechPlayback>? readyPlayback;
    private bool closingCut;
    /// <summary>Reported by a flow sentence while another checklist was being read: it starts right after.</summary>
    private enum CueSource { Manual, VoiceFlow, VoiceTiming, VoiceName }
    private readonly Dictionary<ChecklistDefinition, CueSource> cued = [];
    /// <summary>When the reader last became free; null while a checklist is open.</summary>
    private DateTimeOffset? idleSince;
    /// <summary>
    /// The least quiet time before a checklist that waited its turn is read by itself. The flow in front of it is
    /// usually done after the previous checklist, so reading it straight away comes before that flow.
    /// </summary>
    public const double QueuedGapSeconds = 20;
    /// <summary>The oldest checklist waiting for the pilot's yes.</summary>
    public ChecklistDefinition? Offer => offers.FirstOrDefault();
    public ChecklistDefinition? UpcomingAutomaticChecklist
    {
        get
        {
            var phase = Phase.Phase;
            if (ObserveAutomaticTiming || !Snapshot.Connected || Snapshot.Paused || Profile is null || phase == FlightPhase.Unknown) return null;
            var lists = Profile.Checklists;
            for (int i = lists.Count - 1; i >= 0; i--)
                if (ReferenceEquals(lists[i], Engine.Checklist) || Scheduler.CompletedIds.Contains(lists[i].Id))
                    return lists.Skip(i + 1).FirstOrDefault(list => AutoStarts(list) && !Scheduler.Done(list.Id) &&
                        Scheduler.State(list.Id) != OfferState.Passed &&
                        list.Trigger is { } trigger && trigger.Phases.Contains(phase) && !trigger.ExpiresOn.Contains(phase) &&
                        (!trigger.AfterFlightOnly || Scheduler.Arrived));
            return null;
        }
    }
    public IReadOnlyList<ChecklistDefinition> PendingOffers => offers;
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

    private static string ReadingDetails(IEnumerable<string> signals, Snapshot snapshot) =>
        string.Join(" ", signals.Distinct().Select(name => snapshot.Signals.TryGetValue(name, out var sample)
            ? FormattableString.Invariant($"{name}={sample.Value:R} raw={sample.RawValue ?? sample.Value:R} sample={sample.Updated:O}")
            : $"{name}=?"));

    private void TraceTriggerReadings(DateTimeOffset now)
    {
        if (Trace is null || Profile is not { } profile) return;
        foreach (var list in profile.Checklists)
        {
            if (list.Trigger is not { } trigger) continue;
            foreach (var (label, condition) in new[] { ("when", trigger.When), ("requires", Scheduler.EffectiveRequires(trigger)) })
            {
                if (condition is null) continue;
                var state = trigger.CustomTiming ? Verifier.Evaluate(profile, condition, Snapshot, now).State
                    : Verifier.EvaluateReading(profile, condition, Snapshot, now);
                if (triggerReadings.TryGetValue(condition, out var previous) && previous == state) continue;
                triggerReadings[condition] = state;
                Trace($"trigger {list.Id}/{label}: {state} | {ReadingDetails(condition.SignalNames(), Snapshot)}");
            }
        }
    }

    public CopilotSession(ISpeaker speaker, ITrustStore trust, SessionChoices choices)
    {
        this.speaker = speaker;
        this.choices = choices;
        Verifier = new Verifier(trust, memory);
        Scheduler = new ChecklistScheduler(Verifier);
        Engine = new CopilotEngine(speaker, Verifier);
        Engine.Changed += () =>
        {
            if (Engine.Active) return;
            HeldByAtc = false;
            suppressAtcHold = false;
        };
        Engine.NegativeIssued += (item, named, snapshot) =>
        {
            if (Trace is null) return;
            var conditions = new[] { item.Verify, item.Guard, named?.When };
            if (named is null) conditions = [.. conditions, .. item.Options.Select(o => o.When)];
            Trace($"Negative {Engine.Checklist?.Id}/{item.Id} | {ReadingDetails(conditions.OfType<Condition>().SelectMany(c => c.SignalNames()), snapshot)}");
        };
        Engine.CompletionUndone += checklistId =>
        {
            Scheduler.RevokeCompletion(checklistId);
            foreach (var offer in offers.Where(o => Scheduler.DependsOnCompletion(o, checklistId) &&
                         !Scheduler.Done(o.Id)).ToList())
            {
                if (ReferenceEquals(announcedOffer, offer)) announcedOffer = null;
                Drop(offer);
            }
        };
    }

    public void Tick(Snapshot snapshot, DateTimeOffset now)
    {
        Snapshot = snapshot;
        Engine.Observe(snapshot, now);
        memory.Observe(snapshot, now);
        if (!snapshot.Connected)
        {
            triggerReadings.Clear();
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
            triggerReadings.Clear();
            connectedSession = snapshot.Session;
            // Right after connecting or loading, ask instead of starting to read by itself.
            askUntil = now.AddSeconds(snapshot.Replay ? 0 : 10);
        }

        var events = !ObserveAutomaticTiming && ConsiderRemembered(snapshot, now) ? [] : Phase.Update(snapshot, now).ToList();
        foreach (var e in events)
        {
            PhaseEventRaised?.Invoke(e);
            Note($"phase {e.Kind} {e.From}->{e.To}");
            if (e.Kind == PhaseEventKind.Reset) ClearOffers();
            // Shutting down must not drop the parking or securing checklist that is waiting its turn.
            if (e.Kind == PhaseEventKind.NewLeg)
                foreach (var old in offers.Where(o => o.Trigger?.AfterChecklist.Length is null or 0).ToList()) Drop(old);
            if (e.Kind is PhaseEventKind.NewLeg or PhaseEventKind.Reset)
            {
                StartedWithEnginesRunning = false;
                Engine.ResetDepartureReadback();
            }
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
            if (!ObserveAutomaticTiming && events.Any(e => e is { Kind: PhaseEventKind.Changed or PhaseEventKind.MidAirStart, From: FlightPhase.Unknown }))
                Resume(flight, snapshot, now);
        }

        TraceTriggerReadings(now);
        var update = Scheduler.Process(snapshot, Phase.Phase, events, now, Phase.TouchdownAt);
        foreach (var list in update.Withdrawn)
        {
            if (cued.GetValueOrDefault(list) != CueSource.VoiceName) Drop(list);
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
            if (cued.GetValueOrDefault(list) != CueSource.VoiceName) Drop(list);
            // Too late to read it: stop what was offered or auto-started. What the pilot opened by hand stays.
            if (!openedByHand && ReferenceEquals(Engine.Checklist, list) && Engine.Active &&
                list.Trigger?.ExpiresOn.Contains(startedInPhase) == false)
                Engine.Stop("expired:" + list.Id);
        }
        foreach (var list in update.Reminders)
        {
            if (offers.Contains(list)) continue;
            if (ObserveAutomaticTiming)
            {
                Note($"shadow would offer {list.Id} (reminder)", list);
                continue;
            }
            reminders.Add(list);
            offers.Add(list);
            Note($"waiting {list.Id} (ready, pilot starts it)", list);
            Offered?.Invoke(list);
        }
        bool shadowStartLogged = false;
        foreach (var list in update.Ready)
        {
            reminders.Remove(list);
            if (cued.ContainsKey(list) || (ReferenceEquals(Engine.Checklist, list) && Engine.Active)) continue;
            if (ObserveAutomaticTiming)
            {
                bool wouldRead = !shadowStartLogged && !RadioBusy && AutoStarts(list) && !Engine.Active &&
                    now >= askUntil && !EarlierWaiting(list);
                Note($"shadow would {(wouldRead ? "start" : "offer")} {list.Id}", list);
                shadowStartLogged |= wouldRead;
                continue;
            }
            // With an earlier one still waiting, this one joins the queue behind it: nothing is thrown away.
            if (!RadioBusy && AutoStarts(list) && !Engine.Active && now >= askUntil && !EarlierWaiting(list))
            {
                Note($"read {list.Id} (its moment)", list);
                Start(list, byHand: false);
            }
            else
            {
                offers.Remove(list);
                offers.Add(list);
                Note($"waiting {list.Id}" + (AutoStarts(list)
                    ? $" (reads itself later) [{WhyWaiting(now)}]" : " (ready, pilot starts it)"), list);
                Offered?.Invoke(list);
            }
        }

        Engine.Tick(snapshot, now);
        if (Engine.State == RunState.Completed && Engine.Checklist is { } done) Scheduler.MarkCompleted(done.Id);
        // ATC talking holds the start back at that moment (below) but does not restart the quiet stretch: on a busy
        // frequency it would never be over.
        if (RadioPttHeld || Engine.Active || snapshot.Paused) idleSince = null;
        else idleSince ??= now;
        if (Engine.Active) closingCut = false;
        else if (closingCut && !RadioBusy && !snapshot.Paused)
        {
            closingCut = false;
            Note("checklist complete cut by the radio; said again");
            Engine.SayClosingAgain();
        }
        // A checklist that had to wait its turn is read by itself only if its moment still stands and, unless the
        // pilot reported its flow as done, after a quiet stretch at least as long as its own waiting time.
        // A "ready" the pilot has not taken up must not hold back the ones behind it that read themselves.
        if (!RadioPttHeld && !Engine.Active && snapshot.Usable(now) && now >= askUntil &&
            offers.FirstOrDefault(list => ShouldAutoReadOffer(list) && (!AtcTalking || IsVoiceCue(list)) &&
                (cued.GetValueOrDefault(list) == CueSource.VoiceName ||
                    list.Trigger?.WaitForRunwayExit != true || snapshot.Read(Sig.OnRunway, now) != 1)) is { } queued)
        {
            bool reported = cued.TryGetValue(queued, out var source);
            if ((source == CueSource.VoiceTiming && (RuleFor(queued) is not { } rule || !VoiceAllowed(queued, rule, now))) ||
                (!reported && AutoStarts(queued) && !Scheduler.StillApplies(queued, snapshot, Phase.Phase, now)))
            {
                Note($"dropped {queued.Id} (its moment passed while waiting)", queued);
                Drop(queued);
                Scheduler.Withdraw(queued.Id);
            }
            else if (reported || Overtaken(queued) ||
                     (idleSince is { } idle && (now - idle).TotalSeconds >= QuietNeeded(queued)))
            {
                Note($"read {queued.Id} " + (reported ? "(flow reported)" : "(waited its turn)"), queued);
                Start(queued, byHand: source == CueSource.VoiceName, byVoice: IsVoiceCue(queued));
                Engine.Tick(snapshot, now);
            }
        }
        // "Ready" is never read between another checklist's question and answer.
        if (!ObserveAutomaticTiming && !RadioBusy && !Engine.Active && !snapshot.Paused && Offer is { } waiting && !ReferenceEquals(waiting, announcedOffer))
        {
            announcedOffer = waiting;
            readyPlayback = speaker.SayTracked(CopilotEngine.Phrases.Ready(waiting));
        }
    }

    /// <summary>
    /// A moment the pilot made themselves (a switch moved, a touchdown count) has already waited long enough in the
    /// queue. One that only rests on a phase or a state says nothing about the flow, so it waits again.
    /// </summary>
    private static double QuietNeeded(ChecklistDefinition list) =>
        list.Trigger is { OnChange: false, AfterTouchdownSeconds: <= 0 } t ? Math.Max(QueuedGapSeconds, t.HoldSeconds) : 0;

    private int Order(ChecklistDefinition list) => Profile?.Checklists.IndexOf(list) ?? 0;

    private bool ShouldAutoReadOffer(ChecklistDefinition list) =>
        !reminders.Contains(list) && (cued.ContainsKey(list) || AutoStarts(list));

    private bool IsVoiceCue(ChecklistDefinition list) => cued.GetValueOrDefault(list) != CueSource.Manual;

    /// <summary>An earlier checklist is still waiting to be read by itself.</summary>
    private bool EarlierWaiting(ChecklistDefinition list) =>
        offers.Any(o => !ReferenceEquals(o, list) && ShouldAutoReadOffer(o) && Order(o) < Order(list));

    /// <summary>
    /// A later checklist's moment has come too, so the flow in front of this one is over: it stops waiting and is
    /// read now, and the later one follows. It is never removed to make room.
    /// </summary>
    private bool Overtaken(ChecklistDefinition waiting) =>
        offers.Any(o => !ReferenceEquals(o, waiting) && ShouldAutoReadOffer(o) && Order(o) > Order(waiting));

    /// <summary>The pilot says what the flight phase really is.</summary>
    public bool SetPhase(FlightPhase phase)
    {
        if (!Snapshot.Connected || !Phase.SetByPilot(phase)) return false;
        Note($"phase set by the pilot: {phase}");
        return true;
    }

    /// <summary>"I am going around": for a go-around the app did not notice. Only from approach or landing.</summary>
    public bool GoAround() => Phase.Phase is FlightPhase.Approach or FlightPhase.Landing && SetPhase(FlightPhase.Climb);

    /// <summary>True when the aircraft is on the ground at low speed so a new turnaround leg can be started safely.</summary>
    public bool CanStartNewLeg =>
        Profile is not null &&
        Phase.Phase is FlightPhase.Unknown or FlightPhase.Parked or FlightPhase.EngineStart or FlightPhase.Pushback or FlightPhase.Taxi or FlightPhase.AfterLanding &&
        ((Snapshot.Read(Sig.OnGround) ?? 1) > 0.5) &&
        ((Snapshot.Read(Sig.GroundSpeed) ?? 0) < 5);

    /// <summary>Starts a fresh turnaround leg on the ground: clears post-flight offers and re-arms departure checklists.</summary>
    public bool StartNewLeg(bool preserveSeenOff = false, string? autoReason = null)
    {
        if (RadioPttHeld || !CanStartNewLeg) return false;
        Engine.Clear();
        ClearOffers();
        triggerReadings.Clear();
        StartedWithEnginesRunning = false;
        openedByHand = false;
        openedFromCard = false;
        remembered = null;
        idleSince = null;
        bool engines = ((Snapshot.Read(Sig.Engine1) ?? 0) > 0.5) || ((Snapshot.Read(Sig.Engine2) ?? 0) > 0.5);
        Phase.StartNewLeg(engines);
        Scheduler.Reset(preserveSeenOff);
        Note(autoReason is { Length: > 0 } ? $"turnaround: auto new leg ({autoReason})" : "turnaround: new leg started by pilot");
        return true;
    }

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
    // An ordinary open list is still subject to normal timing on restart. Mark explicit
    // completion undo in the existing Open field so older saved flights keep their behavior.
    private const string UndoOpenPrefix = "\u001fundo:";

    /// <summary>What a restart would need; null unless this leg has flown.</summary>
    public FlightState? Capture()
    {
        if (ObserveAutomaticTiming || Profile is null || !Snapshot.Connected || Phase.Phase == FlightPhase.Unknown || !(Phase.HasFlown || Scheduler.Arrived))
            return null;
        if (!Snapshot.Signals.TryGetValue(Sig.Latitude, out var lat) || !Snapshot.Signals.TryGetValue(Sig.Longitude, out var lon))
            return null;
        string open = Engine.Active ? (Engine.ReopenedCompletion ? UndoOpenPrefix : "") + Engine.Checklist!.Id : "";
        return new(Snapshot.Time, Profile.Id, Snapshot.Aircraft.Key(Snapshot.Sim), Snapshot.Sim.Id(), Snapshot.Replay,
            lat.Value, lon.Value, Phase.HasFlown, Scheduler.Arrived, Phase.TouchdownAt,
            [.. Scheduler.CompletedIds.Order()], open,
            Snapshot.Signals.TryGetValue(Sig.Altitude, out var height) ? height.Value : 0)
        {
            CardOpened = Engine.Active && openedFromCard
        };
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
        double distance = PhaseEngine.DistanceNm(saved.Latitude, saved.Longitude, lat, lon);
        bool airborne = ground <= 0.5;
        // In the air the aircraft has moved on while the app was gone, but a flight loaded again for another try at
        // the same approach starts higher up: that must read its checklists again.
        double reach = FlightState.MaxDistanceNm + (airborne ? Math.Max(0, age.TotalSeconds) * 0.15 : 0);
        string? no = airborne && (!saved.HasFlown || age > FlightState.MaxAgeInAir ||
                !(snapshot.Read(Sig.Altitude, now) <= saved.Altitude + 500)) ? "in the air, and not a continuation"
            : saved.Profile != Profile.Id || saved.Aircraft != snapshot.Aircraft.Key(snapshot.Sim) || saved.Sim != snapshot.Sim.Id() ? "another aircraft"
            : saved.Replay != snapshot.Replay ? "example data and live data do not mix"
            : age < TimeSpan.FromSeconds(-5) || age > FlightState.MaxAge ? "too old"
            : !(distance <= reach) ? "somewhere else"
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
            ResumeExplicit(saved);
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
        ResumeExplicit(saved);
        int reached = saved.Completed.Select(id => Profile.Checklists.FindIndex(l => l.Id == id)).DefaultIfEmpty(-1).Max();
        for (int i = 0; i < Profile.Checklists.Count; i++)
        {
            var list = Profile.Checklists[i];
            if (list.Trigger is not { } trigger || RuleFor(list) is { HasTelemetry: false } || saved.Completed.Contains(list.Id) ||
                (Engine.Active && ReferenceEquals(Engine.Checklist, list))) continue;
            bool halfRead = list.Id == saved.Open && trigger.Phases.Contains(Phase.Phase);
            // At the stand the roll-out is over, so "After landing" can no longer start by itself, and Parking
            // waits both for it and for a parking brake that is already set.
            bool missed = !taxiingIn && i > reached && (trigger.AfterTouchdownSeconds > 0 ||
                !trigger.AfterCompleted && Profile.Checklists.FirstOrDefault(l => l.Id == trigger.AfterChecklist)?.Trigger?.AfterTouchdownSeconds > 0);
            if (!halfRead && !missed) continue;
            Scheduler.MarkFired(list.Id);
            offers.Add(list);
            cued[list] = CueSource.Manual;
            Note($"after restart: {list.Id} is read " + (halfRead ? "again (it was left unfinished)" : "now (not read before)"), list);
        }
        Note("saved flight picked up");
    }

    private void ResumeExplicit(FlightState saved)
    {
        if (saved.Open?.StartsWith(UndoOpenPrefix, StringComparison.Ordinal) == true &&
            Profile?.Checklists.FirstOrDefault(l => l.Id == saved.Open[UndoOpenPrefix.Length..]) is { } list)
        {
            Start(list);
            Engine.ReopenedCompletion = true;
        }
        else if (saved.CardOpened && Profile?.Checklists.FirstOrDefault(l => l.Id == saved.Open) is { } cardList)
            StartFromCard(cardList);
    }

    public bool AutoStarts(ChecklistDefinition list) =>
        RuleFor(list) is { } rule ? rule.Start is ChecklistStart.Automatic or ChecklistStart.VoiceOrAutomatic :
        choices.AutoStart.TryGetValue(Profile?.Id + "|" + list.Id, out bool value) ? value : list.Trigger?.AutoStart == true;

    private ChecklistTimingRule? RuleFor(ChecklistDefinition list) => customTiming?.Rules.GetValueOrDefault(list.Id);

    public TimingPreset? ActiveTiming => customTiming;

    private void ApplyTiming(AircraftProfile profile)
    {
        customTiming = null;
        originalTiming.TryAdd(profile, profile.Timing);
        profile.UseTiming(defaultTiming ?? originalTiming[profile]);
        if (!choices.ActiveTimingPreset.TryGetValue(profile.Id, out var name) ||
            choices.TimingPresets.GetValueOrDefault(profile.Id)?.FirstOrDefault(p => p?.Name == name) is not { } preset ||
            CustomTiming.Validate(profile, preset).Count > 0) return;
        profile.UseTiming(preset.BaseTiming);
        customTiming = preset;
        foreach (var list in profile.Checklists)
            if (RuleFor(list) is { } rule) list.Trigger = rule.ToTrigger(list.Trigger);
    }

    public void SetTiming(string timing)
    {
        defaultTiming = timing;
        string before = Profile?.Timing ?? "";
        foreach (var profile in Profiles) profile.UseTiming(timing);
        var old = customTiming;
        if (Profile is { } current) ApplyTiming(current);
        if (old is null && customTiming is null && before == (Profile?.Timing ?? "")) return;
        ResetPendingTiming();
    }

    public void RefreshTiming()
    {
        if (Profile is { } profile) ApplyTiming(profile);
        ResetPendingTiming();
    }

    public bool SingleEngineTaxi
    {
        get => Scheduler.SingleEngineTaxi;
        set => SetSingleEngineTaxi(value);
    }

    public void SetSingleEngineTaxi(bool enabled)
    {
        if (Scheduler.SingleEngineTaxi == enabled) return;
        Scheduler.SingleEngineTaxi = enabled;
        ResetPendingTiming();
    }

    private void ResetPendingTiming()
    {
        triggerReadings.Clear();
        ClearOffers();
        Scheduler.TimingChanged();
    }

    public bool RadioPttHeld { get; private set; }
    public bool AtcAudioActive { get; private set; }
    public bool HeldByAtc { get; private set; }
    private bool resumeAfterAtc;
    private bool suppressAtcHold;
    public bool AtcHoldSuppressed => suppressAtcHold && Engine.Active;
    private bool? atcHeard;
    /// <summary>
    /// ATC is talking now. <see cref="AtcAudioActive"/> also covers the longer wait for the pilot's reply, which only
    /// an open checklist has to sit out.
    /// </summary>
    private bool AtcTalking => AtcAudioActive && (atcHeard ?? true);
    private bool RadioBusy => RadioPttHeld || AtcTalking;

    private string WhyWaiting(DateTimeOffset now) =>
        RadioPttHeld ? "radio PTT" : AtcTalking ? "ATC talking" : Engine.Active ? "checklist open"
        : now < askUntil ? "aircraft just connected" : "an earlier one is waiting";

    /// <summary>Stops the copilot for a radio call and remembers the short lines that have to be said again.</summary>
    private void SilenceForRadio()
    {
        if (readyPlayback is { IsCompleted: false })
        {
            readyPlayback = null;
            announcedOffer = null;
            Note("ready cut by the radio; it is said again");
        }
        if (Engine.ClosingPlaying) closingCut = true;
        speaker.Stop();
    }

    /// <summary>Set before <see cref="SetAtcAudio"/> on every tick.</summary>
    public void SetAtcTalking(bool talking, bool autoResume = true)
    {
        bool startedAgain = talking && atcHeard == false;
        atcHeard = talking;
        // A checklist read in a gap of the reply window is held like any other when ATC speaks again.
        if (startedAgain && AtcAudioActive) HoldForAtc(autoResume);
    }

    private void HoldForAtc(bool autoResume)
    {
        if (AtcHoldSuppressed)
        {
            HeldByAtc = false;
            return;
        }
        if (Engine.State == RunState.Running)
        {
            Engine.Hold();
            HeldByAtc = !RadioPttHeld;
            resumeAfterAtc = autoResume;
            Note("held by incoming ATC audio");
        }
        else SilenceForRadio();
    }

    public void SetRadioPtt(bool held)
    {
        if (RadioPttHeld == held) return;
        RadioPttHeld = held;
        if (!held) return;
        // Transmitting on the radio expects a reply from ATC, so any prior ATC auto-resume is cancelled in favour of manual resume.
        HeldByAtc = false;
        if (Engine.State == RunState.Running) Engine.Hold();
        else SilenceForRadio();
    }

    public void PressChecklistPtt()
    {
        if (RadioPttHeld || !Engine.Active || (Engine.State == RunState.Holding && !HeldByAtc)) return;
        suppressAtcHold = true;
        if (!HeldByAtc) return;
        HeldByAtc = false;
        Note("continued by checklist push-to-talk");
        Engine.Resume(announce: false);
    }

    public void SetAtcAudio(bool active, bool autoResume = true)
    {
        if (AtcAudioActive == active) return;
        AtcAudioActive = active;
        if (active)
        {
            HoldForAtc(autoResume);
            return;
        }
        if (autoResume && resumeAfterAtc && HeldByAtc && !RadioPttHeld && Engine.State == RunState.Holding)
        {
            HeldByAtc = false;
            Note("resumed after incoming ATC audio");
            Engine.Resume();
        }
    }

    /// <param name="byHand">Picked from the list by the pilot, in whatever phase.</param>
    public void Start(ChecklistDefinition list, bool byHand = true, bool byVoice = false)
    {
        if (RadioPttHeld) return;
        HeldByAtc = false;
        suppressAtcHold = byVoice;
        if (byHand) Note($"read {list.Id} (opened by the pilot)", list);
        openedByHand = byHand;
        openedFromCard = false;
        Drop(list);
        startedInPhase = Phase.Phase;
        idleSince = null;
        Scheduler.MarkOpened(list.Id);
        Engine.Start(list);
    }

    public bool CanStartFromCard(ChecklistDefinition list) =>
        !RadioPttHeld && Profile?.Checklists.Contains(list) == true &&
        !Scheduler.CompletedIds.Contains(list.Id) &&
        !(Engine.Active && ReferenceEquals(Engine.Checklist, list));

    public bool StartFromCard(ChecklistDefinition list, Func<ChecklistDefinition, bool>? confirmSwitch = null)
    {
        if (!CanStartFromCard(list)) return false;
        if (Engine.Active && Engine.Checklist is { } current)
        {
            if (confirmSwitch?.Invoke(current) != true || !CanStartFromCard(list)) return false;
            if (Engine.Active && !ReferenceEquals(Engine.Checklist, current)) return false;
        }
        Start(list);
        openedFromCard = true;
        return true;
    }

    /// <summary>The checklists a flow sentence (or the flow key) can report at this moment, in flight order.</summary>
    public IEnumerable<ChecklistDefinition> FlowsNow => Profile?.Checklists.Where(FlowValid) ?? [];

    private bool FlowValid(ChecklistDefinition list) =>
        RuleFor(list) is null or { UsesBaseFlow: true } &&
        list.Trigger is { FlowPhrases.Count: > 0 } t && t.FlowPhases.Contains(Phase.Phase) && !t.ExpiresOn.Contains(Phase.Phase) &&
        Scheduler.TimingOrderSatisfied(list) &&
        (!t.FlowAfterFlight || Phase.Phase != FlightPhase.Parked || Scheduler.Arrived) &&
        // "After start" cannot be reported while an engine is visibly not running.
        (Scheduler.EffectiveRequires(t) is not { } req || Verifier.EvaluateReading(Profile!, req, Snapshot, Snapshot.Time) != CheckState.NotMet) &&
        // "After landing" cannot be reported before the wheels have touched.
        (t.WaitForRunwayExit ? Scheduler.ArrivalGate(t, Snapshot, Snapshot.Time, Phase.TouchdownAt) ==
            ChecklistScheduler.TriggerStatus.Eligible : t.AfterTouchdownSeconds <= 0 || Phase.TouchdownAt is not null) &&
        !Scheduler.Done(list.Id) && !cued.ContainsKey(list);

    /// <summary>
    /// The pilot reports that the flow before a checklist is done. Unlike naming a checklist this never
    /// interrupts, repeats or restarts one: it starts now if nothing is being read, otherwise right after.
    /// </summary>
    public FlowResult Flow(ChecklistDefinition list, bool byVoice = false)
    {
        if (RadioPttHeld || !FlowValid(list)) return FlowResult.NotNow;
        Note($"flow reported for {list.Id}", list);
        if (!Engine.Active)
        {
            Start(list, byHand: false, byVoice: byVoice);
            return FlowResult.Started;
        }
        return QueueCue(list, byVoice ? CueSource.VoiceFlow : CueSource.Manual);
    }

    private FlowResult QueueCue(ChecklistDefinition list, CueSource source)
    {
        Scheduler.MarkFired(list.Id);
        offers.Remove(list);
        reminders.Remove(list);
        // Two reports during one checklist are read in the order they were given.
        offers.Insert(offers.TakeWhile(cued.ContainsKey).Count(), list);
        cued[list] = source;
        return FlowResult.Queued;
    }

    public FlowResult FlowByVoice(string utterance)
    {
        var meant = VoiceCommands.ParseFlow(utterance, Profile).ToList();
        if (meant.Count == 0) return FlowResult.NotAFlow;
        if (meant.FirstOrDefault(FlowValid) is not { } list) return FlowResult.NotNow;
        return Flow(list, byVoice: true);
    }

    public IEnumerable<string> TimingVoicePhrases =>
        customTiming?.Rules.Values.Where(rule => rule.HasVoice && !string.IsNullOrWhiteSpace(rule.VoicePhrase))
            .Select(rule => VoiceCommands.Normalize(rule.VoicePhrase)) ?? [];

    public ChecklistDefinition? TimingVoiceTarget(string utterance)
    {
        if (Profile is null || customTiming is null) return null;
        var named = VoiceCommands.ParseChecklist(utterance, Profile);
        if (named is not null && Engine.Active && ReferenceEquals(Engine.Checklist, named)) return null;
        if (named is not null && RuleFor(named) is { HasVoice: true } namedRule &&
            string.IsNullOrWhiteSpace(namedRule.VoicePhrase)) return named;
        string phrase = VoiceCommands.Normalize(utterance);
        return phrase.Length == 0 ? null : Profile.Checklists.FirstOrDefault(list =>
            RuleFor(list) is { HasVoice: true } rule && VoiceCommands.Normalize(rule.VoicePhrase) == phrase);
    }

    private bool VoiceAllowed(ChecklistDefinition list, ChecklistTimingRule rule, DateTimeOffset now) =>
        rule.HasVoice && list.Trigger is { } trigger && Snapshot.Usable(now) && !rule.ExpiresOn.Contains(Phase.Phase) &&
        (!rule.VoiceInPhase || rule.Phases.Contains(Phase.Phase)) &&
        (!trigger.AfterFlightOnly || Scheduler.Arrived) && Scheduler.PrerequisiteSatisfied(trigger) &&
        Scheduler.ArrivalGate(trigger, Snapshot, now, Phase.TouchdownAt) == ChecklistScheduler.TriggerStatus.Eligible &&
        Scheduler.TimingOrderSatisfied(list) && !Scheduler.Done(list.Id);

    public FlowResult TimingByVoice(ChecklistDefinition list, DateTimeOffset now)
    {
        if (RadioPttHeld || Profile?.Checklists.Contains(list) != true || RuleFor(list) is not { } rule || !VoiceAllowed(list, rule, now)) return FlowResult.NotNow;
        if (cued.GetValueOrDefault(list) == CueSource.VoiceTiming) return FlowResult.Queued;
        Note($"voice command for {list.Id}", list);
        if (!Engine.Active && !EarlierWaiting(list))
        {
            Start(list, byHand: false, byVoice: true);
            return FlowResult.Started;
        }
        return QueueCue(list, CueSource.VoiceTiming);
    }

    /// <summary>The flow key, for pilots without a microphone: the first checklist whose moment can be reported.</summary>
    public FlowResult FlowNext() => FlowsNow.FirstOrDefault() is { } list ? Flow(list) : FlowResult.NotNow;

    /// <summary>
    /// Reads the open (or last) checklist again from its first item, after a long interruption or when the place
    /// was lost. Only ever on the pilot's own request.
    /// </summary>
    public bool Restart(bool byVoice = false)
    {
        if (Engine.Checklist is not { } list) return false;
        Start(list, byVoice: byVoice);
        return true;
    }

    public void AcceptOffer(bool byVoice = false)
    {
        if (RadioPttHeld || Offer is not { } list) return;
        Note($"read {list.Id} (offer accepted)", list);
        Start(list, byHand: false, byVoice: byVoice || IsVoiceCue(list));
    }
    private static bool BeforeTakeoff(ChecklistDefinition list) =>
        list.Trigger is { Phases.Count: > 0, AfterFlightOnly: false } t && t.Phases.All(p => p <= FlightPhase.Taxi);

    public void DismissOffer() { if (Offer is { } list) Drop(list); }
    private void Drop(ChecklistDefinition list) { offers.Remove(list); cued.Remove(list); reminders.Remove(list); }
    public void ClearOffers() { offers.Clear(); cued.Clear(); reminders.Clear(); announcedOffer = null; closingCut = false; }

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
        triggerReadings.Clear();
        Profile = profile;
        customTiming = null;
        if (profile is not null) ApplyTiming(profile);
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
    public bool StartByName(string utterance, bool queueIfActive = false)
    {
        if (RadioPttHeld || VoiceCommands.ParseChecklist(utterance, Profile) is not { } list) return false;
        if (ReferenceEquals(Engine.Checklist, list) && Engine.Active)
        {
            if (HeldByAtc) Command(VoiceCommandKind.Resume, byVoice: true, now: Snapshot.Time);
            else if (Engine.State == RunState.Running) { suppressAtcHold = true; Engine.Repeat(); }
        }
        else if (RuleFor(list) is { HasVoice: true }) return false;
        else if (queueIfActive && Engine.Active)
        {
            if (cued.GetValueOrDefault(list) != CueSource.VoiceName) QueueCue(list, CueSource.VoiceName);
        }
        else Start(list, byVoice: true);
        return true;
    }

    /// <summary>
    /// Relaxed mode: a checklist asked for in loose words. The one whose title is in the sentence, otherwise the
    /// one waiting to be read. While an item is open only a sentence with "checklist" in it counts; anything else
    /// is that item's answer.
    /// </summary>
    public ChecklistDefinition? StartLoosely(string utterance)
    {
        if (RadioPttHeld || Profile is null || (Engine.Active && !VoiceCommands.AsksForChecklist(utterance))) return null;
        if (VoiceCommands.TitleInside(utterance, Profile) is { } named)
            return StartByName(named.Title + " checklist", queueIfActive: true) ? named : null;
        if (Engine.Active || !VoiceCommands.AsksForChecklist(utterance) || Offer is not { } waiting) return null;
        AcceptOffer(byVoice: true);
        return waiting;
    }

    /// <summary>One entry point for voice, keys and buttons.</summary>
    public void Command(VoiceCommandKind command, bool byVoice, DateTimeOffset now, string said = "")
    {
        if (RadioPttHeld) return;
        if (byVoice && Engine.State == RunState.Holding && !HeldByAtc &&
            command is not (VoiceCommandKind.Resume or VoiceCommandKind.Hold)) return;
        switch (command)
        {
            case VoiceCommandKind.Confirm:
                string? item = Engine.Current is { } current ? $"{Engine.Checklist?.Id}/{current.Item.Id}" : null;
                bool accepted = Engine.Active && Engine.Confirm(byVoice, now, said);
                if (accepted && byVoice && Engine.Active) suppressAtcHold = true;
                Trace?.Invoke($"answer {(accepted ? "accepted" : "rejected")} ({(byVoice ? "voice" : "manual")}) {item ?? "no active item"}");
                break;
            case VoiceCommandKind.Repeat: Engine.Repeat(); break;
            case VoiceCommandKind.Hold: HeldByAtc = false; suppressAtcHold = false; Engine.Hold(); break;
            case VoiceCommandKind.Resume:
                HeldByAtc = false;
                if (Engine.State == RunState.Holding)
                {
                    suppressAtcHold |= byVoice;
                    Engine.Resume();
                }
                else if (!Engine.Active) AcceptOffer(byVoice);
                break;
            case VoiceCommandKind.Undo: Engine.Undo(now); break;
            case VoiceCommandKind.Skip: Engine.Skip(now); break;
            case VoiceCommandKind.Start: AcceptOffer(byVoice); break;
            case VoiceCommandKind.Restart: Restart(byVoice); break;
        }
    }
}
