namespace CheckerenList.Core;

public enum SimKind { Unknown, Msfs2020, Msfs2024, XPlane12 }

public static class SimKinds
{
    public static string Id(this SimKind kind) => kind switch
    {
        SimKind.Msfs2020 => "msfs2020",
        SimKind.Msfs2024 => "msfs2024",
        SimKind.XPlane12 => "xplane12",
        _ => "unknown"
    };
    public static string Display(this SimKind kind) => kind switch
    {
        SimKind.Msfs2020 => "MSFS 2020",
        SimKind.Msfs2024 => "MSFS 2024",
        SimKind.XPlane12 => "X-Plane 12",
        _ => "Simülatör (sürüm bilinmiyor)"
    };
    public static SimKind Parse(string? id) => id?.ToLowerInvariant() switch
    {
        "msfs2020" => SimKind.Msfs2020,
        "msfs2024" => SimKind.Msfs2024,
        "xplane12" => SimKind.XPlane12,
        _ => SimKind.Unknown
    };
}

/// <summary>Names of the signals every simulator adapter tries to fill. Profiles may add their own.</summary>
public static class Sig
{
    public const string OnGround = "onGround";
    public const string GroundSpeed = "gs";            // knots
    public const string Ias = "ias";                   // knots
    public const string VerticalSpeed = "vs";          // feet per minute
    public const string Agl = "agl";                   // feet
    public const string Altitude = "alt";              // feet MSL
    public const string IndicatedAltitude = "std.indicatedAlt"; // feet shown on the pilot's altimeter
    public const string Latitude = "lat";
    public const string Longitude = "lon";
    public const string Engine1 = "eng1Running";
    public const string Engine2 = "eng2Running";
    public const string ParkBrake = "std.parkBrake";   // 0..1
    public const string FlapsHandle = "std.flapsHandle"; // MSFS: detent index, X-Plane: 0..1
    public const string GearHandle = "std.gearHandle"; // 1 = down
    public const string GearExtended = "std.gearExtended"; // 0..1 all gear
    public const string Beacon = "std.beacon";
    /// <summary>MSFS PUSHBACK STATE: 3 means no pushback. Not provided by X-Plane.</summary>
    public const string PushbackState = "std.pushbackState";
    /// <summary>Knots along the nose: positive forward, negative backwards. Ground speed alone has no direction.
    /// MSFS VELOCITY BODY Z; no X-Plane mapping, so everything must also work without it.</summary>
    public const string ForwardSpeed = "std.forwardSpeed";
    /// <summary>1 while the aircraft stands or rolls on a runway. MSFS ON ANY RUNWAY; no X-Plane mapping, so
    /// everything must also work without it.</summary>
    public const string OnRunway = "std.onRunway";
    /// <summary>Strobe switch and engine fan speeds; MSFS only, used by the optional second set of triggers.</summary>
    public const string Strobe = "std.strobe";
    public const string N1First = "std.n1a";            // percent
    public const string N1Second = "std.n1b";
    public const string FuelKg = "std.fuelKg";          // total fuel weight in kg
    public const string AltimeterHpa = "std.qnhHpa";    // captain altimeter setting in hPa/mbar
    public const string SecondAltimeterHpa = "std.qnh2Hpa"; // second MSFS altimeter, independent where the aircraft exposes it
}

public readonly record struct SignalSample(double Value, DateTimeOffset Updated)
{
    public double? RawValue { get; init; }
}

/// <param name="Path">aircraft.cfg / .acf path reported by the simulator. Independent of the livery title.</param>
public sealed record AircraftIdentity(string Title, string Path = "", string Icao = "", string Model = "", string Author = "")
{
    public static readonly AircraftIdentity None = new("");
    public bool Known => Title.Length > 0 || Path.Length > 0;

    /// <summary>
    /// Stable key for remembering a manual profile choice. Uses the aircraft folder when the simulator
    /// reports one, so changing the livery keeps the choice.
    /// </summary>
    public string Key(SimKind sim)
    {
        string stable = AircraftFolder(Path);
        if (stable.Length == 0) stable = Title;
        return sim.Id() + "|" + stable.Trim().ToLowerInvariant();
    }

    public static string AircraftFolder(string path)
    {
        var parts = path.Replace('/', '\\').Split('\\', StringSplitOptions.RemoveEmptyEntries);
        // MSFS: ...\SimObjects\Airplanes\<folder>\...
        int index = Array.FindIndex(parts, p => p.Equals("Airplanes", StringComparison.OrdinalIgnoreCase));
        if (index >= 0 && index + 1 < parts.Length)
        {
            int presets = Array.FindIndex(parts, p => p.Equals("presets", StringComparison.OrdinalIgnoreCase));
            // MSFS 2024 presets are aircraft variants, not liveries.
            return presets > index && presets + 2 < parts.Length ? parts[index + 1] + "\\" + parts[presets + 2] : parts[index + 1];
        }
        // X-Plane: Aircraft\...\<folder>\<file>.acf
        if (parts.Length >= 2 && parts[^1].EndsWith(".acf", StringComparison.OrdinalIgnoreCase)) return parts[^2] + "\\" + parts[^1];
        return "";
    }
}

public sealed record Snapshot
{
    public DateTimeOffset Time { get; init; }
    public bool Connected { get; init; }
    public SimKind Sim { get; init; }
    public string SimVersion { get; init; } = "";
    /// <summary>True for recorded or example telemetry. Never presented as a live simulator.</summary>
    public bool Replay { get; init; }
    public bool Paused { get; init; }
    public bool Slew { get; init; }
    public double SimRate { get; init; } = 1;
    /// <summary>Changes when the flight or aircraft is reloaded.</summary>
    public string Session { get; init; } = "";
    /// <summary>Changes only when the simulator says a flight was loaded; never on a mere reconnect.</summary>
    public string Flight { get; init; } = "";
    public AircraftIdentity Aircraft { get; init; } = AircraftIdentity.None;
    public IReadOnlyDictionary<string, SignalSample> Signals { get; init; } = new Dictionary<string, SignalSample>();
    public LandingContact? LandingContact { get; init; }
    public DateTimeOffset? LandingContactStamp { get; init; }
    public IReadOnlyList<LandingRunway> LandingRunways { get; init; } = [];
    [System.Text.Json.Serialization.JsonIgnore]
    public Func<LandingReplayFrame[]>? ReadLandingReplay { get; init; }

    public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(3);

    public double? Read(string name, DateTimeOffset now) =>
        Connected && Signals.TryGetValue(name, out var s) && double.IsFinite(s.Value) &&
        now - s.Updated <= MaxAge && s.Updated - now <= TimeSpan.FromSeconds(1) ? s.Value : null;

    public double? Read(string name) => Read(name, Time);

    /// <summary>Data is current and the simulation is running, so flight logic and checks may use it.</summary>
    public bool Usable(DateTimeOffset now) => Connected && !Paused && !Slew && now - Time <= MaxAge;
}

public interface ISimSource : IDisposable
{
    string Status { get; }
    /// <summary>Profile specific signals to read in addition to the standard set.</summary>
    void SetProfile(AircraftProfile? profile);
    Task<Snapshot> PollAsync(CancellationToken cancellationToken);
}
