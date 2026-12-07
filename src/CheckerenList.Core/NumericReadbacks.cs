using System.Globalization;
using System.Text.RegularExpressions;

namespace CheckerenList.Core;

public enum NumericReadback
{
    None, FlightInstruments, Fuel, Mcp, TakeoffSpeeds, Trim, LandingAltitude, LandingData, Altimeters,
    FuelQuantity, TakeoffSpeedsAndThrust, PitchTrim, SelectedAltitude, Minimums, TakeoffRunway, RunwayAndSid, RunwayCondition,
    TakeoffSpeedsWithBareValues, TakeoffThrust
}

public static class NumericReadbacks
{
    private const string Digit = "zero|oh|one|two|three|four|five|six|seven|eight|nine|niner";
    private const string Small = Digit + "|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen";
    private const string Tens = "twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety";
    private const string BelowHundred = $"(?:{Small}|(?:{Tens})(?: (?:{Digit}))?)";
    private const string BelowThousand = $"(?:(?:{Digit}) hundred(?: (?:and )?{BelowHundred})?|{BelowHundred})";
    private const string Whole = $"(?:[0-9]{{1,6}}|(?:{Digit})(?: (?:{Digit})){{1,5}}|(?:{Digit})(?: (?:{Digit})){{0,3}} (?:{Tens})(?: (?:{Digit}))?|(?:{Tens}) (?:{Digit})(?: (?:{Digit})){{1,2}}|{BelowThousand} thousand(?: (?:and )?{BelowThousand})?|{BelowThousand})";
    private const string Number = $"(?:{Whole})(?: (?:point|decimal) (?:[0-9]{{1,4}}|(?:{Digit})(?: (?:{Digit})){{0,3}}))?";
    private const string Heading = $"heading (?<heading>{Whole})(?: degrees)?";
    private const string PressureUnit = "(?:hectopascals?|hpa|h p a|millibars?|inches)";
    private const string Pressure = $"(?<pressure>{Number})(?: (?<pressureUnit>{PressureUnit}))?";
    private const string Altimeter = $"(?:altimeters?|qnh|q n h|baro(?: ref)?|barometer) {Pressure}";
    private const string DualAltimeters = $"(?:captain|c a p t) (?:altimeter )?(?<captain>{Number}) (?<captainUnit>{PressureUnit})(?: and)? (?:first officer|f o|copilot|co pilot) (?:altimeter )?(?<firstOfficer>{Number}) (?<firstOfficerUnit>{PressureUnit})";
    private const string FuelWeight = $"(?<fuel>{Number}) (?<fuelUnit>kilograms?|kilos?|kgs?|k g|pounds?|lbs?|l b|l b s|tonnes?|tons?)";
    private const string V1 = "(?:v1|v (?:1|one))";
    private const string Vr = "(?:vr|v r|v rotate|rotate)";
    private const string V2 = "(?:v2|v (?:2|two))";
    private const string TakeoffSpeeds = $"{V1} (?<v1>{Whole})(?: knots)?(?: and)? {Vr} (?<vr>{Whole})(?: knots)?(?: and)? {V2} (?<v2>{Whole})(?: knots)?";
    private const string BareSpeed = $"(?:[0-9]{{3}}|(?:{Digit}) (?:{Digit}) (?:{Digit})|(?:{Digit}) (?:{Tens})(?: (?:{Digit}))?|(?:{Digit}) hundred(?: (?:and )?{BelowHundred})?)";
    private const string BareTakeoffSpeeds = $"(?<v1>{BareSpeed})(?: knots)? (?<vr>{BareSpeed})(?: knots)? (?<v2>{BareSpeed})(?: knots)?";
    private const string AirbusThrust = $"(?:(?:flex|flx|flex temperature) (?<temperature>{Whole})(?: degrees)?|toga|t o g a|takeoff go around|(?:n1|n one) (?<thrust>{Number}) percent)";
    private const string BoeingDerate = "(?:takeoff|t o|to|derate) (?:one|two|1|2)";
    private const string AssumedTemperature = $"assumed(?: temperature)? (?<temperature>{Whole})(?: degrees)?";
    private const string NoDh = "(?:cat(?:egory)? (?:three|iii|3) no (?:d h|dh|decision height))";
    private const string RunwayNumber = "(?:0?[1-9]|[12][0-9]|3[0-6]|(?:(?:zero|oh) )?(?:one|two|three|four|five|six|seven|eight|nine|niner)|(?:one|two) (?:"
        + Digit + ")|three (?:zero|oh|one|two|three|four|five|six)|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty(?: (?:"
        + Digit + "))?|thirty(?: (?:one|two|three|four|five|six))?)";
    private const string Runway = $"(?:runway |r w y )?(?<runway>{RunwayNumber})(?: ?(?<runwaySide>left|center|centre|right|l|c|r))?";
    private const string PhoneticLetter = "alpha|alfa|bravo|charlie|delta|echo|foxtrot|golf|hotel|india|juliet|juliett|kilo|lima|mike|november|oscar|papa|quebec|romeo|sierra|tango|uniform|victor|whiskey|x ray|yankee|zulu";
    private const string SidNumber = "[1-9]|one|two|three|four|five|six|seven|eight|nine|niner";
    private const string Sid = $"(?:[a-z]{{2,6}}[1-9][a-z]?|(?:[a-z]{{2,6}}|(?:(?:{PhoneticLetter}) ){{1,5}}(?:{PhoneticLetter})) (?:{SidNumber})(?: (?:[a-z]|{PhoneticLetter}))?)";
    private const string RunwayEntry = $"(?: (?<fullLength>full length)| (?:intersection|entry) (?<intersection>(?:{PhoneticLetter})(?: (?:{PhoneticLetter}|{SidNumber}|zero)){{0,2}}|[a-z]{{1,3}}[0-9]{{0,2}}))?";
    private const string PerformanceReview = "(?: (?<reviewed>takeoff data rechecked|take off data rechecked|performance rechecked))?";

