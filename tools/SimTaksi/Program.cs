// SimTaksi: a ground driver for the simulated airliner, along the loaded scenery's own taxi network (SimMeydan).
//   watch [seconds]                       print position, heading, speed
//   probe                                 small steering and throttle test, short roll
//   push <finalHeading> <metres>          push back with the simulator's tug
//   route <ICAO> <x,z>                    show the path from here
//   drive <ICAO> <x,z> [<x,z> ...]        taxi there (through each point in turn) and stop
// Create docs\simtest\kayitlar\dur-taksi to stop: throttle idle, brakes on.
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using CheckerenList.Sim;

var inv = CultureInfo.InvariantCulture;
var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "CheckerenList.sln"))) root = Path.GetDirectoryName(root);
if (root is null || args.Length == 0) return 2;
string records = Path.Combine(root, "docs", "simtest", "kayitlar");
string stopFile = Path.Combine(records, "dur-taksi");
File.Delete(stopFile);

string loadedAircraft = "";
using (var app = new MsfsSource(() => ""))
    for (var until = DateTime.UtcNow.AddSeconds(12); DateTime.UtcNow < until; await Task.Delay(250))
    {
        var seen = await app.PollAsync(default);
        if (seen.Connected && seen.Aircraft.Path.Length > 0) { loadedAircraft = seen.Aircraft.Path; break; }
    }
bool isIfly = loadedAircraft.Contains("iFly 737-MAX", StringComparison.OrdinalIgnoreCase);
NativeLibrary.SetDllImportResolver(typeof(Native).Assembly,
    (n, _, _) => n == "SimConnect.dll" ? NativeLibrary.Load(MsfsSource.LibraryPath!) : 0);
if (Native.Open(out var h, "CheckerenList SimTaksi", 0, 0, 0, 0) < 0) return 1;

(string, string)[] fields =
[
    ("PLANE LATITUDE", "degrees"), ("PLANE LONGITUDE", "degrees"), ("PLANE HEADING DEGREES TRUE", "degrees"),
    ("GROUND VELOCITY", "knots"), ("VELOCITY BODY Z", "knots"), ("PUSHBACK STATE", "Enum"), ("TURB ENG N1:1", "percent"),
    ("GENERAL ENG THROTTLE LEVER POSITION:1", "percent"), ("BRAKE LEFT POSITION", "position"), ("SIM ON GROUND", "Bool"),
    ("GEAR STEER ANGLE PCT:0", "percent over 100"), ("BRAKE PARKING POSITION", "position")
];
foreach (var (n, u) in fields) Native.Add(h, 1, n, u, 4, 0, uint.MaxValue);
Native.Request(h, 1, 1, 0, 3, 0, 0, 2, 0);
var d = new double[fields.Length];
bool have = false;
void Pump()
{
    for (int i = 0; i < 200; i++)
    {
        if (Native.Next(h, out var p, out uint size) < 0 || p == 0 || size < 12) break;
        if (Marshal.ReadInt32(p, 8) == 8 && size >= 40 + d.Length * 8) { Marshal.Copy(p + 40, d, 0, d.Length); have = true; }
    }
}
for (int i = 0; i < 300 && !have; i++) { Pump(); await Task.Delay(30); }
if (!have) { Console.WriteLine("veri yok"); return 1; }

