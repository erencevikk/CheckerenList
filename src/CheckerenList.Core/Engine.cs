namespace CheckerenList.Core;

public enum CopilotMode { Voice, Manual, Auto, ReadOnly }

public enum ItemStatus { Pending, Verified, PilotVoice, PilotManual, ReadAloud, Skipped }

public enum RunState { Running, Holding, Completed, Stopped, AllSkipped }

public sealed class ItemRun(ChecklistItem item)
{
    public ChecklistItem Item { get; } = item;
    public ItemStatus Status { get; set; } = ItemStatus.Pending;
    public DateTimeOffset? At { get; set; }
    public string Reading { get; set; } = "";
    /// <summary>The pilot confirmed although trusted telemetry disagreed.</summary>
    public bool Mismatch { get; set; }
    /// <summary>The item has a cockpit rule, but there was no data to check it with when the pilot confirmed.</summary>
    public bool NoData { get; set; }
    /// <summary>The pilot's answer matched a confirmed reading: the item is re-opened if the cockpit moves away.</summary>
    public bool CockpitAgreed { get; set; }
    /// <summary>The answer that was read from the cockpit or said by the pilot, for items with options.</summary>
    public ResponseOption? Option { get; set; }
    public string Answer => Option?.Response ?? Item.Response;
    public bool Readable => Item.Verify is not null || Item.Options.Any(o => o.When is not null);
    public bool Done => Status != ItemStatus.Pending;
}

/// <summary>A line to be spoken. <paramref name="AudioId"/> selects the user's recording when it exists,
/// unless <paramref name="SystemVoice"/> asks for the computer's voice.</summary>
public sealed record SpeechLine(string AudioId, string Text, bool SystemVoice = false, bool BuiltInRecordingOnly = false);
public enum SpeechPlayback { Played, Interrupted, Failed, Simulated }

/// <summary>Whether the answer is also spoken when the pilot confirms with a key or button, and by whom.</summary>
public enum KeyAnswerVoice { Off, Recording, Computer }

public interface ISpeaker
{
    bool Busy { get; }
    void Say(SpeechLine line);
    Task<SpeechPlayback> SayTracked(SpeechLine line);
    void Stop();
}

public sealed record HistoryEntry(DateTimeOffset Time, string Profile, string Checklist, string Item, string Challenge,
    string Status, string Reading, bool Mismatch, string Sim, bool Replay, bool NoData = false)
{
    public string Answer { get; init; } = "";
}

/// <summary>
/// Runs checklists in any of the modes. It only reads telemetry and talks to the pilot; it never operates
/// a cockpit control.
/// </summary>
public sealed class CopilotEngine(ISpeaker speaker, Verifier verifier)
{
    private readonly StabilityGate gate = new();
    private DateTimeOffset? quietSince, lastTick;
    private bool announced, askedConfirm, mismatchWarned;
    private bool liveRun, readOnlyFrozen;
    private bool eclSeenOpenDuringRun;
    private Task<SpeechPlayback>? readQuestion, readAnswer;
    private string session = "";
    private readonly List<ItemRun> items = [];

    public AircraftProfile? Profile { get; private set; }
    public ChecklistDefinition? Checklist { get; private set; }
    public IReadOnlyList<ItemRun> Items => items;
    public int Index { get; private set; }
    public RunState State { get; private set; } = RunState.Stopped;
    public CopilotMode Mode { get; private set; } = CopilotMode.Auto;
    /// <summary>Whether to speak reminders for aircraft with a built-in Electronic Checklist (PMDG 777 ECL, iniBuilds A350 C/L MENU).</summary>
    public bool AnnounceElectronicChecklist { get; set; } = true;
    /// <summary>True when the last finished checklist was still incomplete on the aircraft's built-in Electronic Checklist.</summary>
    public bool EclIncompleteAtFinish { get; private set; }
    // Several positions may be valid, so option items require the pilot's answer or confirmation.
    public bool CanAutoAdvance => Mode == CopilotMode.Auto && Current is { Readable: true, Item.Options.Count: 0 };
    /// <summary>For pilots without a microphone. A spoken confirmation is never echoed.</summary>
    public KeyAnswerVoice KeyAnswer { get; set; } = KeyAnswerVoice.Off;
    public CheckResult LastCheck { get; private set; } = CheckResult.Unreadable("");
    public string Advisory { get; private set; } = "";
    public string Message { get; private set; } = "";
    public bool Active => State is RunState.Running or RunState.Holding;
    public ItemRun? Current => Active && Index >= 0 && Index < items.Count ? items[Index] : null;

