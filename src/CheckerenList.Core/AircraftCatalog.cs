namespace CheckerenList.Core;

/// <summary>
/// Names the aircraft from the folder the simulator reports, so the app can say what it sees even when it has
/// no checklist of its own for it yet. The folder names were read from the installed MSFS packages and the
/// X-Plane aircraft folder; they are not guesses. Recognition does not mean any reading is verified.
/// </summary>
public static class AircraftCatalog
{
    private static readonly (string Needle, string Name)[] Known =
    [
        // More specific entries first.
        ("FNX_319", "Fenix A319"), ("FNX_320", "Fenix A320"), ("FNX_321", "Fenix A321"),
        (@"\PMDG 737-600", "PMDG 737-600"), (@"\PMDG 737-700", "PMDG 737-700"), (@"\PMDG 737-800", "PMDG 737-800"), (@"\PMDG 737-900", "PMDG 737-900"),
        (@"\PMDG 777F", "PMDG 777F"), (@"\PMDG 777-300ER", "PMDG 777-300ER"), (@"\PMDG 777-200ER", "PMDG 777-200ER"), (@"\PMDG 777-200LR", "PMDG 777-200LR"),
        (@"\iFly 737-MAX8200", "iFly 737 MAX 8200"), (@"\iFly 737-MAX8", "iFly 737 MAX 8"),
        (@"\FlyByWire_A320_NEO", "FlyByWire A320neo"), (@"\_FlyByWire_A320_NEO", "FlyByWire A320neo"), ("FBW_A320", "FlyByWire A320neo"), (@"\FlyByWire_A380X", "FlyByWire A380"),
        ("FSLabs A321", "FSLabs A321"), ("FSLabs A320", "FSLabs A320"), ("FSLabs A319", "FSLabs A319"),
        (@"\microsoft-a320neo\", "A320neo (microsoft-a320neo)"), (@"\microsoft-a321\", "A321 (microsoft-a321)"), (@"\microsoft-a330\", "iniBuilds / MSFS A330"),
        (@"\inibuilds-a340\", "iniBuilds A340"), (@"\A300-600\", "iniBuilds A300-600"),
        ("A350-1000", "iniBuilds A350-1000"), ("A350-900", "iniBuilds A350-900"), (@"\A350\", "iniBuilds A350"), (@"\A400M\", "A400M"),
        (@"\Headwind_A330neo", "Headwind A330neo"), (@"\_Headwind_A330neo", "Headwind A330neo"), (@"\HorizonSim_B787_9", "HorizonSim 787-9"),
        ("ToLiss Airbus A321", "ToLiss A321"), ("ToLiss Airbus A339", "ToLiss A330-900"),
        (@"\Laminar Research\Boeing 737-800\", "Laminar 737-800")
    ];

    /// <summary>The aircraft's name, or null when it is not in the list.</summary>
    public static string? Recognise(AircraftIdentity aircraft)
    {
        // A leading and trailing separator lets folder rules match relative and absolute paths alike.
        string path = "\\" + aircraft.Path.Replace('/', '\\') + "\\";
        foreach (var (needle, name) in Known)
            if (path.Contains(needle, StringComparison.OrdinalIgnoreCase)) return name;
        return null;
    }

    /// <summary>Best available description for the screen.</summary>
    public static string Describe(AircraftIdentity aircraft) =>
        Recognise(aircraft) ?? (aircraft.Icao.Length > 0 ? aircraft.Icao : aircraft.Title);
}
