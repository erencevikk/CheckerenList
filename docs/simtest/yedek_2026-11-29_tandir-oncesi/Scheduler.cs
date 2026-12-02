namespace CheckerenList.Core;

public enum OfferState { Waiting, Ready, Fired, Passed }

/// <summary>Decides when each checklist becomes ready. One checklist fires at most once per flight leg.</summary>
public sealed class ChecklistScheduler(Verifier verifier)
{
    private AircraftProfile? profile;
    private bool arrived;
    /// <summary>The flight was joined on a runway or with engines running: nothing before the take-off comes by
    /// itself on this leg, not even again after a rejected take-off.</summary>
    private bool departureBehind;
    private readonly HashSet<FlightPhase> visited = [];
    private readonly Dictionary<string, OfferState> states = [];
    private readonly Dictionary<string, (DateTimeOffset Since, DateTimeOffset Last)> holding = [];
    /// <summary>Checklists whose condition has been seen NOT true, so that becoming true is a real change.</summary>
    private readonly HashSet<string> seenOff = [];
    /// <summary>After a leg, conditions that are still true (beacon left on) must change again first.</summary>
    private readonly HashSet<string> needsChange = [];
    /// <summary>
    /// "Landing" waits for the gear to be moved. After a go-around, or when the app is (re)started on the way down,
    /// the gear may already be down and never move again: then its position is enough, once the aircraft is on an
    /// approach (never while climbing away).
    /// </summary>
    private readonly HashSet<string> alreadySet = [];
    /// <summary>Longer than the Approach checklist's own wait, so that one is read first.</summary>
    private const double StandingHoldSeconds = 8;
    // What has been started and finished. The part from landing to securing survives the new leg that starts at
    // engine shutdown; a chain on the departure side (Before start after Preflight) is armed again with the leg.
    private readonly HashSet<string> fired = [], completed = [];
    /// <summary>Actually opened on this leg. "Fired" also covers a checklist that was only offered.</summary>
    private readonly HashSet<string> opened = [];

    /// <summary>A flown leg has ended and the next take-off has not happened yet.</summary>
    public bool Arrived => arrived;

    /// <summary>Already opened on this leg: a flow sentence must not read it again. One that was only left behind
    /// (joined with engines running) may still be reported; the flight phase decides whether it is too late.</summary>
    public bool Done(string checklistId) => opened.Contains(checklistId);

    public void MarkOpened(string checklistId)
    {
        opened.Add(checklistId);
        MarkFired(checklistId);
    }

    public OfferState State(string checklistId) => states.GetValueOrDefault(checklistId);

    public void SetProfile(AircraftProfile? value)
    {
        profile = value;
        Reset();
    }

    public void Reset()
    {
        arrived = false;
        departureBehind = false;
        fired.Clear();
        completed.Clear();
        opened.Clear();
        needsChange.Clear();
        seenOff.Clear();
        alreadySet.Clear();
        visited.Clear();
        states.Clear();
        holding.Clear();
    }

    private static bool IsFollowOn(ChecklistDefinition list) => list.Trigger?.AfterChecklist.Length > 0;

    /// <summary>The first checklist of the chain this one belongs to; itself when it follows nothing.</summary>
    private ChecklistDefinition Root(ChecklistDefinition list)
    {
        for (int step = 0; step < profile!.Checklists.Count && IsFollowOn(list); step++)
        {
            if (profile.Checklists.FirstOrDefault(l => l.Id == list.Trigger!.AfterChecklist) is not { } before) break;
            list = before;
        }
        return list;
    }

    /// <summary>A follow-on whose chain starts after the landing or after the flight.</summary>
    private bool FollowsArrival(ChecklistDefinition list) =>
        IsFollowOn(list) && Root(list).Trigger is { } first && (first.AfterFlightOnly || first.AfterTouchdownSeconds > 0);

    /// <summary>The aircraft is parked after a flight: departure checklists are armed again.</summary>
    private void NewLeg()
    {
        arrived = true;
        departureBehind = false;
        alreadySet.Clear();
        visited.Clear();
        holding.Clear();
        foreach (var list in profile!.Checklists.Where(l => !FollowsArrival(l)))
        {
            states.Remove(list.Id);
            opened.Remove(list.Id);
            seenOff.Remove(list.Id);
            // A departure follow-on is already held back by the checklist before it. This is about switches left
            // on at the stand: an airborne condition (below 10 000 ft is true on the ground too) must not be held.
            if (!IsFollowOn(list) && list.Trigger is { AfterFlightOnly: false, When: not null } t &&
                t.Phases.Any(p => p is > FlightPhase.Unknown and <= FlightPhase.Taxi)) needsChange.Add(list.Id);
        }
        // What the next departure waits for has to happen again.
        foreach (var list in profile.Checklists.Where(l => IsFollowOn(l) && !FollowsArrival(l)))
            foreach (var id in new[] { list.Id, list.Trigger!.AfterChecklist })
            {
                fired.Remove(id);
                completed.Remove(id);
            }
    }