    public event Action? Changed;
    internal event Action<string>? CompletionUndone;
    internal event Action<ChecklistItem, ResponseOption?, Snapshot>? NegativeIssued;
    internal bool ReopenedCompletion { get; set; }
    public event Action<HistoryEntry>? Recorded;
    private Snapshot last = new();

    public static class Phrases
    {
        public static readonly SpeechLine Confirm = new("sys.please_confirm", "Please confirm.");
        public static readonly SpeechLine NotMet = new("sys.check_again", "Negative. Please check.");
        public static readonly SpeechLine CompleteSkipped = new("sys.complete_with_skips", "Checklist finished, with items skipped.");
        public static readonly SpeechLine ReadComplete = new("sys.read_complete", "End of checklist. Read only, not verified.");
        /// <summary>No longer spoken (holding is silent); kept so the set of recordings stays the same.</summary>
        public static readonly SpeechLine Holding = new("sys.holding", "Holding.");
        public static readonly SpeechLine Resuming = new("sys.resuming", "Resuming.");
        public static readonly SpeechLine Skipped = new("sys.item_skipped", "Skipped.");
        public static readonly SpeechLine Reopened = new("sys.item_changed", "One item has changed.");
        public static readonly SpeechLine EclOpen = new("sys.ecl_open", "Open the aircraft electronic checklist.");
        public static readonly SpeechLine EclTick = new("sys.ecl_tick", "Tick items on the electronic checklist.");
        public static readonly SpeechLine EclWrongPage = new("sys.ecl_wrong_page", "Select the active page on the electronic checklist.");
        public static readonly SpeechLine EclComplete = new("sys.ecl_complete", "Complete the aircraft electronic checklist.");
        public static IEnumerable<SpeechLine> All =>
            [Confirm, NotMet, CompleteSkipped, ReadComplete, Holding, Resuming, Skipped, Reopened];
        public static IEnumerable<SpeechLine> EclAll =>
            [EclOpen, EclTick, EclWrongPage, EclComplete];
        public static SpeechLine Ready(ChecklistDefinition list) => new(AudioId(list) + ".ready", list.Title + " checklist ready.");
        public static SpeechLine Complete(ChecklistDefinition list) => new(AudioId(list) + ".complete", list.Title + " checklist complete.");
        public static SpeechLine Title(ChecklistDefinition list) => new(AudioId(list), list.Title + " checklist.");
        private static string AudioId(ChecklistDefinition list) => list.AudioId.Length > 0 ? list.AudioId : "list." + list.Id;
    }

    public static SpeechLine ChallengeLine(ChecklistItem item) =>
        new(item.ChallengeAudio.Length > 0 ? item.ChallengeAudio : "q." + item.Id, item.Challenge);
    public static SpeechLine ResponseLine(ChecklistItem item) =>
        new(item.ResponseAudio.Length > 0 ? item.ResponseAudio : "a." + item.Id, item.Response);
    public static SpeechLine ResponseLine(ResponseOption option) =>
        new(option.ResponseAudio.Length > 0 ? option.ResponseAudio : "a." + VoiceCommands.Normalize(option.Response).Replace(' ', '_'), option.Response);

    private ResponseOption? metOption;

