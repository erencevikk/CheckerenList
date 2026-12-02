using System.Text.Json;
using System.Text.Json.Serialization;

namespace CheckerenList.Core;

public sealed class AircraftProfile
{
    public int Schema { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Version { get; set; } = "0.1";
    public string Name { get; set; } = "";
    public string Developer { get; set; } = "";
    public string Variant { get; set; } = "";
    /// <summary>Where the checklist wording came from.</summary>
    public string Source { get; set; } = "";
    public string License { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<MatchRule> Match { get; set; } = [];
    public Dictionary<string, SignalDefinition> Signals { get; set; } = [];
    public List<ChecklistDefinition> Checklists { get; set; } = [];
    /// <summary>A shared checklist file in the "checklists" folder next to the profile. The profile then only
    /// says where each value is read; whatever it cannot read stays with the pilot.</summary>
    public string ChecklistsFrom { get; set; } = "";

    [JsonIgnore] public string FilePath { get; set; } = "";
    public override string ToString() => Name;

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static AircraftProfile ParseFile(string file) => Parse(File.ReadAllText(file), Path.GetDirectoryName(file));

    public static AircraftProfile Parse(string json, string? folder = null)
    {
        var profile = JsonSerializer.Deserialize<AircraftProfile>(json, Json) ?? throw new InvalidDataException("Empty profile");
        if (profile.ChecklistsFrom.Length > 0)
        {
            if (folder is null || Path.GetFileName(profile.ChecklistsFrom) != profile.ChecklistsFrom)
                throw new InvalidDataException("checklistsFrom must name a file in the checklists folder");
            var shared = JsonSerializer.Deserialize<ChecklistSet>(File.ReadAllText(Path.Combine(folder, "checklists", profile.ChecklistsFrom)), Json)
                         ?? throw new InvalidDataException("Empty checklist file");
            profile.Checklists = shared.Checklists;
            if (profile.Source.Length == 0) profile.Source = shared.Source;
            profile.KeepReadable();
        }
        var errors = profile.Validate();
        if (errors.Count > 0) throw new InvalidDataException(string.Join("; ", errors));
        return profile;
    }

    /// <summary>Removes every reading this profile has no source for, so those items wait for the pilot.</summary>
    private void KeepReadable()
    {
        bool Readable(Condition? c) => c is not null && c.SignalNames().All(n => Signals.ContainsKey(n) || KnownStandard(n));
        foreach (var list in Checklists)
        {
            list.NormalTrigger = list.Trigger;
            // A chosen timing asks for several things at once. What this aircraft cannot read is left out of it;
            // if nothing is left, it waits the long fallback time, or does not come by itself at all.
            foreach (var timing in list.Timings.Values)
            {
                timing.Requires = Prune(timing.Requires);
                if (timing.When is null) continue;
                timing.When = Prune(timing.When);
                if (timing.When is not null) continue;
                if (timing.HoldWithoutWhen > 0) { timing.HoldSeconds = timing.HoldWithoutWhen; timing.OnChange = false; }
                else timing.Phases = [];
            }

            if (list.Trigger is { When: not null } trigger && !Readable(trigger.When))
            {
                trigger.When = null;
                // Without its condition a trigger would fire at the wrong moment: offer by hand only. Where the
                // phase and the remaining requirement are enough, wait much longer instead.
                if (!trigger.WhenOptional) trigger.Phases = [];
                else trigger.HoldSeconds = Math.Max(trigger.HoldSeconds, 25);
                if (trigger.OfferOnlyWithoutWhen) { trigger.AutoStart = false; trigger.HoldSeconds = Math.Max(trigger.HoldSeconds, 30); }
            }
            if (list.Trigger is { Requires: not null } needs && !Readable(needs.Requires))
            {
                needs.Requires = null;
                needs.Phases = [];
            }
            foreach (var item in list.Items)
            {
                if (!Readable(item.Verify)) item.Verify = null;
                if (!Readable(item.Guard)) item.Guard = null;
                foreach (var option in item.Options)
                    if (!Readable(option.When)) option.When = null;
            }
        }
    }

    private Condition? Prune(Condition? c)
    {
        if (c is null) return null;
        if (c.Signal is { Length: > 0 } name) return Signals.ContainsKey(name) || KnownStandard(name) ? c : null;
        var all = c.All?.Select(Prune).OfType<Condition>().ToList();
        var any = c.Any?.Select(Prune).OfType<Condition>().ToList();
        var kept = all ?? any ?? [];
        return kept.Count switch { 0 => null, 1 => kept[0], _ => new Condition { All = all, Any = any } };
    }

    /// <summary>Chooses the timing of the checklists; an empty or unknown name is the normal one.</summary>
    public void UseTiming(string name)
    {
        bool chosen = false;
        foreach (var list in Checklists)
        {
            list.NormalTrigger ??= list.Trigger;
            // The extra values these timings rest on come from MSFS only.
            bool other = name.Length > 0 && Signals.Values.Any(s => s.Msfs is not null) && list.Timings.ContainsKey(name);
            list.Trigger = other ? list.Timings[name] : list.NormalTrigger;
            chosen |= other;
        }
        Timing = chosen ? name : "";
    }

    [JsonIgnore] public string Timing { get; private set; } = "";

    /// <summary>Readings that must not raise a "that looks different" warning under the chosen timing: the flap
    /// lever read through the standard index, which a flight showed to differ although the lever was right.</summary>
    public bool Quiet(Condition condition) => Timing == "tandir" && condition.SignalNames().Any(name =>
        name == "a32x.flaps" && Signals.GetValueOrDefault(name)?.Msfs?.Var.StartsWith("L:") != true);

    public List<string> Validate()
    {
        List<string> errors = [];
        if (Schema != 1) errors.Add("unsupported schema " + Schema);
        if (Id.Length == 0 || Name.Length == 0) errors.Add("id and name are required");
        if (Checklists.Count == 0) errors.Add("no checklists");
        if (Checklists.GroupBy(c => c.Id).Any(g => g.Count() > 1)) errors.Add("duplicate checklist id");
        foreach (var list in Checklists)
        {
            if (list.Items.Count == 0) errors.Add(list.Id + ": no items");
            if (list.Items.GroupBy(i => i.Id).Any(g => g.Count() > 1)) errors.Add(list.Id + ": duplicate item id");
            foreach (var item in list.Items)
            {
                if (item.Id.Length == 0 || item.Challenge.Length == 0 || item.Response.Length == 0)
                    errors.Add(list.Id + ": item needs id, challenge and response");
                if (item.Verify is not null && item.Options.Count > 0) errors.Add($"{list.Id}.{item.Id}: use verify or options, not both");
                // Every accepted word has to say which answer it means.
                if (item.Options.Count > 0 && item.Accept.Count > 0)
                    errors.Add($"{list.Id}.{item.Id}: with options, put accepted words on the options");
                foreach (var shared in item.Options.SelectMany((o, n) => o.Accept.Prepend(o.Response).Select(w => (Word: VoiceCommands.Normalize(w), Option: n)))
                             .GroupBy(x => x.Word).Where(g => g.Select(x => x.Option).Distinct().Count() > 1))
                    errors.Add($"{list.Id}.{item.Id}: '{shared.Key}' fits more than one option");
                foreach (var name in (item.Verify?.SignalNames() ?? []).Concat(item.Guard?.SignalNames() ?? [])
                             .Concat(item.Options.SelectMany(o => o.When?.SignalNames() ?? [])))
                    if (!Signals.ContainsKey(name) && !KnownStandard(name)) errors.Add($"{list.Id}.{item.Id}: unknown signal {name}");
                if (item.Options.Any(o => o.Response.Length == 0 || o.When?.WellFormed() == false) || item.Guard?.WellFormed() == false)
                    errors.Add($"{list.Id}.{item.Id}: malformed option or guard");
                foreach (var phrase in item.Accept.Prepend(item.Response).Concat(item.Options.SelectMany(o => o.Accept.Prepend(o.Response))))
                    if (VoiceCommands.IsControlPhrase(phrase)) errors.Add($"{list.Id}.{item.Id}: '{phrase}' is a voice command");
                if (item.Verify is { } condition && !condition.WellFormed()) errors.Add($"{list.Id}.{item.Id}: malformed condition");
            }
            foreach (var name in list.Trigger?.When?.SignalNames() ?? [])
                if (!Signals.ContainsKey(name) && !KnownStandard(name)) errors.Add($"{list.Id}.trigger: unknown signal {name}");
            if (list.Trigger?.When is { } when && !when.WellFormed()) errors.Add($"{list.Id}.trigger: malformed condition");
            foreach (var name in list.Trigger?.Requires?.SignalNames() ?? [])
                if (!Signals.ContainsKey(name) && !KnownStandard(name)) errors.Add($"{list.Id}.trigger: unknown signal {name}");
            if (list.Trigger?.Requires is { } requires && !requires.WellFormed()) errors.Add($"{list.Id}.trigger: malformed requirement");
            if (list.Trigger is { FlowPhrases.Count: > 0 } flow)
            {
                if (flow.FlowPhases.Count == 0) errors.Add($"{list.Id}.trigger: flow phrase without a flight phase");
                foreach (var phrase in flow.FlowPhrases)
                {
                    if (VoiceCommands.IsControlPhrase(phrase) || VoiceCommands.ParseChecklist(phrase, this) is not null)
                        errors.Add($"{list.Id}.trigger: '{phrase}' is already a command");
                    // The same sentence may serve two lists only where the flight phase tells them apart.
                    if (Checklists.Any(other => other != list && other.Trigger is { } o &&
                            o.FlowPhrases.Any(p => VoiceCommands.Normalize(p) == VoiceCommands.Normalize(phrase)) &&
                            o.FlowPhases.Intersect(flow.FlowPhases).Any()))
                        errors.Add($"{list.Id}.trigger: '{phrase}' would mean two checklists in one phase");
                }
            }
            if (list.Trigger is { AfterChecklist.Length: > 0 } chained && Checklists.All(c => c.Id != chained.AfterChecklist))
                errors.Add($"{list.Id}.trigger: unknown checklist {chained.AfterChecklist}");
        }
        return errors;
    }

    private static bool KnownStandard(string name) =>
        typeof(Sig).GetFields().Any(f => f.GetRawConstantValue() as string == name);
}

public sealed class ChecklistSet
{
    public string Source { get; set; } = "";
    /// <summary>What each shared signal name must mean, for whoever writes a new mapping.</summary>
    public Dictionary<string, string> SignalContract { get; set; } = [];
    public List<ChecklistDefinition> Checklists { get; set; } = [];
}

/// <summary>All given fields must match; within one field any listed value is enough.</summary>
public sealed class MatchRule
{
    public List<string> Sims { get; set; } = [];
    public List<string> PathContains { get; set; } = [];
    public List<string> TitleContains { get; set; } = [];
    public List<string> ModelContains { get; set; } = [];
    public List<string> Icao { get; set; } = [];
    public List<string> AuthorContains { get; set; } = [];
    public List<string> Exclude { get; set; } = [];
    public int Score { get; set; } = 50;
}

public sealed class SignalDefinition
{
    public string Label { get; set; } = "";
    public MsfsSignal? Msfs { get; set; }
    public XPlaneSignal? Xplane { get; set; }
    /// <summary>Where the variable name was found. Names are never guessed.</summary>
    public string Evidence { get; set; } = "";
    /// <summary>Simulator ids for which a live cockpit test confirmed the mapping.</summary>
    public List<string> VerifiedOn { get; set; } = [];

    public string Mapping(SimKind sim) => sim == SimKind.XPlane12
        ? Xplane is null ? "" : Xplane.Dataref + (Xplane.Index is { } i ? $"[{i}]" : "") +
            (Xplane.Scale == 1 ? "" : FormattableString.Invariant($"*{Xplane.Scale}"))
        : Msfs is null ? "" : Msfs.Var + " (" + Msfs.Unit + ")" +
            (Msfs.Offset == 0 ? "" : FormattableString.Invariant($"{Msfs.Offset:+0.##;-0.##}"));
}

public sealed class MsfsSignal
{
    public string Var { get; set; } = "";
    public string Unit { get; set; } = "number";
    /// <summary>Added to the raw value (Fenix landing light: retract 0, off 1, on 2 becomes -1, 0, 1).</summary>
    public double Offset { get; set; }
    /// <summary>A push button that is only 1 while held down: read on every change and remembered briefly.</summary>
    public bool Momentary { get; set; }
}

public sealed class XPlaneSignal
{
    public string Dataref { get; set; } = "";
    public int? Index { get; set; }
    public double Scale { get; set; } = 1;
}

public sealed class ChecklistDefinition
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string TitleTr { get; set; } = "";
    public string AudioId { get; set; } = "";
    public TriggerDefinition? Trigger { get; set; }
    /// <summary>Other timings the pilot may choose in the settings, by name; each replaces Trigger entirely.</summary>
    public Dictionary<string, TriggerDefinition> Timings { get; set; } = [];
    [JsonIgnore] public TriggerDefinition? NormalTrigger { get; set; }
    public List<ChecklistItem> Items { get; set; } = [];
    public override string ToString() => Title;
}

public sealed class TriggerDefinition
{
    /// <summary>Flight phases in which the checklist may become ready.</summary>
    public List<FlightPhase> Phases { get; set; } = [];
    public Condition? When { get; set; }
    public double HoldSeconds { get; set; } = 5;
    /// <summary>Reaching one of these makes the checklist too late to start or continue by itself.</summary>
    public List<FlightPhase> ExpiresOn { get; set; } = [];
    public bool AutoStart { get; set; }
    public bool RearmOnGoAround { get; set; }
    /// <summary>Only after a flight has ended (for example the parking checklist).</summary>
    public bool AfterFlightOnly { get; set; }
    /// <summary>The checklist may still be offered by phase when this aircraft cannot read the condition.</summary>
    public bool WhenOptional { get; set; }
    /// <summary>With <see cref="WhenOptional"/>: an aircraft that cannot read the condition only says "ready".</summary>
    public bool OfferOnlyWithoutWhen { get; set; }
    /// <summary>The condition must be seen false first: the switch has to be moved, not merely be there.</summary>
    public bool OnChange { get; set; }
    /// <summary>Must also be true; unlike <see cref="When"/> it does not need to change.</summary>
    public Condition? Requires { get; set; }
    /// <summary>Only after this checklist has been started (or finished, with AfterCompleted).</summary>
    public string AfterChecklist { get; set; } = "";
    /// <summary>Checklists that must come before this one: when this one's moment arrives and they are still
    /// unread, they are due first.</summary>
    public List<string> ReadFirst { get; set; } = [];
    public bool AfterCompleted { get; set; }
    /// <summary>Seconds that must have passed since touchdown.</summary>
    public double AfterTouchdownSeconds { get; set; }
    /// <summary>What the pilot says when the flow before this checklist is done ("cabin report received").
    /// It reports that the moment has come; it never rereads or interrupts a checklist.</summary>
    public List<string> FlowPhrases { get; set; } = [];
    /// <summary>In a chosen timing only: the wait to use when this aircraft cannot read anything the condition
    /// asks for. 0: it then never comes by itself.</summary>
    public double HoldWithoutWhen { get; set; }
    /// <summary>The flight phases in which that sentence means this checklist.</summary>
    public List<FlightPhase> FlowPhases { get; set; } = [];
    /// <summary>While parked, the sentence counts only once a flight has ended.</summary>
    public bool FlowAfterFlight { get; set; }
}

public sealed class ChecklistItem
{
    public string Id { get; set; } = "";
    /// <summary>Spoken question, for example "Parking brake?".</summary>
    public string Challenge { get; set; } = "";
    /// <summary>Spoken answer, for example "Set".</summary>
    public string Response { get; set; } = "";
    public string ChallengeAudio { get; set; } = "";
    public string ResponseAudio { get; set; } = "";
    /// <summary>Extra phrases (any language) that confirm this item by voice.</summary>
    public List<string> Accept { get; set; } = [];
    /// <summary>Null for items that need the pilot's own judgement.</summary>
    public Condition? Verify { get; set; }
    /// <summary>For lines the paper checklist leaves blank: the copilot says whichever answer the cockpit shows.</summary>
    public List<ResponseOption> Options { get; set; } = [];
    /// <summary>Never closes an item; only warns when the pilot confirms although this is clearly not so.</summary>
    public Condition? Guard { get; set; }
    public string Note { get; set; } = "";
}

public sealed class ResponseOption
{
    public string Response { get; set; } = "";
    public string ResponseAudio { get; set; } = "";
    public List<string> Accept { get; set; } = [];
    public Condition? When { get; set; }
}

public sealed class Condition
{
    public string? Signal { get; set; }
    public string Op { get; set; } = "eq";
    public double Value { get; set; }
    public double? Value2 { get; set; }
    public double Tolerance { get; set; } = 0.01;
    public List<Condition>? All { get; set; }
    public List<Condition>? Any { get; set; }

    public static Condition Of(string signal, string op, double value) => new() { Signal = signal, Op = op, Value = value };

    public IEnumerable<string> SignalNames()
    {
        if (Signal is { Length: > 0 }) yield return Signal;
        foreach (var child in (All ?? []).Concat(Any ?? []))
            foreach (var name in child.SignalNames()) yield return name;
    }

    public bool WellFormed()
    {
        int forms = (Signal is { Length: > 0 } ? 1 : 0) + (All is { Count: > 0 } ? 1 : 0) + (Any is { Count: > 0 } ? 1 : 0);
        if (forms != 1) return false;
        if (Signal is not null)
            return Op is "eq" or "ne" or "gt" or "ge" or "lt" or "le" || (Op == "between" && Value2 is not null);
        return (All ?? Any)!.All(c => c.WellFormed());
    }
}
