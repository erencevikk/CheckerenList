namespace CheckerenList.Core;

internal static class ChecklistSpeechVariants
{
    private static readonly Dictionary<string, string[]> Aliases = new(StringComparer.Ordinal)
    {
        ["armed"] = ["arm", "arms", "harmed", "farmed"],
        ["auto"] = ["otto"],
        ["auto brake four"] = ["auto break four", "auto break for", "auto brake fore"],
        ["auto brake off"] = ["auto break off", "auto brake of"],
        ["auto brake one"] = ["auto break one", "auto break won"],
        ["auto brake three"] = ["auto break three", "auto brake tree"],
        ["auto brake two"] = ["auto break two", "auto brake to", "auto brake too"],
        ["b t v"] = ["bee tea vee", "be tee vee", "break to vacate", "brake to vacation"],
        ["checked"] = ["check", "cheeked", "chucked"],
        ["checked pumps on"] = ["check pumps on", "checked pumps own", "check pump’s on"],
        ["clear"] = ["cleared", "queer"],
        ["closed"] = ["close", "clothes"],
        ["closed and locked"] = ["clothes and locked", "closed and lock", "close and locked"],
        ["completed"] = ["complete", "complete it"],
        ["config one"] = ["config won", "con fig one", "configuration won"],
        ["config one plus f"] = ["config won plus eff", "con fig one plus f", "config one plus ef", "flaps won plus eff"],
        ["config three"] = ["config tree", "con fig three", "configuration tree"],
        ["config two"] = ["config to", "config too", "con fig two", "configuration to"],
        ["continuous"] = ["continues", "continue us"],
        ["cut off"] = ["cut of", "cutoff"],
        ["disarm"] = ["disarmed", "this arm", "dis harm"],
        ["down"] = ["dawn", "town", "dune"],
        ["flaps fifteen"] = ["flap’s fifteen", "flaps fife teen"],
        ["flaps five"] = ["flap’s five", "flaps fife"],
        ["flaps forty"] = ["flap’s forty", "flaps four tea"],
        ["flaps one"] = ["flap’s one", "flaps won"],
        ["flaps ten"] = ["flap’s ten", "flaps tin"],
        ["flaps thirty"] = ["flap’s thirty", "flaps dirty"],
        ["flaps twenty"] = ["flap’s twenty", "flaps twenny"],
        ["flaps twenty five"] = ["flap’s twenty five", "flaps twenny five", "flaps twenty fife"],
        ["free and zero"] = ["three and zero", "free and hero", "free ’n zero"],
        ["full"] = ["fool", "fall", "fill"],
        ["idle detent"] = ["idol detent", "idle descent", "idol descent", "idle the tent", "idle intent"],
        ["ignition start"] = ["ignition star", "ignition started", "i g n start"],
        ["landing no blue"] = ["landing no blew", "landing no clue", "landing know blue"],
        ["low"] = ["lo", "law", "load"],
        ["max"] = ["macs", "macks", "marks"],
        ["medium"] = ["media", "median"],
        ["nav"] = ["now", "nab", "nap", "nave", "knave", "have"],
        ["neutral"] = ["neuter", "new trial"],
        ["normal"] = ["norm", "norm all"],
        ["normal and auto"] = ["normal and otto", "norm and auto", "normal ’n auto"],
        ["off"] = ["of", "oft"],
        ["on"] = ["own", "an", "awn", "oh"],
        ["r t o"] = ["are tea oh", "ar tee owe"],
        ["radar on and predictive windshear auto"] = ["radar own and predictive wind sheer otto", "radar on and predictive wind sheer auto", "radar on and predictive wind shear otto"],
        ["ready"] = ["readied", "red d", "already"],
        ["received"] = ["receive", "recede", "receipt"],
        ["released"] = ["release", "re leased"],
        ["removed"] = ["remove", "re moved", "renewed"],
        ["set"] = ["sett", "said", "sat", "sit"],
        ["set mode selector auto"] = ["said mode selector otto", "set mode select her auto", "set mode selector ought to"],
        ["standby"] = ["stand by", "stand bye", "stand buy", "stan by"],
        ["t a"] = ["tee ay", "tea ay"],
        ["t a r a"] = ["tee ay are ay", "tea a r a", "tara"],
        ["takeoff no blue"] = ["take off no blew", "takeoff know blue", "take off no clue"],
        ["tested one hundred percent"] = ["test it one hundred per cent", "tested won hundred per cent", "tested one hundred present"],
        ["up"] = ["cup", "pup"],
        ["up and off"] = ["up ’n of", "up and of", "yup and off"],
        ["up no lights"] = ["up know lights", "up no lites", "yup no lights"],
        ["confirmed"] = ["confirm"],
        ["cross checked"] = ["cross check", "cross cheque"]
    };

    // Short, ambiguous sounds are listed with their full checklist subject.
    private static readonly Dictionary<string, string[]> FullPhrases = new(StringComparer.Ordinal)
    {
        ["auto"] = ["packs ought to", "probe heat ought to", "isolation valve ought to"],
        ["down"] = ["gear dawn", "gear done", "gear town", "gear dune"],
        ["up"] = ["gear cup", "gear yup", "gear pup", "gear uh"],
        ["full"] = ["flaps fool", "flaps fall", "flaps fill"],
        ["armed"] = ["speed brake harms", "slides arm", "ground spoilers arm"],
        ["released"] = ["parking brake re leased"]
    };

    // These endings can be heard with a named subject. The exact resulting
    // phrase still belongs to the option that supplied that subject.
    private static readonly Dictionary<string, string[]> Endings = new(StringComparer.Ordinal)
    {
        ["on"] = ["own", "an", "awn", "ah", "one"],
        ["off"] = ["of", "oft"],
        ["auto"] = ["otto", "ought to"]
    };

    internal static IEnumerable<(string Heard, string Answer)> For(ChecklistItem item)
    {
        var responses = item.Options.Count == 0
            ? [(item.Response, item.Accept)]
            : item.Options.Select(option => (option.Response, option.Accept));
        foreach (var (response, accepted) in responses)
        {
            string answer = VoiceCommands.Normalize(response);
            foreach (string phrase in accepted.Prepend(response))
            {
                string normalized = VoiceCommands.Normalize(phrase);
                if (Aliases.TryGetValue(normalized, out var aliases))
                    foreach (string alias in aliases)
                        yield return (VoiceCommands.Normalize(alias), answer);
                if (FullPhrases.TryGetValue(normalized, out var fullPhrases))
                    foreach (string alias in fullPhrases)
                        yield return (alias, answer);
                if (normalized == answer)
                    continue;
                foreach (var (ending, alternatives) in Endings)
                {
                    if (!normalized.EndsWith(" " + ending, StringComparison.Ordinal))
                        continue;
                    string subject = normalized[..^ending.Length];
                    foreach (string alternative in alternatives)
                        yield return (subject + alternative, answer);
                }
            }

            // A plain On/Off answer can also have a subject even if its
            // profile only listed the short form.
            if (Endings.TryGetValue(answer, out var withSubject))
            {
                string subject = VoiceCommands.Normalize(item.Challenge);
                foreach (string alternative in withSubject)
                    yield return ($"{subject} {alternative}", answer);
                if (answer == "off" && (subject.EndsWith(" lights", StringComparison.Ordinal) ||
                    subject.EndsWith(" lighting", StringComparison.Ordinal)))
                    yield return ("lights of", answer);
            }
        }

        yield return ("confirm", "confirmed");
    }
}