    /// <summary>The item's verification, or the one among its options that matches the cockpit.</summary>
    private CheckResult Check(ChecklistItem item, Snapshot snapshot, DateTimeOffset now, out ResponseOption? met)
    {
        met = null;
        if (Profile is null) return CheckResult.Unreadable("pilot item");
        if (item.Verify is { } condition) return verifier.Evaluate(Profile, condition, snapshot, now);
        var results = item.Options.Where(o => o.When is not null).Select(o => (Option: o, Result: verifier.Evaluate(Profile, o.When!, snapshot, now))).ToList();
        if (results.Count == 0) return CheckResult.Unreadable("pilot item");
        var matching = results.Where(r => r.Result.State == CheckState.Met).OrderByDescending(r => r.Result.Trusted).ToList();
        if (matching.Count > 0) { met = matching[0].Option; return matching[0].Result; }
        if (results.Any(r => r.Result.State == CheckState.Unknown)) return results.First(r => r.Result.State == CheckState.Unknown).Result;
        return results[0].Result with { Trusted = results.All(r => r.Result.Trusted) };
    }

    /// <summary>True when trusted telemetry clearly contradicts what the pilot is confirming.</summary>
    /// <summary>
    /// The raw numbers disagree, confirmed or not. This also covers an add-on switch that has read 0 since the
    /// flight was loaded (belts never switched on). Good for a warning only: it never closes or blocks an item.
    /// </summary>
    private bool LooksDifferent(ChecklistItem item, ResponseOption? said)
    {
        bool Differs(Condition? condition) =>
            lastTick is { } at && condition is not null && !Profile!.Quiet(condition) && verifier.EvaluateReading(Profile!, condition, last, at) == CheckState.NotMet;
        if (said?.When is { } claimed) return Differs(claimed);
        if (item.Guard is not null && Differs(item.Guard)) return true;
        if (item.Options.Count == 0) return Differs(item.Verify);
        // No answer named (a key was pressed): only when the cockpit shows none of the possible positions.
        return said is null && item.Options.All(o => Differs(o.When));
    }

    private bool Contradicts(ChecklistItem item, ResponseOption? said, DateTimeOffset now, out CheckResult result)
    {
        result = Check(item, last, now, out _);
        if (Profile is null) return false;
        if (said?.When is { } claimed) result = verifier.Evaluate(Profile, claimed, last, now);
        var guard = item.Guard is { } condition ? verifier.Evaluate(Profile, condition, last, now) : default;
        // A confirmed reading that differs counts first; an unconfirmed one is still worth one warning.
        if (result is { State: CheckState.NotMet, Trusted: true }) return true;
        if (guard is { State: CheckState.NotMet, Trusted: true })
        {
            result = guard;
            return true;
        }
        if (LooksDifferent(item, said))
        {
            result = new CheckResult(CheckState.NotMet, false, result.Detail);
            return true;
        }
        return false;
    }

    public void SetProfile(AircraftProfile? profile)
    {
        if (ReferenceEquals(profile, Profile)) return;
        Stop();
        Profile = profile;
        Checklist = null;
        items.Clear();
        Notify();
    }

    public void Observe(Snapshot snapshot, DateTimeOffset now)
    {
        last = snapshot;
        lastTick = now;
    }

    private static double? ReadEclSignal(Snapshot snapshot, string signal, DateTimeOffset? at) =>
        at is { } t ? snapshot.Read(signal, t) : snapshot.Read(signal);

    private static bool AnyEclOpen(ElectronicChecklistConfig ecl, Snapshot snapshot, DateTimeOffset? at) =>
        ecl.OpenSignals.Any(s => ReadEclSignal(snapshot, s, at) is >= 0.5);

    private static bool HasAnyEclSignal(ElectronicChecklistConfig ecl, Snapshot snapshot, DateTimeOffset? at) =>
        ecl.OpenSignals.Any(s => ReadEclSignal(snapshot, s, at) is not null);