    /// <summary>It has been started (also by hand), so it is not offered again and what follows it may arm.</summary>
    public void MarkFired(string checklistId)
    {
        states[checklistId] = OfferState.Fired;
        holding.Remove(checklistId);
        if (!fired.Add(checklistId) || profile is null) return;
        // A follow-on condition must change after this point: for parking, the aircraft has to move first.
        foreach (var next in profile.Checklists.Where(l => l.Trigger is { AfterCompleted: false } t && t.AfterChecklist == checklistId))
            seenOff.Remove(next.Id);
    }

    public void MarkCompleted(string checklistId) => completed.Add(checklistId);

    public IReadOnlyCollection<string> CompletedIds => completed;

    /// <summary>Puts back what a restarted app had already done on this leg.</summary>
    /// <param name="atTheStand">The flight is over: departure checklists are armed for the next one.</param>
    public void Restore(bool atTheStand, IEnumerable<string> done)
    {
        if (profile is null) return;
        if (atTheStand) NewLeg();
        foreach (var id in done.Where(id => profile.Checklists.Any(l => l.Id == id)))
        {
            MarkOpened(id);
            completed.Add(id);
        }
    }

    private void Rearm(string checklistId)
    {
        states.Remove(checklistId);
        holding.Remove(checklistId);
        // A switch still where it was must move again; one already moved back is seen "off" on this same sample.
        seenOff.Remove(checklistId);
        fired.Remove(checklistId);
        completed.Remove(checklistId);
        opened.Remove(checklistId);
    }

    /// <param name="Withdrawn">Armed again (go-around, rejected take-off): anything still waiting to be read is stale.</param>
    public sealed record Update(List<ChecklistDefinition> Ready, List<ChecklistDefinition> Expired, List<ChecklistDefinition> Withdrawn);

    /// <summary>
    /// A checklist that waited for its turn is about to be read by itself. Its moment must not have gone by:
    /// right phase, and nothing it depends on visibly changed back. Unreadable data does not count against it.
    /// </summary>
    public bool StillApplies(ChecklistDefinition list, Snapshot snapshot, FlightPhase phase, DateTimeOffset now)
    {
        if (profile is null || list.Trigger is not { } trigger) return true;
        if (trigger.Phases.Count > 0 && !trigger.Phases.Contains(phase)) return false;
        if (trigger.Requires is { } needed && verifier.EvaluateReading(profile, needed, snapshot, now) == CheckState.NotMet) return false;
        return trigger.When is not { } when || verifier.EvaluateReading(profile, when, snapshot, now) != CheckState.NotMet;
    }

    /// <summary>It was dropped before being read: its moment may come again.</summary>
    public void Withdraw(string checklistId)
    {
        // What follows it (parking after "after landing") must not be lost with it.
        if (profile?.Checklists.Any(l => l.Trigger?.AfterChecklist == checklistId) == true) return;
        Rearm(checklistId);
    }

