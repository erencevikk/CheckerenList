using System.Text.RegularExpressions;

namespace CheckerenList.Core;

internal static class ReadbackSpeechVariants
{
    private readonly record struct Rule(string Heard, string Answer, params NumericReadback[] Readbacks)
    {
        public bool AppliesTo(NumericReadback kind) => Readbacks.Length == 0 || Readbacks.Contains(kind);
    }

    private static readonly Rule[] Rules =
    [
        new("won", "one"),
        new("too", "two"),
        new("tree", "three"),
        new("fife", "five"),
        new("code for", "code four", NumericReadback.RunwayCondition),
        new("feat", "feet", NumericReadback.SelectedAltitude, NumericReadback.LandingAltitude, NumericReadback.Mcp,
            NumericReadback.LandingData, NumericReadback.Minimums),
        new("pointe", "point", NumericReadback.Altimeters, NumericReadback.FlightInstruments, NumericReadback.Trim,
            NumericReadback.PitchTrim, NumericReadback.FuelQuantity, NumericReadback.Fuel),
        new("kilo grams", "kilograms", NumericReadback.FuelQuantity, NumericReadback.Fuel),
        new("tuns", "tonnes", NumericReadback.FuelQuantity, NumericReadback.Fuel),
        new("bounds", "pounds", NumericReadback.FuelQuantity, NumericReadback.Fuel),
        new("pumps own", "pumps on", NumericReadback.Fuel),
        new("cue en aitch", "q n h", NumericReadback.Altimeters, NumericReadback.FlightInstruments),
        new("hecto pascals", "hectopascals", NumericReadback.Altimeters, NumericReadback.FlightInstruments),
        new("inch is", "inches", NumericReadback.Altimeters, NumericReadback.FlightInstruments),
        new("head ing", "heading", NumericReadback.FlightInstruments, NumericReadback.Mcp),
        new("alti meter", "altimeter", NumericReadback.FlightInstruments, NumericReadback.Altimeters),
        new("em see pee", "mcp", NumericReadback.Mcp),
        new("eye ay ess", "ias", NumericReadback.Mcp),
        new("vee", "v", NumericReadback.TakeoffSpeeds, NumericReadback.TakeoffSpeedsWithBareValues,
            NumericReadback.TakeoffSpeedsAndThrust, NumericReadback.Mcp, NumericReadback.LandingData),
        new("v are", "v r", NumericReadback.TakeoffSpeeds, NumericReadback.TakeoffSpeedsWithBareValues,
            NumericReadback.TakeoffSpeedsAndThrust),
        new("flecks", "flex", NumericReadback.TakeoffSpeedsAndThrust),
        new("toe guh", "toga", NumericReadback.TakeoffSpeedsAndThrust),
        new("tee oh", "t o", NumericReadback.TakeoffThrust),
        new("assumed temp", "assumed temperature", NumericReadback.TakeoffThrust),
        new("tram", "trim", NumericReadback.PitchTrim, NumericReadback.Trim),
        new("knows", "nose", NumericReadback.PitchTrim, NumericReadback.Trim),
        new("unit's", "units", NumericReadback.Trim, NumericReadback.PitchTrim),
        new("unit s", "units", NumericReadback.Trim, NumericReadback.PitchTrim),
        new("eff see you", "f c u", NumericReadback.SelectedAltitude),
        new("run way", "runway", NumericReadback.TakeoffRunway, NumericReadback.RunwayAndSid),
        new("ess eye dee", "s i d", NumericReadback.RunwayAndSid),
        new("write", "right", NumericReadback.TakeoffRunway, NumericReadback.RunwayAndSid),
        new("dee aitch", "d h", NumericReadback.Minimums, NumericReadback.LandingData),
        new("dee ay", "d a", NumericReadback.Minimums),
        new("know d h", "no d h", NumericReadback.Minimums, NumericReadback.LandingData),
        new("v reef", "v ref", NumericReadback.LandingData),
        new("minimum's", "minimums", NumericReadback.LandingData, NumericReadback.Minimums),
        new("minimum s", "minimums", NumericReadback.LandingData, NumericReadback.Minimums),
        new("are double you why see see", "r w y c c", NumericReadback.RunwayCondition)
    ];

    internal static IEnumerable<string> Vocabulary(NumericReadback kind) => kind == NumericReadback.None ? [] :
        Rules.Where(rule => rule.AppliesTo(kind)).Select(rule => rule.Heard);

    internal static string? Correct(NumericReadback kind, string transcript)
    {
        if (kind == NumericReadback.None || transcript.Length > 240) return null;
        string corrected = transcript.Replace('’', (char)39);
        foreach (var rule in Rules)
        {
            if (rule.AppliesTo(kind))
                corrected = Regex.Replace(corrected, $@"\b{Regex.Escape(rule.Heard)}\b", rule.Answer,
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        return corrected != transcript && NumericReadbacks.Matches(kind, corrected) ? corrected : null;
    }
}