    private SpeechLine? EclStartPrompt(ChecklistDefinition list)
    {
        if (!AnnounceElectronicChecklist || Mode == CopilotMode.ReadOnly || !list.EclManualItems) return null;
        if (last is not { Connected: true, Paused: false } || Profile?.ElectronicChecklist is not { } ecl) return null;
        if (list.EclCompleteSignal.Length > 0 && ReadEclSignal(last, list.EclCompleteSignal, lastTick) is >= 0.5)
            return null;
        if (!HasAnyEclSignal(ecl, last, lastTick)) return null;

        if (!AnyEclOpen(ecl, last, lastTick))
            return Phrases.EclOpen;

        int pos = ecl.Order.IndexOf(list.Id);
        if (pos > 0)
        {
            for (int i = 0; i < pos; i++)
            {
                var prev = Profile.Checklists.FirstOrDefault(c => c.Id == ecl.Order[i]);
                if (prev is { EclCompleteSignal.Length: > 0 } &&
                    ReadEclSignal(last, prev.EclCompleteSignal, lastTick) is < 0.5)
                    return Phrases.EclWrongPage;
            }
        }
        return Phrases.EclTick;
    }

    private bool ShouldRemindEclAtFinish(ChecklistDefinition list, DateTimeOffset now)
    {
        if (!AnnounceElectronicChecklist || Mode == CopilotMode.ReadOnly) return false;
        if (last is not { Connected: true } || Profile?.ElectronicChecklist is not { } ecl) return false;
        if (list.EclCompleteSignal.Length > 0)
            return ReadEclSignal(last, list.EclCompleteSignal, now) is < 0.5;
        return list.EclManualItems && HasAnyEclSignal(ecl, last, now) && !eclSeenOpenDuringRun;
    }

    public void Start(ChecklistDefinition list)
    {
        speaker.Stop();
        ReopenedCompletion = false;
        EclIncompleteAtFinish = false;
        liveRun = last.Connected && !last.Replay;
        eclSeenOpenDuringRun = last.Connected && Profile?.ElectronicChecklist is { } ecl && AnyEclOpen(ecl, last, lastTick);
        readOnlyFrozen = false;
        Checklist = list;
        items.Clear();
        items.AddRange(list.Items.Select(i => new ItemRun(i)));
        Index = 0;
        State = RunState.Running;
        Message = "";
        speaker.Say(Phrases.Title(list));
        if (EclStartPrompt(list) is { } eclPrompt)
            speaker.Say(eclPrompt);
        Arm();
        Notify();
    }

    public void Stop(string reason = "")
    {
        if (State == RunState.Stopped) return;
        speaker.Stop();
        State = RunState.Stopped;
        Message = reason;
        Notify();
    }

    internal void Clear()
    {
        Stop();
        Checklist = null;
        items.Clear();
        Index = 0;
        ReopenedCompletion = false;
        EclIncompleteAtFinish = false;
        eclSeenOpenDuringRun = false;
        Message = "";
        Notify();
    }

    /// <summary>Changing the mode keeps the position and every completed item.</summary>
    public void SetMode(CopilotMode mode)
    {
        if (mode == Mode) return;
        Mode = mode;
        if (State == RunState.Running) { speaker.Stop(); Arm(); }
        Notify();
    }

    private void Arm()
    {
        announced = askedConfirm = mismatchWarned = false;
        quietSince = null;
        gate.Reset();
        LastCheck = CheckResult.Unreadable("");
        Advisory = "";
        metOption = null;
        readQuestion = readAnswer = null;
    }

