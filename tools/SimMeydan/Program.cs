// SimMeydan <ICAO>: asks the running simulator for the airport as the loaded scenery defines it (runways, parking
// stands, taxi points and paths) and saves it as JSON, together with where the aircraft is now. Read-only.
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using CheckerenList.Sim;

if (args.Length != 1) { Console.WriteLine("SimMeydan <ICAO>"); return 2; }
string icao = args[0].ToUpperInvariant();
var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "CheckerenList.sln"))) root = Path.GetDirectoryName(root);
if (root is null) return 2;

using (var app = new MsfsSource(() => ""))
{
    for (var until = DateTime.UtcNow.AddSeconds(12); DateTime.UtcNow < until; await Task.Delay(250))
        if ((await app.PollAsync(default)).Connected) break;
}
NativeLibrary.SetDllImportResolver(typeof(Native).Assembly,
    (n, _, _) => n == "SimConnect.dll" ? NativeLibrary.Load(MsfsSource.LibraryPath!) : 0);
if (Native.Open(out var h, "CheckerenList SimMeydan", 0, 0, 0, 0) < 0) return 1;

// Each block lists the fields in the order they come back.
string[] definition =
[
    "OPEN AIRPORT", "LATITUDE", "LONGITUDE", "ALTITUDE",
      "OPEN RUNWAY", "LATITUDE", "LONGITUDE", "HEADING", "LENGTH", "WIDTH", "PRIMARY_NUMBER", "PRIMARY_DESIGNATOR", "SECONDARY_NUMBER", "SECONDARY_DESIGNATOR", "CLOSE RUNWAY",
      "OPEN TAXI_PARKING", "TYPE", "NAME", "NUMBER", "HEADING", "BIAS_X", "BIAS_Z", "RADIUS", "CLOSE TAXI_PARKING",
      "OPEN TAXI_POINT", "TYPE", "BIAS_X", "BIAS_Z", "CLOSE TAXI_POINT",
      "OPEN TAXI_PATH", "TYPE", "WIDTH", "START", "END", "NAME_INDEX", "CLOSE TAXI_PATH",
      "OPEN TAXI_NAME", "NAME", "CLOSE TAXI_NAME",
    "CLOSE AIRPORT"
];
foreach (var field in definition) Native.AddFacility(h, 1, field);
Native.RequestFacility(h, 1, 1, icao, "");

(string, string)[] fields = [("PLANE LATITUDE", "degrees"), ("PLANE LONGITUDE", "degrees"), ("PLANE HEADING DEGREES TRUE", "degrees")];
foreach (var (n, u) in fields) Native.Add(h, 2, n, u, 4, 0, uint.MaxValue);
Native.Request(h, 2, 2, 0, 1 /* once */, 0, 0, 0, 0);

double[] aircraft = new double[3];
object? airport = null;
var runways = new List<object>(); var parking = new List<object>(); var points = new List<object>();
var paths = new List<object>(); var names = new List<string>();
int errors = 0; bool done = false, haveAircraft = false;
for (var until = DateTime.UtcNow.AddSeconds(40); DateTime.UtcNow < until && !(done && haveAircraft);)
{
    if (Native.Next(h, out var p, out uint size) < 0 || p == 0 || size < 12) { await Task.Delay(20); continue; }
    int id = Marshal.ReadInt32(p, 8);
    if (id == 1) errors++;
    else if (id == 8) { Marshal.Copy(p + 40, aircraft, 0, 3); haveAircraft = true; }
    else if (id == 29) done = true;
    else if (id == 28)
    {
        int type = Marshal.ReadInt32(p, 24);
        nint at = p + 40;
        double F64() { var v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(at)); at += 8; return v; }
        float F32() { var v = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(at)); at += 4; return v; }
        int I32() { var v = Marshal.ReadInt32(at); at += 4; return v; }
        switch (type)
        {
            case 0: airport = new { lat = F64(), lon = F64(), alt = F64() }; break;
            case 1: runways.Add(new { lat = F64(), lon = F64(), heading = F32(), length = F32(), width = F32(), primary = I32(), primaryDesignator = I32(), secondary = I32(), secondaryDesignator = I32() }); break;
            case 15: parking.Add(new { type = I32(), name = I32(), number = I32(), heading = F32(), x = F32(), z = F32(), radius = F32() }); break;
            case 14: points.Add(new { type = I32(), x = F32(), z = F32() }); break;
            case 16: paths.Add(new { type = I32(), width = F32(), start = I32(), end = I32(), name = I32() }); break;
            case 17:
                var bytes = new byte[32]; Marshal.Copy(at, bytes, 0, 32);
                names.Add(Encoding.ASCII.GetString(bytes).Split('\0')[0]); break;
        }
    }
}
Native.Close(h);
var folder = Path.Combine(root, "docs", "simtest", "meydan");
Directory.CreateDirectory(folder);
File.WriteAllText(Path.Combine(folder, icao + ".json"), JsonSerializer.Serialize(new
{
    icao, airport, runways, parking, points, paths, names,
    aircraft = new { lat = aircraft[0], lon = aircraft[1], heading = aircraft[2] }
}));
Console.WriteLine($"{icao}: bitti={done} pist={runways.Count} park={parking.Count} nokta={points.Count} yol={paths.Count} isim={names.Count} hata={errors}");
Console.WriteLine(FormattableString.Invariant($"uçak: {aircraft[0]:0.000000} {aircraft[1]:0.000000} yön {aircraft[2]:0.0}"));
return done ? 0 : 1;

static class Native
{
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Open", CharSet = CharSet.Ansi)] internal static extern int Open(out nint handle, string name, nint window, uint msg, nint ev, uint config);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Close")] internal static extern int Close(nint h);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToDataDefinition", CharSet = CharSet.Ansi)] internal static extern int Add(nint h, uint id, string name, string unit, uint type, float epsilon, uint datum);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestDataOnSimObject")] internal static extern int Request(nint h, uint request, uint definition, uint obj, uint period, uint flags, uint origin, uint interval, uint limit);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetNextDispatch")] internal static extern int Next(nint h, out nint data, out uint size);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToFacilityDefinition", CharSet = CharSet.Ansi)] internal static extern int AddFacility(nint h, uint definition, string field);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestFacilityData", CharSet = CharSet.Ansi)] internal static extern int RequestFacility(nint h, uint definition, uint request, string icao, string region);
}
