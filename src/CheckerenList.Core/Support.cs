using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CheckerenList.Core;

public enum VoiceCommandKind { None, Confirm, Repeat, Hold, Resume, Undo, Skip, Start, Restart }

/// <summary>How much the pilot's words have to match. Relaxed is the default.</summary>
public enum VoiceStrictness { Relaxed, Normal, Strict }

public static class VoiceCommands
{
    private static readonly Dictionary<VoiceCommandKind, string[]> Phrases = new()
    {
        [VoiceCommandKind.Repeat] = ["repeat", "say again", "repeat item", "tekrarla", "tekrar"],
        [VoiceCommandKind.Hold] = ["hold", "hold checklist", "stand by", "standby", "wait", "bekle"],
        [VoiceCommandKind.Resume] = ["continue", "resume", "resume checklist", "devam", "devam et"],
        [VoiceCommandKind.Undo] = ["undo", "go back", "previous", "geri al"],
        [VoiceCommandKind.Skip] = ["skip", "skip item", "pass", "atla"],
        [VoiceCommandKind.Start] = ["start checklist", "start the checklist", "run checklist", "begin checklist", "request checklist", "checklist başlat"],
        // The whole phrase on purpose: it throws away the progress made so far.
        [VoiceCommandKind.Restart] = ["restart checklist"]
    };
    /// <summary>Accepted on every item. Words such as "on", "off" or "set" count only where the item lists them,
    /// so saying "off" can never confirm an item whose answer is "on".</summary>
    public static readonly string[] UniversalConfirms = ["checked", "confirmed", "kontrol edildi", "onaylandı"];

    /// <summary>"Standby" is also a switch position (transponder). On an item that lists it, it is the answer;
    /// everywhere else it still means "hold". "Hold" always works.</summary>
    private static readonly string[] SharedWithAnswers = ["standby", "stand by"];

    public static bool IsControlPhrase(string phrase) => !SharedWithAnswers.Contains(Normalize(phrase)) &&
        Phrases.Values.Any(list => list.Any(p => Normalize(p) == Normalize(phrase)));

    public static string Normalize(string text)
    {
        var b = new StringBuilder();
        bool space = true;
        foreach (char raw in text.Replace('I', 'i').Replace('İ', 'i'))
        {
            char c = char.ToLower(raw, CultureInfo.InvariantCulture);
            if (char.IsLetterOrDigit(c)) { b.Append(c); space = false; }
            else if (!space) { b.Append(' '); space = true; }
        }
        return b.ToString().TrimEnd();
    }

    /// <summary>
    /// The whole utterance must equal a known phrase. A word buried inside a longer sentence (radio calls,
    /// talking to someone) never counts.
    /// </summary>
    public static VoiceCommandKind Parse(string utterance, ChecklistItem? current)
    {
        string said = Normalize(utterance);
        if (said.Length == 0) return VoiceCommandKind.None;
        if (current is not null && SharedWithAnswers.Contains(said) && AcceptedFor(current).Any(p => Normalize(p) == said))
            return VoiceCommandKind.Confirm;
        foreach (var (kind, phrases) in Phrases)
            if (phrases.Any(p => Normalize(p) == said)) return kind;
        if (current is not null && (AcceptedFor(current).Any(p => Normalize(p) == said)
            || NumericReadbacks.Matches(current.Readback, utterance))) return VoiceCommandKind.Confirm;
        return VoiceCommandKind.None;
    }

    /// <summary>General confirmations are pilot attestations. Only a named option reports a specific position.</summary>
    public static IEnumerable<string> AcceptedFor(ChecklistItem item) => item.Options.Count > 0
        ? item.Options.SelectMany(o => o.Accept.Prepend(o.Response)).Concat(UniversalConfirms)
        : item.Accept.Prepend(item.Response).Concat(UniversalConfirms);

    private static readonly HashSet<string> NegativeOrHoldWords = new(StringComparer.Ordinal)
    {
        "no", "not", "negative", "cancel", "abort", "wait", "stop", "hold",
        "hayir", "hayır", "yok", "iptal", "dur", "bekle", "degil", "değil"
    };

    private static readonly (string Expected, string[] Opposites)[] OppositeGroups =
    [
        ("on", ["off", "all off", "cut off", "cutoff"]),
        ("off", ["on", "all on"]),
        ("up", ["down", "gear down"]),
        ("down", ["up", "gear up"]),
        ("armed", ["disarm", "disarmed", "not armed"]),
        ("disarm", ["arm", "armed"]),
        ("set", ["released", "release", "not set"]),
        ("released", ["set", "parking brake set"]),
        ("closed", ["open"]),
        ("normal", ["abnormal"]),
    ];