    public void Tick(Snapshot snapshot, DateTimeOffset now)
    {
        last = snapshot;
        lastTick = now;
        if (snapshot.Session != session)
        {
            session = snapshot.Session;
            gate.Reset();
        }
        if (Active)
        {
            if (snapshot.Replay) liveRun = false;
            else if (snapshot.Connected) liveRun = true;
            if (snapshot.Connected && Profile?.ElectronicChecklist is { } activeEcl && AnyEclOpen(activeEcl, snapshot, now))
                eclSeenOpenDuringRun = true;
        }
        if (State != RunState.Running || Current is not { } run || Profile is null) return;
        if (Message == "confirm-paused" && !snapshot.Paused) { Message = ""; Notify(); }
        if (Mode == CopilotMode.ReadOnly)
        {
            if (liveRun && !snapshot.Usable(now))
            {
                if (!readOnlyFrozen) { speaker.Stop(); Arm(); }
                readOnlyFrozen = true;
                return;
            }
            readOnlyFrozen = false;
        }
        // While the sim is paused or data is missing nothing is read out or completed.
        if (snapshot.Paused || (!snapshot.Usable(now) && Mode == CopilotMode.Auto))
        {
            gate.Reset();
            quietSince = null;
            if (announced) UpdateCheck(run, snapshot, now);
            return;
        }
        if (!announced)
        {
            if (speaker.Busy) return;
            if (Mode == CopilotMode.ReadOnly)
            {
                readQuestion = speaker.SayTracked(ChallengeLine(run.Item));
                readAnswer = speaker.SayTracked(ResponseLine(run.Item));
            }
            else speaker.Say(ChallengeLine(run.Item));
            announced = true;
            Notify();
            return;
        }
        if (speaker.Busy) { quietSince = null; gate.Reset(); return; }
        quietSince ??= now;
        UpdateCheck(run, snapshot, now);

        if (Mode == CopilotMode.ReadOnly)
        {
            if (readQuestion is not { IsCompletedSuccessfully: true } ||
                readAnswer is not { IsCompletedSuccessfully: true }) return;
            if (readQuestion.Result == SpeechPlayback.Failed || readAnswer.Result == SpeechPlayback.Failed ||
                !snapshot.Replay && (readQuestion.Result == SpeechPlayback.Simulated || readAnswer.Result == SpeechPlayback.Simulated))
            {
                if (Message != "speech-error") { Message = "speech-error"; Notify(); }
                return;
            }
            if (readQuestion.Result == SpeechPlayback.Interrupted || readAnswer.Result == SpeechPlayback.Interrupted)
            {
                if (Message != "speech-interrupted") { Message = "speech-interrupted"; Notify(); }
                return;
            }
            if ((now - quietSince.Value).TotalSeconds >= 1.2) Complete(run, ItemStatus.ReadAloud, now);
            return;
        }
        if (!CanAutoAdvance) return;

        var result = LastCheck;
        // Only fresh readings of the condition itself count; an untrusted result starts over.
        if (!result.Trusted) gate.Reset();
        bool stable = result.Trusted && gate.Observe(result.State, result.SampleTime);
        // After "undo" the unchanged cockpit must not tick the item straight back.
        if (result.State == CheckState.NotMet && undoneItem == run.Item.Id) undoneItem = "";
        if (result is { State: CheckState.Met, Trusted: true } && undoneItem != run.Item.Id)
        {
            if (!stable) return;
            run.Option = metOption;
            speaker.Say(metOption is null ? ResponseLine(run.Item) : ResponseLine(metOption));
            Complete(run, ItemStatus.Verified, now);
            return;
        }
        // The item stays open. Ask once when the app cannot settle it by itself.
        if (!askedConfirm && (result.State == CheckState.Unknown || !result.Trusted) && (now - quietSince.Value).TotalSeconds >= 2.5)
        {
            askedConfirm = true;
            speaker.Say(Phrases.Confirm);
        }
    }

    private void UpdateCheck(ItemRun run, Snapshot snapshot, DateTimeOffset now)
    {
        var next = Check(run.Item, snapshot, now, out var option);
        string advisory = Profile is { } profile && run.Item.Advisory is { } expected &&
            verifier.Evaluate(profile, expected, snapshot, now) is { State: CheckState.NotMet } warning ? warning.Detail : "";
        // Another answer becoming true starts the stability count again.
        if (!ReferenceEquals(option, metOption)) { metOption = option; gate.Reset(); }
        bool changed = next with { SampleTime = default } != LastCheck with { SampleTime = default } || Advisory != advisory;
        Advisory = advisory;
        LastCheck = next;
        if (changed) Notify();
    }