    private static readonly string[] NumberWords = (Small + "|" + Tens + "|hundred|thousand|point|decimal").Split('|');

    private static readonly Dictionary<NumericReadback, (Regex Pattern, string[] Examples)> Forms = new()
    {
        [NumericReadback.FlightInstruments] = Form($"{Heading}(?: and)? {Altimeter}(?: (?:set|cross checked))?|{Altimeter}(?: and)? {Heading}(?: (?:set|cross checked))?",
            "heading two seven zero, altimeter one zero one three", "heading one eighty, altimeter twenty nine point nine two",
            "altimeter one thousand thirteen, heading zero six zero", "q n h one zero one three", "baro one zero one three"),
        [NumericReadback.Fuel] = Form($"(?:fuel )?{FuelWeight}(?: and)? (?:fuel )?pumps on",
            "six thousand kilograms, pumps on", "fuel five thousand kilos, fuel pumps on", "one two three four k g pumps on",
            "twelve thousand kilogram and pumps on", "thirteen thousand five hundred pounds, pumps on", "six thousand l b s pumps on"),
        [NumericReadback.Mcp] = Form($"(?:mcp )?(?:{V2}|speed|ias) (?<speed>{Whole})(?: knots)?(?: and)? {Heading}(?: and)? altitude (?<altitude>{Whole})(?: feet)?(?: set)?",
            "v two one four five, heading two seven zero, altitude five thousand",
            "speed one forty four, heading zero nine zero, altitude six thousand feet",
            "ias one four six, heading one eight zero, altitude four thousand", "v two one five five and heading two eight zero degrees and altitude three thousand feet set"),
        [NumericReadback.TakeoffSpeeds] = Form($"{TakeoffSpeeds}(?: set)?",
            "v one one three five, v rotate one four zero, v two one four five",
            "v one one three eight, v r one four three, v two one four eight",
            "v one one forty knots, rotate one forty five knots and v two one fifty knots"),
        [NumericReadback.TakeoffSpeedsWithBareValues] = Form($"(?:{TakeoffSpeeds}|{BareTakeoffSpeeds})(?: set)?",
            "one three five, one four zero, one four five", "one forty, one forty five, one fifty",
            "v one one three five, v r one four zero, v two one four five", "v one one three five, v rotate one four zero, v two one four five"),
        [NumericReadback.TakeoffThrust] = Form($"(?:{BoeingDerate}(?:(?: and)? {AssumedTemperature})?|{AssumedTemperature}|(?:full|rated) thrust|(?:n1|n one) (?<thrust>{Number}) percent)(?: set)?",
            "t o two, assumed temperature forty", "takeoff one assumed temperature fifty", "assumed temperature forty five", "full thrust", "n one ninety two percent"),
        [NumericReadback.Trim] = Form($"(?:(?:stabilizer(?: trim)? |trim )?(?<trim>{Number}) units?(?: (?:set|nose up|nose down))?|(?:stabilizer(?: trim)? )?(?:(?<trim>{Number}) units?|green band)(?: and)? rudder zero(?: and)? aileron zero)",
            "five point two units", "stabilizer trim four decimal five units set", "trim one unit", "five units nose up",
            "five units nose down", "stabilizer green band, rudder zero, aileron zero"),
        [NumericReadback.LandingAltitude] = Form($"(?:landing|land) altitude (?<altitude>(?:minus )?{Whole})(?: feet)?(?: set)?",
            "landing altitude five hundred", "landing altitude one thousand feet", "land altitude four hundred set"),
        [NumericReadback.LandingData] = Form($"(?:vref|v ref) (?:(?:flaps? )?(?<flaps>{Whole})(?: (?:slash|at|speed))? (?<vref>{Whole})(?: knots)?|(?<vref>{Whole})(?: knots)? flaps? (?<flaps>{Whole}))(?: and)? (?:(?:baro |radio )?minimums? (?<minimum>(?:minus )?{Whole})(?: feet)?|{NoDh})(?: set)?",
            "v ref thirty slash one four five, minimums two hundred", "vref fifteen slash one four three, minimum two hundred and twenty",
            "v ref flaps forty speed one three five knots and minimums three hundred feet", "v ref thirty one four five minimums two hundred",
            "v ref one four five knots, flaps thirty, radio minimums two hundred"),
        [NumericReadback.Altimeters] = Form($"(?:{DualAltimeters}|{Altimeter}|{Pressure})(?: (?:set|cross checked|set and cross checked|both set|set both))?",
            "one zero one three", "altimeter twenty nine point nine two inches", "q n h one thousand and thirteen",
            "baro one thousand fifteen both set", "baro ref one zero one three millibars", "barometer one zero one five h p a",
            "two nine point nine two both set", "altimeters one zero one two cross checked",
            "captain one zero one three h p a, first officer one zero one three h p a",
            "captain twenty nine point nine two inches, first officer twenty nine point nine two inches"),
        [NumericReadback.FuelQuantity] = Form($"(?:fuel(?: quantity)? )?{FuelWeight}(?: (?:checked(?: and balanced)?|balanced|on board))?",
            "seven thousand five hundred kilograms checked", "fuel quantity six thousand kilos, checked and balanced",
            "eight thousand pounds on board", "fuel six thousand kilogram balanced", "seven thousand k g checked", "eight thousand l b s", "seven point five tonnes checked"),
        [NumericReadback.TakeoffSpeedsAndThrust] = Form($"(?:{TakeoffSpeeds}(?: and)? (?:thrust )?{AirbusThrust}|(?:thrust )?{AirbusThrust}(?: and)? {TakeoffSpeeds})(?: set)?",
            "v one one three five, v rotate one four zero, v two one four five, flex fifty two",
            "v one one four zero, v r one four five, v two one five zero, toga",
            "v one one three five, v r one four zero, v two one four five, t o g a set",
            "v one one forty knots, rotate one forty five knots and v two one fifty knots thrust n one ninety two percent",
            "v one one forty, v r one forty five, v two one fifty, takeoff go around", "flex fifty two v one one three five v r one four zero v two one four five"),
        [NumericReadback.PitchTrim] = Form($"(?:pitch trim |trim |t h s |ths )?(?:(?:up|down|nose up|nose down) (?<trim>{Number})(?: (?:percent|degrees?|units?))?|(?<trim>{Number})(?: (?:percent|degrees?|units?))? (?:up|down|nose up|nose down)|(?:plus |minus )?(?<trim>{Number}) (?:percent|degrees?|units?))(?: set)?",
            "zero point five percent nose up", "pitch trim up one point two", "t h s down zero point three set", "one percent",
            "trim nose down two percent", "minus one point two degrees", "plus one point one units"),
        [NumericReadback.SelectedAltitude] = Form($"(?:(?:fcu|f c u) )?(?:altitude )?(?:(?<altitude>{Whole})(?: feet)?|(?:flight level|f l) (?<flightLevel>{Whole}))(?: set)?",
            "altitude five thousand feet", "f c u altitude six thousand set", "flight level one zero zero", "four thousand", "f l one eight zero"),
        [NumericReadback.Minimums] = Form($"(?:(?:(?:minimums?(?: baro| radio)?|baro(?: minimums?)?|radio(?: minimums?)?|decision altitude|decision height|d a|d h|m d a) )?(?<minimum>(?:minus )?{Whole})(?: feet)?|{NoDh})(?: set)?",
            "minimums two hundred feet", "minimum three hundred set", "baro minimums five hundred", "radio two hundred",
            "decision altitude five hundred", "decision height two hundred", "d a four hundred", "d h two hundred", "m d a six hundred", "cat three no d h"),
        [NumericReadback.TakeoffRunway] = Form($"(?:takeoff )?{Runway}{RunwayEntry}(?: (?:set|checked|confirmed))?{PerformanceReview}",
            "runway two seven left", "runway zero nine right checked", "takeoff runway one eight center", "two seven right set",
            "runway two seven left intersection bravo two", "runway one eight full length", "runway two seven left intersection bravo two takeoff data rechecked"),
        [NumericReadback.RunwayAndSid] = Form($"{Runway}{RunwayEntry}(?: and)? (?:sid|s i d|departure) {Sid}(?: (?:set|checked|confirmed))?{PerformanceReview}",
            "runway two seven left, sid tango echo tango sierra india one alpha",
            "runway zero nine right, s i d alpha bravo charlie two bravo", "runway one eight center, departure delta echo lima three charlie",
            "runway two seven left intersection bravo two sid tango echo tango sierra india one alpha",
            "runway one eight full length departure delta lima three charlie performance rechecked"),
        [NumericReadback.RunwayCondition] = Form("(?:runway condition code|rwycc|r w y c c) (?:[0-6]|zero|one|two|three|four|five|six)(?: set)?",
            "runway condition code five", "r w y c c three set"),
    };