    /// <summary>
    /// Flexible confirmation for default voice mode: accepts any non-empty utterance for an active item
    /// unless it is a control command, a clear refusal/negative word, or an explicit opposite position.
    /// </summary>
    public static bool IsFlexibleConfirm(string utterance, ChecklistItem? item, bool allowUnknown = false)
    {
        if (item is null) return false;
        if (Parse(utterance, item) is var parsed && parsed != VoiceCommandKind.None)
            return parsed == VoiceCommandKind.Confirm;
        string clean = Normalize(utterance.Replace("[unk]", " "));
        if (clean.Length == 0) return allowUnknown && utterance.Contains("[unk]", StringComparison.Ordinal);
        if (Refuses(clean, item)) return false;
        var words = clean.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var expected = ResponsesFor(item).Select(Normalize).ToHashSet(StringComparer.Ordinal);
        if (expected.Count == 1)
        {
            string only = expected.First();
            foreach (var (target, opposites) in OppositeGroups)
            {
                if (only == target || only.EndsWith(" " + target, StringComparison.Ordinal))
                {
                    if (opposites.Any(opp => clean == opp || words.Contains(opp)))
                        return false;
                }
            }
        }
        return true;
    }

    private static readonly string[] CommandWords = ["skip", "repeat", "undo", "restart", "again", "previous", "checklist"];

    /// <summary>
    /// Relaxed mode: whatever was said with the key held confirms the open item, except a command or a refusal.
    /// Returns what to answer with, or null. When the cockpit already agrees the words do not matter; when it
    /// does not, the answer still goes through the usual mismatch warning.
    /// </summary>
    public static string? RelaxedAnswer(string utterance, ChecklistItem item, bool cockpitAgrees, double seconds)
    {
        string said = utterance.Replace("[unk]", " ");
        var parsed = Parse(said, item);
        if (parsed is not (VoiceCommandKind.None or VoiceCommandKind.Confirm) || Refuses(said, item)) return null;
        string? inside = AnswerInside(said, item);
        if (parsed == VoiceCommandKind.None && inside is null &&
            Normalize(said).Split(' ').Any(CommandWords.Contains)) return null;
        // A cough or a half-pressed key is not an answer.
        if (OnlyNoise(utterance) && seconds < 0.5) return null;
        if (NumericReadbacks.Parse(item.Readback, said) is not null) return said.Trim();
        if (cockpitAgrees) return "checked";
        return parsed == VoiceCommandKind.Confirm ? said.Trim() : inside ?? "checked";
    }

