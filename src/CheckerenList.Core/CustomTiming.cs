namespace CheckerenList.Core;

public enum ChecklistStart { Automatic, Offer, Manual, Voice, VoiceOrAutomatic }

public sealed class TimingPreset
{
    public string Name { get; set; } = "";
    public string BaseTiming { get; set; } = "";
    public Dictionary<string, ChecklistTimingRule> Rules { get; set; } = [];
}

public sealed class ChecklistTimingRule
{
    public ChecklistStart Start { get; set; }
    public List<FlightPhase> Phases { get; set; } = [];
    public List<FlightPhase> ExpiresOn { get; set; } = [];
    public Condition? When { get; set; }
    public Condition? Requires { get; set; }
    public bool OnChange { get; set; }
    public double Delay { get; set; }
    public double? MissingSignalOfferAfter { get; set; }
    public bool AfterTouchdown { get; set; }
    public double AfterTouchdownSeconds { get; set; }
    public bool AfterFlightOnly { get; set; }
    public string AfterChecklist { get; set; } = "";
    public bool AfterCompleted { get; set; } = true;
    public List<string> ReadFirst { get; set; } = [];
    public bool RearmOnGoAround { get; set; }
    public bool VoiceInPhase { get; set; }
    public string VoicePhrase { get; set; } = "";

    public bool HasVoice => Start is ChecklistStart.Voice or ChecklistStart.VoiceOrAutomatic ||
        VoiceInPhase || !string.IsNullOrWhiteSpace(VoicePhrase);
    public bool HasTelemetry => Start is ChecklistStart.Automatic or ChecklistStart.Offer or ChecklistStart.VoiceOrAutomatic;

    internal bool UsesBaseFlow => HasTelemetry && !HasVoice;

    public TriggerDefinition ToTrigger(TriggerDefinition? baseline = null) => new()
    {
        Phases = HasTelemetry ? [.. Phases] : [],
        ExpiresOn = [.. ExpiresOn],
        When = When,
        Requires = Requires,
        HoldSeconds = Delay,
        MissingSignalOfferAfter = HasTelemetry ? MissingSignalOfferAfter : null,
        OnChange = OnChange,
        AutoStart = Start is ChecklistStart.Automatic or ChecklistStart.VoiceOrAutomatic,
        AfterChecklist = AfterChecklist,
        AfterCompleted = AfterCompleted,
        AfterFlightOnly = AfterFlightOnly,
        ReadFirst = [.. ReadFirst],
        // Profiles saved before the separate touchdown delay had only the checkbox.
        AfterTouchdownSeconds = baseline?.WaitForRunwayExit == true ? baseline.AfterTouchdownSeconds :
            AfterTouchdownSeconds > 0 ? AfterTouchdownSeconds : AfterTouchdown ? double.Epsilon : 0,
        WaitForRunwayExit = baseline?.WaitForRunwayExit == true,
        RearmOnGoAround = RearmOnGoAround,
        FlowPhrases = [.. baseline?.FlowPhrases ?? []],
        FlowPhases = [.. baseline?.FlowPhases ?? []],
        FlowAfterFlight = baseline?.FlowAfterFlight == true,
        CustomTiming = true
    };
}

public static class CustomTiming
{
    public static AircraftProfile CopyForPreview(AircraftProfile profile)
    {
        var copy = System.Text.Json.JsonSerializer.Deserialize<AircraftProfile>(
            System.Text.Json.JsonSerializer.Serialize(profile, AircraftProfile.Json), AircraftProfile.Json)!;
        for (int i = 0; i < copy.Checklists.Count; i++)
            copy.Checklists[i].Trigger = profile.TimingTrigger(profile.Checklists[i], "");
        return copy;
    }