    private static (Regex, string[]) Form(string pattern, params string[] examples) =>
        (new Regex($"\\A(?:{pattern})\\z", RegexOptions.CultureInvariant), examples);

    public static string? Example(NumericReadback readback) =>
        Forms.TryGetValue(readback, out var form) ? form.Examples[0] : null;

    private static readonly string[] PatternExtraWords =
    [
        "degrees", "knots", "hectopascals", "hpa", "millibars", "inches", "mcp", "baro", "barometer",
        "cross", "checked", "both", "set", "captain", "first", "officer", "copilot",
        "kilogram", "kilograms", "kilo", "kilos", "kg", "kgs", "pound", "pounds", "lb", "lbs",
        "tonne", "tonnes", "ton", "tons", "pumps", "on", "and", "fuel", "speed", "ias", "altitude", "feet",
        "v", "rotate", "assumed", "temperature", "takeoff", "derate", "rated", "full", "thrust", "percent",
        "stabilizer", "trim", "unit", "units", "nose", "up", "down", "green", "band", "rudder", "aileron",
        "land", "landing", "minus", "vref", "flaps", "flap", "slash", "at", "radio", "minimum", "minimums",
        "decision", "height", "cat", "category", "no", "dh", "da", "mda", "altimeter", "altimeters", "qnh",
        "fcu", "flight", "level", "runway", "rwy", "left", "center", "centre", "right",
        "intersection", "entry", "length", "performance", "rechecked", "data", "departure", "sid",
        "rwycc", "code", "condition"
    ];