    /// <summary>A refusal or "wait". The "no" of "landing no blue", or of a cut-off "takeoff no", belongs to the answer.</summary>
    public static bool Refuses(string utterance, ChecklistItem item)
    {
        string rest = " " + Normalize(utterance.Replace("[unk]", " ")) + " ";
        var fragments = new List<string>();
        foreach (var phrase in AcceptedFor(item))
        {
            var words = Normalize(phrase).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!words.Any(NegativeOrHoldWords.Contains)) continue;
            for (int length = words.Length; length >= 2; length--)
                for (int from = 0; from + length <= words.Length; from++)
                    fragments.Add(string.Join(' ', words, from, length));
        }
        foreach (var fragment in fragments.OrderByDescending(f => f.Length))
            rest = rest.Replace(" " + fragment + " ", " ");
        return rest.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(NegativeOrHoldWords.Contains);
    }

    /// <summary>One of the item's answers is in there whole, whatever else was heard around it.</summary>
    public static string? AnswerInside(string utterance, ChecklistItem item)
    {
        string said = " " + Normalize(utterance.Replace("[unk]", " ")) + " ";
        return AcceptedFor(item).Select(Normalize).Where(p => p.Length > 0 && said.Contains(" " + p + " ", StringComparison.Ordinal))
            .OrderByDescending(p => p.Length).FirstOrDefault();
    }

    /// <summary>Hesitation and noise: enough to confirm in the relaxed mode only when it lasted.</summary>
    public static bool OnlyNoise(string utterance) =>
        Normalize(utterance.Replace("[unk]", " ")).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => w is "uh" or "um");

    private static IEnumerable<string> ResponsesFor(ChecklistItem item) =>
        item.Options.Count > 0 ? item.Options.Select(option => option.Response) : [item.Response];

    public static string? CorrectedAnswer(string transcript, ChecklistItem? item)
    {
        if (item is null) return null;
        string heard = Normalize(transcript);
        if (heard.Length == 0 || IsControlPhrase(heard) ||
            AcceptedFor(item).Any(phrase => Normalize(phrase) == heard) || NumericReadbacks.Matches(item.Readback, transcript))
            return null;

        var expected = ChecklistSpeechVariants.For(item).Where(c => c.Heard == heard)
            .Select(c => c.Answer).Distinct().Take(2).ToArray();
        return expected.Length switch
        {
            0 => ReadbackSpeechVariants.Correct(item.Readback, transcript),
            1 => expected[0],
            _ => null
        };
    }

    /// <summary>
    /// Opposite answers and sound-alikes. A restricted recogniser forces what it hears onto the closest word it
    /// knows (measured: "off" came out as "on"), so it needs these as competitors. They never confirm anything
    /// unless the item itself lists them.
    /// </summary>
    private static readonly string[] Decoys =
    [
        "on", "off", "up", "down", "set", "zero", "of", "own", "one", "nine", "no", "now", "not", "yes", "negative",
        "uh", "um", "ah", "oh", "a", "the", "and", "okay", "roger", "arm", "arms", "more", "form", "own up",
        // Radio words: "taxi via alpha bravo" was measured to come out as "auto".
        "taxi", "via", "alpha", "bravo",
        // Measured: "reset checklist" and "we start the checklist" came out as "restart checklist".
        "reset", "we", "we start"
    ];

    /// <summary>The spoken names accepted for a checklist.</summary>
    public static IEnumerable<string> NamesFor(ChecklistDefinition list)
    {
        string baseName = list.Title + " checklist";
        yield return baseName;
        yield return "start " + baseName;
        yield return "request " + baseName;
        yield return "run " + baseName;
        yield return "read " + baseName;
        // "Securing the aircraft checklist" can also be requested by its bare title or short checklist name.
        int the = list.Title.IndexOf(" the ", StringComparison.OrdinalIgnoreCase);
        if (the > 0)
        {
            string shortName = list.Title[..the] + " checklist";
            yield return shortName;
            yield return "start " + shortName;
            yield return "request " + shortName;
            yield return list.Title;
        }
    }

    /// <summary>The checklist the pilot asked for by name. The whole utterance must be that name.</summary>
    public static ChecklistDefinition? ParseChecklist(string utterance, AircraftProfile? profile)
    {
        string said = Normalize(utterance);
        return said.Length == 0 ? null : profile?.Checklists.FirstOrDefault(c => NamesFor(c).Any(n => Normalize(n) == said));
    }

    private static readonly HashSet<string> CallFillers = new(StringComparer.Ordinal)
    {
        "start", "request", "run", "read", "begin", "set", "the", "a", "of", "to", "okay", "uh", "um"
    };

    /// <summary>Relaxed mode: the checklist whose title is somewhere in the sentence ("set after start").
    /// Without the word "checklist" only filler words may surround it, so "parking brake set" opens nothing.</summary>
    public static ChecklistDefinition? TitleInside(string utterance, AircraftProfile? profile)
    {
        string said = " " + Normalize(utterance.Replace("[unk]", " ")) + " ";
        bool asks = AsksForChecklist(utterance);
        return profile?.Checklists
            .Select(list => (list, title: Normalize(list.Title)))
            .Where(x => said.Contains(" " + x.title + " ", StringComparison.Ordinal) && (asks ||
                said.Replace(" " + x.title + " ", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries).All(CallFillers.Contains)))
            .OrderByDescending(x => x.title.Length).Select(x => x.list).FirstOrDefault();
    }

    /// <summary>Relaxed mode: "checklist" anywhere, or nothing but "start".</summary>
    public static bool AsksForChecklist(string utterance)
    {
        var words = Normalize(utterance.Replace("[unk]", " ")).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Contains("checklist") || words is ["start"];
    }

    /// <summary>The words the relaxed mode listens for between checklists.</summary>
    public static IEnumerable<string> LooseStartPhrases(AircraftProfile? profile) =>
        new[] { "start", "checklist" }.Concat(profile?.Checklists.Select(c => c.Title) ?? []);

    /// <summary>The checklists whose flow sentence this is. The whole utterance must be that sentence.</summary>
    public static IEnumerable<ChecklistDefinition> ParseFlow(string utterance, AircraftProfile? profile)
    {
        string said = Normalize(utterance);
        return said.Length == 0 ? [] : profile?.Checklists.Where(c => c.Trigger?.FlowPhrases.Any(p => Normalize(p) == said) == true) ?? [];
    }

    /// <param name="flows">Flow sentences that mean something right now; the others stay out of the grammar.</param>
    public static IEnumerable<string> Vocabulary(ChecklistItem? current, AircraftProfile? profile = null,
        IEnumerable<ChecklistDefinition>? flows = null, bool contextualDecoys = true) =>
        Phrases.Values.SelectMany(x => x).Concat(current is null ? [] : AcceptedFor(current))
            .Concat(current is null ? [] : ObservedTranscriptVocabulary(current))
            .Concat(NumericReadbacks.Vocabulary(current?.Readback ?? NumericReadback.None))
            .Concat(contextualDecoys ? DecoysFor(current) : Decoys)
            .Concat(profile?.Checklists.SelectMany(NamesFor) ?? [])
            .Concat(flows?.SelectMany(c => c.Trigger!.FlowPhrases) ?? [])
            .Select(Normalize).Where(x => x.Length > 0).Distinct();

    private static IEnumerable<string> ObservedTranscriptVocabulary(ChecklistItem item)
    {
        var responses = ResponsesFor(item).Select(Normalize).ToHashSet();
        if (responses.Contains("nav")) yield return "now";
        if (responses.Contains("armed")) yield return "arms";
        if (responses.Contains("idle detent")) yield return "idle descent";
    }

    public static IEnumerable<string> SpeechVariantVocabulary(ChecklistItem item) =>
        ChecklistSpeechVariants.For(item).Select(c => c.Heard).Concat(ReadbackSpeechVariants.Vocabulary(item.Readback));

    private static IEnumerable<string> DecoysFor(ChecklistItem? item)
    {
        if (item is null) return Decoys;
        var responses = ResponsesFor(item).Select(Normalize).ToHashSet();
        return Decoys.Where(word => word switch
        {
            "arm" => !responses.Contains("armed"),
            "own" => !responses.Contains("on"),
            _ => true
        });
    }
}