    /// <summary>The pilot answered or ticked the current item. Returns false when it stays open.</summary>
    /// <param name="said">What was recognised, so an answer naming one option is checked against that option.</param>
    public bool Confirm(bool byVoice, DateTimeOffset now, string said = "")
    {
        if (State != RunState.Running || Current is not { } run || Mode == CopilotMode.ReadOnly) return false;
        if (!byVoice && last is { Connected: true, Replay: false, Paused: true })
        {
            Message = "confirm-paused";
            Notify();
            return false;
        }
        // Not before the item has been read out, and not as the tail of the previous answer or a double press.
        if (!announced || now - completedAt < TimeSpan.FromSeconds(0.8)) return false;
        if (byVoice && (speaker.Busy || quietSince is not { } quiet || now - quiet < TimeSpan.FromSeconds(0.3))) return false;
        var named = said.Length == 0 ? null : run.Item.Options.FirstOrDefault(o =>
            o.Accept.Prepend(o.Response).Any(p => VoiceCommands.Normalize(p) == VoiceCommands.Normalize(said)));
        // An explicit general confirmation can attest an item without claiming a switch position.
        if (byVoice && run.Item.Options.Count > 0 && named is null &&
            !VoiceCommands.UniversalConfirms.Contains(VoiceCommands.Normalize(said))) return false;
        if (Contradicts(run.Item, named, now, out var evidence))
        {
            LastCheck = evidence;
            if (!mismatchWarned)
            {
                mismatchWarned = true;
                Message = "mismatch";
                NegativeIssued?.Invoke(run.Item, named, last);
                speaker.Say(Phrases.NotMet);
                Notify();
                return false;
            }
            // Overriding trusted telemetry takes a button or key: a voice could be an echo or the radio.
            // An unconfirmed reading may simply be wrong, so there the second answer is accepted either way.
            if (byVoice && evidence.Trusted) return false;
            run.Mismatch = true; // second, deliberate confirmation: accepted and flagged in the history
        }
        else if (run.Readable) LastCheck = evidence;
        run.NoData = NothingToCheck(run.Item);
        run.Option = named;
        // Only a confirmed reading may stand for the pilot's answer; otherwise no position is claimed.
        var seen = Check(run.Item, last, now, out var shown);
        if (named is null && seen is { State: CheckState.Met, Trusted: true }) run.Option = shown;
        run.CockpitAgreed = !run.Mismatch && run.Option?.When is { } agreed && Profile is not null &&
            verifier.Evaluate(Profile, agreed, last, now) is { State: CheckState.Met, Trusted: true };
        if (!byVoice && KeyAnswer != KeyAnswerVoice.Off)
        {
            speaker.Stop();
            var answer = run.Option is { } chosen ? ResponseLine(chosen) : ResponseLine(run.Item);
            speaker.Say(answer with { SystemVoice = KeyAnswer == KeyAnswerVoice.Computer });
        }
        Complete(run, byVoice ? ItemStatus.PilotVoice : ItemStatus.PilotManual, now);
        return true;
    }

    private bool NothingToCheck(ChecklistItem item)
    {
        if (Profile is null || lastTick is not { } at) return false;
        var rules = item.Options.Select(o => o.When).Prepend(item.Guard).Prepend(item.Verify).OfType<Condition>().ToList();
        return rules.Count > 0 && rules.All(r => verifier.Evaluate(Profile, r, last, at).State == CheckState.Unknown);
    }

    public void Skip(DateTimeOffset now)
    {
        if (State != RunState.Running || Current is not { } run) return;
        speaker.Stop();
        speaker.Say(Phrases.Skipped);
        Complete(run, ItemStatus.Skipped, now);
    }

    /// <summary>Re-opens the previous item (or the last one of a finished checklist).</summary>
    public void Undo(DateTimeOffset now)
    {
        if (Checklist is null || State == RunState.Stopped) return;
        bool wasCompleted = State == RunState.Completed;
        int target = -1;
        for (int i = Math.Min(Index, items.Count) - 1; i >= 0; i--)
            if (items[i].Done) { target = i; break; }
        if (target < 0) return;
        var run = items[target];
        Record(run, "Undone", now);
        Reopen(run);
        Index = target;
        State = RunState.Running;
        speaker.Stop();
        Arm();
        // An undone item must not be ticked again at once by telemetry: wait for the pilot or a change.
        gate.Reset();
        undoneItem = run.Item.Id;
        if (wasCompleted)
        {
            ReopenedCompletion = true;
            CompletionUndone?.Invoke(Checklist.Id);
        }
        Notify();
    }