var ids = new Dictionary<string, uint>();
uint next = 10;
void Event(string name, long value)
{
    if (!ids.TryGetValue(name, out var id)) { ids[name] = id = next++; Native.Map(h, id, name); }
    Native.Transmit(h, 0, id, unchecked((uint)value), 1, 0x10);
}
int Axis(double v) => (int)Math.Round(Math.Clamp(v, -1, 1) * 16383);
// Right is positive here; the simulator's axes are the other way round (checked on the PMDG for the elevator and ailerons).
void Steer(double right) { Event("AXIS_RUDDER_SET", Axis(-right)); Event("AXIS_STEERING_SET", Axis(-right)); }
void Throttle(double zeroToOne) { int v = Axis(zeroToOne * 2 - 1); Event("AXIS_THROTTLE1_SET", v); Event("AXIS_THROTTLE2_SET", v); }
void Brakes(double zeroToOne) { int v = Axis(zeroToOne * 2 - 1); Event("AXIS_LEFT_BRAKE_SET", v); Event("AXIS_RIGHT_BRAKE_SET", v); }
static double Wrap(double a) => (a % 360 + 540) % 360 - 180;
// The aircraft's own parking brake: the sure way to stop it. Used whenever a drive does not end as planned.
// Fenix: its lever variable. iFly: its cockpit click codes, 8 sets and 7 releases (found live on 29.11.2026).
Native.Add(h, 6, isIfly ? "L:VC_Gear_trigger_VAL" : "L:S_MIP_PARKING_BRAKE", "number", 4, 0, uint.MaxValue);
void ParkingBrake(bool set) { var v = new double[] { isIfly ? (set ? 8 : 7) : (set ? 1 : 0) }; Native.SetData(h, 6, 0, 0, 0, sizeof(double), v); }

string State() => string.Format(inv, "lat={0:0.000000} lon={1:0.000000} hdg={2:0.0} gs={3:0.0} fwd={4:0.0} push={5} n1={6:0.0} thr={7:0.0} brk={8:0.00} steer={9:0.00} pb={10}", d[0], d[1], d[2], d[3], d[4], d[5], d[6], d[7], d[8], d[10], d[11]);
async Task Run(double seconds, Action each, bool print = false)
{
    var start = DateTime.UtcNow; double lastPrint = -9;
    while ((DateTime.UtcNow - start).TotalSeconds < seconds && !File.Exists(stopFile))
    {
        each(); Pump(); await Task.Delay(40);
        double t = (DateTime.UtcNow - start).TotalSeconds;
        if (print && t - lastPrint >= 2) { lastPrint = t; Console.WriteLine(State()); }
    }
}

if (args[0] == "watch") { await Run(args.Length > 1 ? double.Parse(args[1], inv) : 5, () => { }, true); Console.WriteLine(State()); return 0; }

if (args[0] == "probe")
{
    Console.WriteLine("durgun: " + State());
    Console.WriteLine("-- gaz kolları: -1 / yarım / rölanti");
    await Run(3, () => { Brakes(1); Throttle(0); }); Console.WriteLine("axis -16383: " + State());
    await Run(3, () => { Brakes(1); Throttle(0.2); }); Console.WriteLine("axis 20%:    " + State());
    await Run(3, () => { Brakes(1); Throttle(0); });
    Console.WriteLine("-- dümen sağ (duruyorken)");
    await Run(3, () => { Brakes(1); Steer(0.8); }); Console.WriteLine("steer +0.8:  " + State());
    await Run(2, () => { Brakes(1); Steer(0); });
    Native.Close(h);
    return 0;
}

if (args[0] == "nudge")
{
    double lat1 = d[0], lon1 = d[1], most = 0;
    double Moved() => Math.Sqrt(Math.Pow((d[0] - lat1) * 111320, 2) + Math.Pow((d[1] - lon1) * 111320 * Math.Cos(lat1 * Math.PI / 180), 2));
    var t0 = DateTime.UtcNow;
    while ((DateTime.UtcNow - t0).TotalSeconds < 12 && !File.Exists(stopFile))
    {
        Pump(); most = Math.Max(most, d[3]);
        if (d[3] > 2 || Moved() > 5) break;
        Brakes(0); Throttle(Math.Min(0.28, 0.04 + (DateTime.UtcNow - t0).TotalSeconds * 0.03)); await Task.Delay(40);
    }
    Console.WriteLine(string.Format(inv, "en yüksek hız {0:0.0} kt, yol {1:0.0} m | {2}", most, Moved(), State()));
    await Run(5, () => { Throttle(0); Brakes(0.8); });
    Brakes(0);
    Console.WriteLine(State());
    Native.Close(h);
    return 0;
}