public sealed record ProfileMatch(AircraftProfile? Profile, bool Ambiguous, bool Remembered, IReadOnlyList<AircraftProfile> Candidates);

public static class ProfileMatcher
{
    public static ProfileMatch Match(IReadOnlyList<AircraftProfile> profiles, SimKind sim, AircraftIdentity aircraft,
        IReadOnlyDictionary<string, string> remembered)
    {
        if (!aircraft.Known) return new(null, false, false, []);
        if (remembered.TryGetValue(aircraft.Key(sim), out var id) && profiles.FirstOrDefault(p => p.Id == id) is { } chosen)
            return new(chosen, false, true, [chosen]);
        var scored = profiles
            .Select(p => (Profile: p, Score: p.Match.Where(r => Applies(r, sim, aircraft)).Select(r => r.Score).DefaultIfEmpty(0).Max()))
            .Where(x => x.Score > 0).OrderByDescending(x => x.Score).ToList();
        if (scored.Count == 0) return new(null, true, false, []);
        var best = scored.Where(x => x.Score == scored[0].Score).Select(x => x.Profile).ToList();
        return best.Count == 1 ? new(best[0], false, false, best) : new(null, true, false, best);
    }

    private static bool Applies(MatchRule rule, SimKind sim, AircraftIdentity a)
    {
        static bool Any(List<string> needles, string text) =>
            needles.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase));
        if (rule.Sims.Count > 0 && !rule.Sims.Contains(sim.Id(), StringComparer.OrdinalIgnoreCase)) return false;
        bool constrained = false;
        foreach (var (needles, text) in new[]
        {
            (rule.PathContains, a.Path), (rule.TitleContains, a.Title), (rule.ModelContains, a.Model), (rule.AuthorContains, a.Author)
        })
        {
            if (needles.Count == 0) continue;
            constrained = true;
            if (!Any(needles, text)) return false;
        }
        if (rule.Icao.Count > 0)
        {
            constrained = true;
            if (!rule.Icao.Contains(a.Icao, StringComparer.OrdinalIgnoreCase)) return false;
        }
        if (Any(rule.Exclude, a.Title + " " + a.Path)) return false;
        return constrained;
    }
}

public sealed record ProfileLoad(List<AircraftProfile> Profiles, List<string> Errors);

public static class ProfileLibrary
{
    /// <summary>Loads every *.json in the folders. A later folder (the user's own) replaces a profile with the same id.</summary>
    public static ProfileLoad Load(params string[] folders)
    {
        var byId = new Dictionary<string, AircraftProfile>();
        List<string> errors = [];
        foreach (var folder in folders.Where(Directory.Exists))
            foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order())
            {
                try
                {
                    var profile = AircraftProfile.ParseFile(file);
                    profile.FilePath = file;
                    byId[profile.Id] = profile;
                }
                catch (Exception e) when (e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
                {
                    errors.Add(Path.GetFileName(file) + ": " + e.Message);
                }
            }
        return new(byId.Values.OrderBy(p => p.Name).ToList(), errors);
    }
}