    public Update Process(Snapshot snapshot, FlightPhase phase, IReadOnlyList<PhaseEvent> events, DateTimeOffset now,
        DateTimeOffset? touchdown = null)
    {
        var result = new Update([], [], []);
        if (profile is null) return result;

        foreach (var e in events)
        {
            if (e.Kind == PhaseEventKind.Reset) Reset();
            if (e.Kind == PhaseEventKind.NewLeg) NewLeg();
            if (e.Kind == PhaseEventKind.Changed && e.To == FlightPhase.Takeoff && arrived)
            {
                arrived = false;
                fired.Clear();
                completed.Clear();
                opened.Clear();
                foreach (var list in profile.Checklists.Where(FollowsArrival)) states.Remove(list.Id);
            }
            // Joining in the air, or on the ground with engines already running: what is behind us stays unread.
            bool joinedLate = e.Kind == PhaseEventKind.RunwayStart ||
                (e.Kind == PhaseEventKind.Changed && e.From == FlightPhase.Unknown && e.To is FlightPhase.EngineStart or FlightPhase.Taxi);
            if (joinedLate) departureBehind = true;
            if (e.Kind == PhaseEventKind.Changed && e.To == FlightPhase.Climb) departureBehind = false;
            if (joinedLate || e.Kind == PhaseEventKind.MidAirStart)
                foreach (var list in profile.Checklists)
                    // On a runway, or with engines already running, no departure checklist starts or is offered
                    // by itself; the pilot opens what is wanted. The automatic flow belongs to a cold and dark start.
                    if (list.Trigger is { Phases.Count: > 0, AfterFlightOnly: false } t && !IsFollowOn(list) &&
                        (e.Kind == PhaseEventKind.MidAirStart ? t.Phases.All(p => p < e.To) : t.Phases.All(p => p <= FlightPhase.Taxi)))
                        states[list.Id] = OfferState.Passed;
            if (e.Kind is PhaseEventKind.GoAround or PhaseEventKind.TouchAndGo)
                foreach (var list in profile.Checklists.Where(l => l.Trigger?.RearmOnGoAround == true))
                {
                    Rearm(list.Id);
                    result.Withdrawn.Add(list);
                    if (list.Trigger!.OnChange) alreadySet.Add(list.Id);
                }
            // Not when joining in a climb: just after take-off the gear is still down.
            if (e is { Kind: PhaseEventKind.MidAirStart, To: FlightPhase.Descent or FlightPhase.Approach })
                foreach (var list in profile.Checklists.Where(l => l.Trigger is { RearmOnGoAround: true, OnChange: true }))
                    alreadySet.Add(list.Id);
            if (e.Kind == PhaseEventKind.RejectedTakeoff && !departureBehind)
                // Only unfinished checklists that belong to taxiing are needed again.
                foreach (var list in profile.Checklists.Where(l => l.Trigger is { } r && r.ExpiresOn.Contains(FlightPhase.Takeoff) &&
                             r.Phases.Contains(FlightPhase.Taxi) && !completed.Contains(l.Id)))
                {
                    Rearm(list.Id);
                    result.Withdrawn.Add(list);
                }
        }

        if (!snapshot.Usable(now)) { holding.Clear(); return result; }
        visited.Add(phase);

        // Watch every condition all the time: the switch may move before its phase has been recognised.
        foreach (var list in profile.Checklists)
            if (list.Trigger?.When is { } watched && verifier.EvaluateReading(profile, watched, snapshot, now) == CheckState.NotMet)
                seenOff.Add(list.Id);

        foreach (var list in profile.Checklists)
        {
            if (list.Trigger is not { } trigger) continue;
            var state = states.GetValueOrDefault(list.Id);
            if (trigger.ExpiresOn.Contains(phase))
            {
                // "Too late" only applies to a checklist whose moment has actually come on this leg;
                // otherwise starting in the parked phase would throw away the landing checklist.
                if (state == OfferState.Fired || (state == OfferState.Waiting && trigger.Phases.Any(visited.Contains)))
                {
                    states[list.Id] = OfferState.Passed;
                    result.Expired.Add(list);
                }
                holding.Remove(list.Id);
                continue;
            }
            if (state is OfferState.Fired or OfferState.Passed) continue;

            if (!Wanted(list, trigger, snapshot, phase, now, touchdown))
            {
                // A short flicker in the data must not restart the waiting time.
                if (holding.TryGetValue(list.Id, out var broken) && snapshot.Time - broken.Last > TimeSpan.FromSeconds(3))
                    holding.Remove(list.Id);
                continue;
            }

            if (!holding.TryGetValue(list.Id, out var h) || snapshot.Time - h.Last > TimeSpan.FromSeconds(4))
                h = (snapshot.Time, snapshot.Time);
            h.Last = snapshot.Time;
            holding[list.Id] = h;
            double hold = StandsAlready(list, phase) ? Math.Max(trigger.HoldSeconds, StandingHoldSeconds) : trigger.HoldSeconds;
            if ((h.Last - h.Since).TotalSeconds >= hold)
            {
                // "Line up" must not come before "Taxi": if Taxi's own moment has not come yet, it is due now.
                foreach (var first in trigger.ReadFirst.Select(id => profile.Checklists.FirstOrDefault(l => l.Id == id)))
                    if (first?.Trigger is { } before && states.GetValueOrDefault(first.Id) is OfferState.Waiting or OfferState.Ready &&
                        !opened.Contains(first.Id) && before.Phases.Contains(phase) && !before.ExpiresOn.Contains(phase) &&
                        (before.Requires is null || verifier.EvaluateReading(profile, before.Requires, snapshot, now) != CheckState.NotMet))
                    {
                        MarkFired(first.Id);
                        result.Ready.Add(first);
                    }
                MarkFired(list.Id);
                result.Ready.Add(list);
            }
        }
        return result;
    }

    private bool Wanted(ChecklistDefinition list, TriggerDefinition trigger, Snapshot snapshot, FlightPhase phase,
        DateTimeOffset now, DateTimeOffset? touchdown)
    {
        if (!trigger.Phases.Contains(phase)) return false;
        if (trigger.AfterFlightOnly && !arrived) return false;
        if (trigger.AfterChecklist.Length > 0 &&
            !(trigger.AfterCompleted ? completed : fired).Contains(trigger.AfterChecklist)) return false;
        if (trigger.AfterTouchdownSeconds > 0 &&
            (touchdown is not { } down || (snapshot.Time - down).TotalSeconds < trigger.AfterTouchdownSeconds)) return false;
        if (trigger.Requires is { } needed && verifier.Evaluate(profile!, needed, snapshot, now).State != CheckState.Met) return false;
        if (trigger.When is not { } when) return true;
        if (verifier.Evaluate(profile!, when, snapshot, now).State != CheckState.Met) return false;
        return !(trigger.OnChange || needsChange.Contains(list.Id)) || seenOff.Contains(list.Id) || StandsAlready(list, phase);
    }

    private bool StandsAlready(ChecklistDefinition list, FlightPhase phase) =>
        alreadySet.Contains(list.Id) && !seenOff.Contains(list.Id) && phase is FlightPhase.Approach or FlightPhase.Landing;
}