    // Vosk builds a word model from these utterances. Number words remain available
    // in every readback, and Matches still requires the complete form with each field present.
    internal static IEnumerable<string> Vocabulary(NumericReadback readback) =>
        Forms.TryGetValue(readback, out var form)
            ? form.Examples.Concat(form.Examples.SelectMany(example => VoiceCommands.Normalize(example).Split(' ')))
                .Concat(NumberWords)
                .Concat(PatternExtraWords)
                .Concat(readback is NumericReadback.RunwayAndSid or NumericReadback.TakeoffRunway ? PhoneticLetter.Split('|') : [])
            : [];

    public static bool Matches(NumericReadback readback, string utterance) => Parse(readback, utterance) is not null;

    internal sealed record Report(Dictionary<string, double> Values, string Runway, string Entry, bool AltimetersDisagree, bool PerformanceReviewed);

    private static readonly (string Name, double Min, double Max)[] Fields =
    [
        ("v1", 60, 300), ("vr", 60, 300), ("v2", 60, 300), ("vref", 60, 300), ("speed", 60, 350),
        ("heading", 0, 360), ("altitude", -1500, 60000), ("flightLevel", 0, 600), ("minimum", -1500, 30000),
        ("flaps", 1, 50), ("fuel", 0, 1000000), ("temperature", 0, 100), ("thrust", 0, 120), ("trim", 0, 30),
        ("pressure", 700, 1150), ("captain", 700, 1150), ("firstOfficer", 700, 1150), ("runway", 1, 36)
    ];