    public static IReadOnlyList<string> Validate(AircraftProfile profile, TimingPreset? preset)
    {
        if (preset is null || string.IsNullOrWhiteSpace(preset.Name) || preset.Name.Length > 64 || preset.Rules is null)
            return ["Profile name and rule collection are required."];
        if (preset.BaseTiming is not ("" or "tandir")) return ["Unknown base timing."];
        var lists = profile.Checklists.ToDictionary(list => list.Id);
        var aliases = new HashSet<string>(StringComparer.Ordinal);
        var dependencies = new Dictionary<string, List<string>>();
        var errors = new List<string>();
        foreach (var (id, rule) in preset.Rules)
        {
            if (!lists.ContainsKey(id) || rule is null || rule.Phases is null || rule.ExpiresOn is null ||
                rule.AfterChecklist is null || rule.ReadFirst is null || rule.VoicePhrase is null)
            {
                errors.Add($"{id}: incomplete checklist rule.");
                continue;
            }
            if (!Enum.IsDefined(rule.Start) || !double.IsFinite(rule.Delay) || rule.Delay is < 0 or > 3600 ||
                !double.IsFinite(rule.AfterTouchdownSeconds) || rule.AfterTouchdownSeconds < 0 ||
                rule.Phases.Concat(rule.ExpiresOn).Any(phase => !Enum.IsDefined(phase) || phase == FlightPhase.Unknown))
                errors.Add($"{id}: invalid mode, phase or delay (0–3600 s).");
            if (rule.MissingSignalOfferAfter is { } fallback && (!double.IsFinite(fallback) || fallback is < 0 or > 3600 || rule.When is null))
                errors.Add($"{id}: missing-signal offer needs a condition and a wait between 0 and 3600 seconds.");
            if ((rule.HasTelemetry || rule.HasVoice && rule.VoiceInPhase) && rule.Phases.Count == 0)
                errors.Add($"{id}: select a flight phase.");
            if (rule.Phases.Intersect(rule.ExpiresOn).Any())
                errors.Add($"{id}: a phase cannot both start and expire the checklist.");
            if (rule.OnChange && rule.When is null || rule.When is { } condition && !ValidCondition(profile, condition) ||
                rule.Requires is { } required && !ValidCondition(profile, required))
                errors.Add($"{id}: invalid condition or unreadable signal.");
            if (rule.AfterChecklist.Length > 0 && !lists.ContainsKey(rule.AfterChecklist) ||
                rule.ReadFirst.Any(prerequisite => prerequisite is null || !lists.ContainsKey(prerequisite)))
                errors.Add($"{id}: unknown prerequisite checklist.");
            if (!rule.HasVoice || string.IsNullOrWhiteSpace(rule.VoicePhrase)) continue;
            var phrase = VoiceCommands.Normalize(rule.VoicePhrase);
            if (!phrase.Contains(' ') || phrase.Length > 100 || !aliases.Add(phrase) ||
                VoiceCommands.Vocabulary(null).Contains(phrase) ||
                profile.Checklists.SelectMany(list => list.Items).SelectMany(VoiceCommands.AcceptedFor).Any(x => VoiceCommands.Normalize(x) == phrase) ||
                profile.Checklists.Where(list => list.Id != id).SelectMany(VoiceCommands.NamesFor).Any(x => VoiceCommands.Normalize(x) == phrase) ||
                profile.Checklists.Where(list => !preset.Rules.TryGetValue(list.Id, out var other) || other?.UsesBaseFlow == true)
                    .SelectMany(list => (list.NormalTrigger ?? list.Trigger)?.FlowPhrases.Concat(list.Timings.Values.SelectMany(t => t.FlowPhrases)) ?? [])
                    .Any(x => VoiceCommands.Normalize(x) == phrase))
                errors.Add($"{id}: use a unique command of at least two words that does not match an answer or control command.");
        }
        string baseTiming = profile.SupportsTiming(preset.BaseTiming) ? preset.BaseTiming : "";
        foreach (var (id, list) in lists)
        {
            var baseline = profile.TimingTrigger(list, baseTiming);
            bool custom = preset.Rules.TryGetValue(id, out var rule);
            var after = custom ? rule?.AfterChecklist : baseline?.AfterChecklist;
            var before = baseTiming == "tandir" ? (custom ? rule?.ReadFirst : baseline?.ReadFirst) ?? [] : [];
            dependencies[id] = string.IsNullOrEmpty(after) ? [.. before] : [after, .. before];
        }
        var visiting = new HashSet<string>();
        var checkedIds = new HashSet<string>();
        bool HasCycle(string id)
        {
            if (checkedIds.Contains(id) || !dependencies.TryGetValue(id, out var prerequisites)) return false;
            if (!visiting.Add(id)) return true;
            bool cycle = prerequisites.Any(HasCycle);
            visiting.Remove(id);
            if (!cycle) checkedIds.Add(id);
            return cycle;
        }
        foreach (var id in lists.Keys)
            if (HasCycle(id)) errors.Add($"{id}: circular checklist dependency.");
        return errors;
    }

    private static bool ValidCondition(AircraftProfile profile, Condition condition) =>
        condition is not null && condition.WellFormed() && (condition.Signal is { } name
            ? profile.HasSignal(name) && double.IsFinite(condition.Value) && double.IsFinite(condition.Tolerance) &&
              condition.Tolerance >= 0 && (condition.Value2 is not { } end || double.IsFinite(end) && end >= condition.Value)
            : (condition.All ?? condition.Any)!.All(child => ValidCondition(profile, child)));
}