if (args[0] == "push") { Console.WriteLine("Geri itme kaldırıldı: hız yazma yöntemi uçağı kontrolden çıkardı (29.11.2026)."); Native.Close(h); return 1; }

// ---- route and drive ----
string icao = args[1].ToUpperInvariant();
using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "docs", "simtest", "meydan", icao + ".json")));
var j = json.RootElement;
double alat = j.GetProperty("airport").GetProperty("lat").GetDouble(), alon = j.GetProperty("airport").GetProperty("lon").GetDouble();
double scale = Math.Cos(alat * Math.PI / 180);
(double X, double Z) Local(double lat, double lon) => ((lon - alon) * 111320 * scale, (lat - alat) * 111320);
var pts = j.GetProperty("points").EnumerateArray().Select(e => (X: e.GetProperty("x").GetDouble(), Z: e.GetProperty("z").GetDouble())).ToList();
var edges = new Dictionary<int, List<(int To, double Len, bool Runway)>>();
void Link(int a, int b, bool runway)
{
    if (a < 0 || b < 0 || a >= pts.Count || b >= pts.Count || a == b) return;
    double len = Math.Sqrt(Math.Pow(pts[a].X - pts[b].X, 2) + Math.Pow(pts[a].Z - pts[b].Z, 2));
    (edges.TryGetValue(a, out var l) ? l : edges[a] = []).Add((b, len, runway));
    (edges.TryGetValue(b, out var m) ? m : edges[b] = []).Add((a, len, runway));
}
foreach (var p in j.GetProperty("paths").EnumerateArray())
{
    int type = p.GetProperty("type").GetInt32();
    if (type is 1 or 2 or 4) Link(p.GetProperty("start").GetInt32(), p.GetProperty("end").GetInt32(), type == 2);
}
static double Bearing((double X, double Z) a, (double X, double Z) b) => (Math.Atan2(b.X - a.X, b.Z - a.Z) * 180 / Math.PI + 360) % 360;
static double Dist((double X, double Z) a, (double X, double Z) b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Z - b.Z, 2));

// Shortest path where the aircraft never has to turn more sharply than it can: state = (node, node it came from).
List<(double X, double Z)>? Find((double X, double Z) from, double heading, (double X, double Z) goal)
{
    int target = edges.Keys.MinBy(n => Dist(pts[n], goal));
    var queue = new PriorityQueue<(int Node, int From), double>();
    var best = new Dictionary<(int, int), double>();
    var back = new Dictionary<(int, int), (int, int)>();
    foreach (var n in edges.Keys.Where(n => Dist(pts[n], from) < 140))
    {
        double off = Math.Abs(Wrap(Bearing(from, pts[n]) - heading));
        double dist = Dist(pts[n], from);
        if (off > (dist < 8 ? 180 : 65)) continue;
        double cost = dist * 1.5 + off * 1.2;
        best[(n, -1)] = cost; queue.Enqueue((n, -1), cost);
    }
    while (queue.TryDequeue(out var s, out double cost))
    {
        if (cost > best[(s.Node, s.From)]) continue;
        if (s.Node == target)
        {
            var chain = new List<(double, double)>();
            var at = (s.Node, s.From);
            while (true) { chain.Add(pts[at.Item1]); if (!back.TryGetValue(at, out var prev)) break; at = prev; }
            chain.Reverse();
            chain.Insert(0, from);
            return chain;
        }
        var arrive = s.From < 0 ? Bearing(from, pts[s.Node]) : Bearing(pts[s.From], pts[s.Node]);
        foreach (var (to, len, runway) in edges[s.Node])
        {
            if (to == s.From) continue;
            double turn = Math.Abs(Wrap(Bearing(pts[s.Node], pts[to]) - arrive));
            if (len > 4 && turn > 100) continue;
            double add = len * (runway ? 1.6 : 1.0) + (turn > 30 ? turn * 0.8 : turn * 0.1);
            var key = (to, s.Node);
            if (!best.TryGetValue(key, out var old) || cost + add < old) { best[key] = cost + add; back[key] = (s.Node, s.From); queue.Enqueue(key, cost + add); }
        }
    }
    return null;
}