    internal static Report? Parse(NumericReadback readback, string utterance)
    {
        if (utterance.Length > 240 || !Forms.TryGetValue(readback, out var form)) return null;
        if (readback != NumericReadback.TakeoffSpeedsWithBareValues)
            utterance = Regex.Replace(utterance, @"(?<=[0-9]),(?=[0-9]{3}\b)", "");
        utterance = Regex.Replace(utterance, @"(?<!\w)-(?=\d)", "minus ");
        var match = form.Pattern.Match(VoiceCommands.Normalize(Regex.Replace(utterance, @"(?<=[0-9])\.(?=[0-9])", " point ")));
        if (!match.Success) return null;

        Dictionary<string, double> values = [];
        foreach (var (name, min, max) in Fields)
        {
            if (!match.Groups[name].Success) continue;
            if (!SpokenNumbers.TryRead(match.Groups[name].Value, out double value)) return null;
            string unit = match.Groups[name + "Unit"].Value;
            if (name is "pressure" or "captain" or "firstOfficer")
                value = unit == "inches" || unit.Length == 0 && value < 40 ? value * 33.8638867 : value;
            if (name == "fuel")
            {
                if (unit is "ton" or "tons") continue; // Unspecified ton: leave the unit comparison to the pilot.
                if (unit is "pound" or "pounds" or "lb" or "lbs" or "l b" or "l b s") value *= 0.45359237;
                if (unit is "tonne" or "tonnes") value *= 1000;
            }
            if (value < min || value > max) return null;
            values[name] = value;
        }
        if (values.TryGetValue("v1", out var v1) && (v1 > values["vr"] || values["vr"] > values["v2"])) return null;
        if (values.Remove("flightLevel", out double level)) values["altitude"] = level * 100;

        string runway = values.TryGetValue("runway", out double number) ? number.ToString("00", CultureInfo.InvariantCulture) +
            (match.Groups["runwaySide"].Value is { Length: > 0 } side ? side[..1] : "") : "";
        string entry = match.Groups["fullLength"].Success ? "full length" : RunwayIntersection(match.Groups["intersection"].Value);
        bool samePressureUnit = (match.Groups["captainUnit"].Value == "inches") == (match.Groups["firstOfficerUnit"].Value == "inches");
        bool pressureDifference = values.TryGetValue("captain", out var captain) &&
            Math.Abs(captain - values["firstOfficer"]) > (samePressureUnit ? 0.2 : 0.65);
        return new(values, runway, entry, pressureDifference, match.Groups["reviewed"].Success);
    }

    internal static bool IsPlausible(string field, double value) =>
        Fields.Any(entry => entry.Name == field && value >= entry.Min && value <= entry.Max);

    private static readonly HashSet<string> IntersectionLetters = PhoneticLetter.Replace("x ray", "xray").Split('|').ToHashSet();
    private static string RunwayIntersection(string text) => string.Concat(text.Replace("x ray", "xray")
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(word => SpokenNumbers.TryRead(word, out var number) ? number.ToString(CultureInfo.InvariantCulture) :
            IntersectionLetters.Contains(word) ? word[..1] : word));
}