    private string undoneItem = "";
    private DateTimeOffset completedAt = DateTimeOffset.MinValue;

    public void Repeat()
    {
        if (!Active || Current is not { } run) return;
        speaker.Stop();
        if (Mode == CopilotMode.ReadOnly)
        {
            Message = "";
            Arm();
            return;
        }
        speaker.Say(ChallengeLine(run.Item));
        quietSince = null;
        gate.Reset();
    }

    public void Hold()
    {
        if (State != RunState.Running) return;
        // Silent on purpose: "hold" is asked for when someone else is talking (ATC). Nothing may be said over them.
        speaker.Stop();
        State = RunState.Holding;
        gate.Reset();
        Notify();
    }

    public void Resume()
    {
        if (State != RunState.Holding) return;
        State = RunState.Running;
        if (Mode == CopilotMode.ReadOnly) Message = "";
        speaker.Say(Phrases.Resuming);
        Arm();
        Notify();
    }

    private static void Reopen(ItemRun run)
    {
        run.Status = ItemStatus.Pending;
        run.At = null;
        run.Reading = "";
        run.Mismatch = false;
        run.NoData = false;
        run.CockpitAgreed = false;
        run.Option = null;
    }

    private void Complete(ItemRun run, ItemStatus status, DateTimeOffset now)
    {
        completedAt = now;
        run.Status = status;
        run.At = now;
        run.Reading = run.Readable ? LastCheck.Detail : "";
        Message = "";
        if (undoneItem == run.Item.Id) undoneItem = "";
        Record(run, status.ToString(), now);
        int next = items.FindIndex(i => !i.Done);
        if (next >= 0)
        {
            Index = next;
            Arm();
            Notify();
            return;
        }
        Finish(now);
    }

    private void Finish(DateTimeOffset now)
    {
        // Items closed by telemetry are looked at once more: a brake released meanwhile re-opens its item.
        if (Mode != CopilotMode.ReadOnly && Profile is not null)
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Status != ItemStatus.Verified && !items[i].CockpitAgreed) continue;
                var condition = items[i].Option?.When ?? items[i].Item.Verify;
                if (condition is null || verifier.Evaluate(Profile, condition, last, now) is not { State: CheckState.NotMet, Trusted: true }) continue;
                Record(items[i], "Reopened", now);
                Reopen(items[i]);
                Index = i;
                speaker.Say(Phrases.Reopened);
                Arm();
                Notify();
                return;
            }
        State = items.Count > 0 && items.All(item => item.Status == ItemStatus.Skipped)
            ? RunState.AllSkipped : RunState.Completed;
        ReopenedCompletion = false;
        Index = items.Count;
        bool cleanCompletion = !items.Any(i => i.Status is ItemStatus.Skipped or ItemStatus.ReadAloud);
        speaker.Say(items.Any(i => i.Status == ItemStatus.Skipped) ? Phrases.CompleteSkipped
            : items.Any(i => i.Status == ItemStatus.ReadAloud) ? Phrases.ReadComplete
            : Phrases.Complete(Checklist!));
        EclIncompleteAtFinish = cleanCompletion && Checklist is { } doneList && ShouldRemindEclAtFinish(doneList, now);
        if (EclIncompleteAtFinish)
            speaker.Say(Phrases.EclComplete);
        Notify();
    }

    private void Record(ItemRun run, string status, DateTimeOffset now) =>
        Recorded?.Invoke(new(now, Profile?.Id ?? "", Checklist?.Id ?? "", run.Item.Id, run.Item.Challenge, status,
            run.Reading, run.Mismatch, last.Sim.Id(), last.Replay, run.NoData)
        {
            Answer = run.Status is ItemStatus.Pending or ItemStatus.Skipped ? "" : run.Option?.Response ??
                (run.Item.Options.Count == 0 ? run.Item.Response : "")
        });

    private void Notify() => Changed?.Invoke();
}