var goals = args.Skip(2).Select(a => { var p = a.Split(','); return (X: double.Parse(p[0], inv), Z: double.Parse(p[1], inv)); }).ToList();
var here = Local(d[0], d[1]);
var route = new List<(double X, double Z)> { here };
double dirNow = d[2];
foreach (var g in goals)
{
    var leg = Find(route[^1], dirNow, g);
    if (leg is null) { Console.WriteLine(string.Format(inv, "yol bulunamadı: {0:0},{1:0}", g.X, g.Z)); return 1; }
    route.AddRange(leg.Skip(1));
    if (route.Count > 1) dirNow = Bearing(route[^2], route[^1]);
}
double total = route.Zip(route.Skip(1), Dist).Sum();
Console.WriteLine(string.Format(inv, "yol: {0} nokta, {1:0} m; başlangıç {2:0},{3:0} yön {4:0}; son {5:0},{6:0}", route.Count, total, here.X, here.Z, d[2], route[^1].X, route[^1].Z));
double shown = 0, last = d[2];
foreach (var (a, b) in route.Zip(route.Skip(1)))
{
    double brg = Bearing(a, b), len = Dist(a, b);
    if (Math.Abs(Wrap(brg - last)) > 25) { Console.WriteLine(string.Format(inv, "  {0:0} m sonra dönüş {1:+0;-0}° -> {2:0}° ({3:0},{4:0})", shown, Wrap(brg - last), brg, a.X, a.Z)); last = brg; shown = 0; }
    shown += len;
}
if (args[0] == "route") return 0;

// densify, then follow
var line = new List<(double X, double Z)>();
foreach (var (a, b) in route.Zip(route.Skip(1)))
{
    int n = Math.Max(1, (int)(Dist(a, b) / 3));
    for (int i = 0; i < n; i++) line.Add((a.X + (b.X - a.X) * i / n, a.Z + (b.Z - a.Z) * i / n));
}
line.Add(route[^1]);
var along = new double[line.Count];
for (int i = 1; i < line.Count; i++) along[i] = along[i - 1] + Dist(line[i - 1], line[i]);

using var log = new StreamWriter(Path.Combine(records, $"taksi_{DateTime.Now:HHmmss}.csv")) { AutoFlush = true };
log.WriteLine("t;s;kalan;gs;hedef;hdg;sapma;yanal;steer;thr;fren");
int nearest = 0;
double throttle = 0.0, lastLog = 0;
var watch = System.Diagnostics.Stopwatch.StartNew();
double previous = 0, stuckSince = 0;
string result = "durduruldu";
ParkingBrake(false);
while (!File.Exists(stopFile) && watch.Elapsed.TotalMinutes < 25)
{
    await Task.Delay(40);
    Pump();
    double now = watch.Elapsed.TotalSeconds, dt = Math.Clamp(now - previous, 0.01, 0.2);
    previous = now;
    var me = Local(d[0], d[1]);
    // The steering is at the nose, the position is near the centre of gravity: look from a little ahead.
    var nose = (X: me.X + Math.Sin(d[2] * Math.PI / 180) * 6, Z: me.Z + Math.Cos(d[2] * Math.PI / 180) * 6);
    for (int i = nearest; i < Math.Min(line.Count, nearest + 25); i++)
        if (Dist(line[i], nose) <= Dist(line[nearest], nose)) nearest = i;
    double gs = d[3], remaining = along[^1] - along[nearest], lateral = Dist(line[nearest], nose);
    double look = 9 + gs * 0.9;
    int aim = nearest; while (aim < line.Count - 1 && along[aim] - along[nearest] < look) aim++;
    double error = Wrap(Bearing(nose, line[aim]) - d[2]);
    if (remaining < 6) { result = "vardı"; break; }
    // Slow down before bends.
    double bend = 0; double? first = null;
    for (int i = nearest; i < line.Count - 4 && along[i] - along[nearest] < 25 + gs * 4; i += 3)
    {
        double b = Bearing(line[i], line[i + 4]); first ??= b;
        bend = Math.Max(bend, Math.Abs(Wrap(b - first.Value)));
    }
    double target = bend > 60 ? 6 : bend > 30 ? 8 : bend > 12 ? 12 : 17;
    if (Math.Abs(error) > 25) target = Math.Min(target, 6);
    if (remaining < 80) target = Math.Min(target, 8);
    if (remaining < 30) target = 4;
    double steer = Math.Clamp(error / 28.0, -1, 1);
    Steer(steer);
    double brake = 0;
    if (gs < target - 1.5) throttle = Math.Min(0.32, throttle + dt * 0.035);
    else if (gs > target + 0.5) throttle = Math.Max(0.0, throttle - dt * 0.2);
    if (gs > target + 2) brake = Math.Clamp((gs - target) * 0.06, 0.12, 0.55);
    Throttle(throttle);
    Brakes(brake);
    // Safety: far off the line, or pushing with throttle and not moving.
    if (gs > 22) { result = "hız sınırı aşıldı"; break; }
    if (lateral > 22 && now > 15) { result = string.Format(inv, "yoldan çıktı ({0:0} m)", lateral); break; }
    if (gs > 0.7) stuckSince = now;
    if (now - stuckSince > 45) { result = "hareket etmiyor"; break; }
    if (now - lastLog > 1)
    {
        lastLog = now;
        log.WriteLine(string.Format(inv, "{0:HH:mm:ss};{1:0};{2:0};{3:0.0};{4:0};{5:0};{6:0};{7:0.0};{8:0.00};{9:0.00};{10:0.00}", DateTime.Now, along[nearest], remaining, gs, target, d[2], error, lateral, steer, throttle, brake));
    }
}
// However the drive ends, leave the aircraft held: at idle it would creep once the pedals are released.
if (result != "vardı") ParkingBrake(true);
for (int i = 0; i < 150; i++) { Throttle(0); Brakes(0.8); Steer(0); Pump(); await Task.Delay(40); }
ParkingBrake(true);
for (int i = 0; i < 25; i++) { Pump(); await Task.Delay(40); }
Brakes(0);
Console.WriteLine(string.Format(inv, "{0}: {1}", result, State()));
Native.Close(h);
return result == "vardı" ? 0 : 1;

static class Native
{
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Open", CharSet = CharSet.Ansi)] internal static extern int Open(out nint handle, string name, nint window, uint msg, nint ev, uint config);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Close")] internal static extern int Close(nint h);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToDataDefinition", CharSet = CharSet.Ansi)] internal static extern int Add(nint h, uint id, string name, string unit, uint type, float epsilon, uint datum);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestDataOnSimObject")] internal static extern int Request(nint h, uint request, uint definition, uint obj, uint period, uint flags, uint origin, uint interval, uint limit);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetNextDispatch")] internal static extern int Next(nint h, out nint data, out uint size);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_MapClientEventToSimEvent", CharSet = CharSet.Ansi)] internal static extern int Map(nint h, uint id, string name);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_SetDataOnSimObject")] internal static extern int SetData(nint h, uint definition, uint obj, uint flags, uint count, uint size, double[] data);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_TransmitClientEvent")] internal static extern int Transmit(nint h, uint obj, uint id, uint data, uint group, uint flags);
}
