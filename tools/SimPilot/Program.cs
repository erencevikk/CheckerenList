// SimPilot: a crude test pilot for the PMDG 737 in the simulator, used once to bring the flight checklists up
// (asked for on 29.11.2026). Takes off along the runway it stands on, climbs, comes back to the same runway and
// lands. It moves the controls through ordinary SimConnect events. Create docs\simtest\kayitlar\birak to make it
// let go (throttle idle, controls centred, exit).
//
//   SimPilot check            on the ground: move each control a little and print what the aircraft does
//   SimPilot fly              take off, fly the pattern, land, stop
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using CheckerenList.Sim;

var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "CheckerenList.sln"))) root = Path.GetDirectoryName(root);
if (root is null) return 2;
string folder = Path.Combine(root, "docs", "simtest", "kayitlar");
string letGo = Path.Combine(folder, "birak");
File.Delete(letGo);

// The app's adapter finds SimConnect.dll and tells which aircraft is loaded.
using (var app = new MsfsSource(() => ""))
{
    CheckerenList.Core.Snapshot seen = new();
    for (var until = DateTime.UtcNow.AddSeconds(12); DateTime.UtcNow < until; await Task.Delay(250))
    {
        seen = await app.PollAsync(default);
        if (seen.Connected && seen.Aircraft.Path.Length > 0) break;
    }
    if (!seen.Aircraft.Path.Contains("PMDG 737-", StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("PMDG 737 yüklü değil"); return 1; }
}
NativeLibrary.SetDllImportResolver(typeof(Native).Assembly,
    (n, _, _) => n == "SimConnect.dll" ? NativeLibrary.Load(MsfsSource.LibraryPath!) : 0);
if (Native.Open(out var h, "CheckerenList SimPilot", 0, 0, 0, 0) < 0) return 1;

string header = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    @"Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\Packages\Community\pmdg-aircraft-738\Documentation\SDK\PMDG_NG3_SDK.h"), Encoding.Latin1);
uint Pmdg(string name) => 0x00011000 + uint.Parse(Regex.Match(header, @"#define\s+" + name + @"\s+\(THIRD_PARTY_EVENT_ID_MIN\s*\+\s*(\d+)\)").Groups[1].Value);

(string Name, string Unit)[] fields =
[
    ("PLANE PITCH DEGREES", "degrees"), ("PLANE BANK DEGREES", "degrees"), ("PLANE HEADING DEGREES TRUE", "degrees"),
    ("AIRSPEED INDICATED", "knots"), ("VERTICAL SPEED", "feet per minute"), ("PLANE ALTITUDE", "feet"),
    ("PLANE ALT ABOVE GROUND", "feet"), ("SIM ON GROUND", "Bool"), ("PLANE LATITUDE", "degrees"), ("PLANE LONGITUDE", "degrees"),
    ("GROUND VELOCITY", "knots"), ("GPS GROUND TRUE TRACK", "degrees"), ("ELEVATOR DEFLECTION", "degrees"),
    ("AILERON LEFT DEFLECTION", "degrees"), ("RUDDER DEFLECTION", "degrees"), ("GEAR HANDLE POSITION", "Bool"),
    ("FLAPS HANDLE INDEX", "number"), ("TURB ENG N1:1", "percent"), ("ELEVATOR TRIM POSITION", "degrees"),
    ("SIMULATION RATE", "number")
];
foreach (var f in fields) Native.Add(h, 1, f.Name, f.Unit, 4, 0, uint.MaxValue);
Native.Request(h, 1, 1, 0, 3 /* every sim frame */, 0, 0, 1, 0);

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

var ids = new Dictionary<string, uint>();
uint next = 10;
void Event(string name, int value)
{
    if (!ids.TryGetValue(name, out var id)) { ids[name] = id = next++; Native.Map(h, id, name); }
    Native.Transmit(h, 0, id, unchecked((uint)value), 1, 0x10);
}
async Task Click(string pmdg, bool right = false)
{
    string target = "#" + Pmdg(pmdg);
    Event(target, unchecked((int)(right ? 0x80000000u : 0x20000000u)));
    await Task.Delay(100);
    Event(target, right ? 0x00080000 : 0x00020000);
}
// -1..1 on every control; sign conventions are found by "check" and corrected here.
double signElevator = -1, signAileron = -1, signRudder = -1;
int Axis(double v) => (int)Math.Round(Math.Clamp(v, -1, 1) * 16383);
void Elevator(double up) => Event("AXIS_ELEVATOR_SET", Axis(signElevator * up));
void Aileron(double right) => Event("AXIS_AILERONS_SET", Axis(signAileron * right));
void Rudder(double right) => Event("AXIS_RUDDER_SET", Axis(signRudder * right));
void Throttle(double zeroToOne)
{
    int v = Axis(zeroToOne * 2 - 1);
    Event("AXIS_THROTTLE1_SET", v);
    Event("AXIS_THROTTLE2_SET", v);
}
void Brakes(double zeroToOne)
{
    int v = Axis(zeroToOne * 2 - 1);
    Event("AXIS_LEFT_BRAKE_SET", v);
    Event("AXIS_RIGHT_BRAKE_SET", v);
}

for (int i = 0; i < 200 && !have; i++) { Pump(); await Task.Delay(30); }
if (!have) { Console.WriteLine("veri gelmedi"); return 1; }

if (args is ["check"])
{
    async Task Hold(Action send, string label)
    {
        for (int i = 0; i < 60; i++) { send(); Pump(); await Task.Delay(30); }
        Console.WriteLine(FormattableString.Invariant($"{label}: elevator={d[12]:0.00} aileronL={d[13]:0.00} rudder={d[14]:0.00} N1={d[17]:0.0}"));
    }
    await Hold(() => { Event("AXIS_ELEVATOR_SET", 0); Event("AXIS_AILERONS_SET", 0); Event("AXIS_RUDDER_SET", 0); }, "centred");
    await Hold(() => Event("AXIS_ELEVATOR_SET", 8000), "elevator +8000");
    await Hold(() => Event("AXIS_ELEVATOR_SET", -8000), "elevator -8000");
    await Hold(() => { Event("AXIS_ELEVATOR_SET", 0); Event("AXIS_AILERONS_SET", 8000); }, "aileron +8000");
    await Hold(() => { Event("AXIS_AILERONS_SET", 0); Event("AXIS_RUDDER_SET", 8000); }, "rudder +8000");
    await Hold(() => Event("AXIS_RUDDER_SET", 0), "centred again");
    Console.WriteLine(FormattableString.Invariant($"heading={d[2]:0.0} lat={d[8]:0.00000} lon={d[9]:0.00000} alt={d[5]:0} agl={d[6]:0.0} trim={d[18]:0.00} gear={d[15]} flaps={d[16]}"));
    Native.Close(h);
    return 0;
}
bool resume = args is ["resume", _, _, _, _, _];
if (!resume && args is not ["fly", ..]) { Console.WriteLine("check | fly | resume <state> <runway> <lat0> <lon0> <elevation>"); return 2; }

using var log = new StreamWriter(Path.Combine(folder, $"ucus_{DateTime.Now:HHmmss}.csv")) { AutoFlush = true };
// resume: no countdown, take the controls at once
log.WriteLine("t;state;ias;vs;alt;agl;pitch;bank;hdg;along_nm;cross_nm;thr;elev;gear;flaps;n1");

double Arg(int i) => double.Parse(args[i], CultureInfo.InvariantCulture);
double runway = resume ? Arg(2) : d[2], lat0 = resume ? Arg(3) : d[8], lon0 = resume ? Arg(4) : d[9], elevation = resume ? Arg(5) : d[5] - d[6];
double aimNm = 0.75; // touch-down aim point beyond the place the take-off roll started
(double Along, double Cross) Where()
{
    double north = (d[8] - lat0) * 60, east = (d[9] - lon0) * 60 * Math.Cos(lat0 * Math.PI / 180);
    double r = runway * Math.PI / 180;
    return (north * Math.Cos(r) + east * Math.Sin(r), -north * Math.Sin(r) + east * Math.Cos(r));
}
static double Wrap(double a) => (a % 360 + 540) % 360 - 180;

string state = "roll";
bool rudderChecked = false; int wrongWay = 0; double lastOff = 0;
double elevatorI = 0.05, throttle = 0, pitchTarget = 0, lastPitch = -d[0], lastBank = -d[1], bankTarget = 0, vsSmooth = 0;
if (resume) { state = args[1]; throttle = 0.75; bankTarget = -d[1]; pitchTarget = -d[0]; }
double aoa = 4, throttleI = resume ? 0.7 : 0.88, iasTrend = 0, lastIas = d[3], stick = -d[0];
var clock = System.Diagnostics.Stopwatch.StartNew();
double last = clock.Elapsed.TotalSeconds, lastLog = 0, lastTrim = 0, since = 0, lastSwitch = 0;
Console.WriteLine(FormattableString.Invariant($"başlangıç: pist yönü {runway:0.0}, yükseklik {elevation:0} ft"));
void Say(string s) { state = s; since = clock.Elapsed.TotalSeconds; Console.WriteLine($"{DateTime.Now:HH:mm:ss} {s}"); }

while (clock.Elapsed.TotalMinutes < 40 && !File.Exists(letGo))
{
    await Task.Delay(33);
    Pump();
    double now = clock.Elapsed.TotalSeconds, dt = Math.Clamp(now - last, 0.01, 0.2);
    last = now;
    // Nose up and right wing down are positive here; the simulator's own signs are the other way round.
    double pitch = -d[0], bank = -d[1], heading = d[2], ias = d[3], vs = d[4], alt = d[5], agl = d[6] - 8, gs = d[10], track = d[11];
    bool ground = d[7] > 0.5;
    double pitchRate = (pitch - lastPitch) / dt, rollRate = (bank - lastBank) / dt;
    lastPitch = pitch; lastBank = bank;
    vsSmooth += (vs - vsSmooth) * Math.Min(1, dt * 3);
    var (along, cross) = Where();

    double? wantVs = null, wantSpeed = null, wantHeading = null, wantPitch = null;
    bool flyingControl = !ground;
    int gear = (int)d[15], flaps = (int)d[16];
    // PMDG switches: one click at a time, and look again before the next one.
    async Task Gear(bool down)
    {
        if ((gear == 1) != down && now - lastSwitch > 2.5) { lastSwitch = now; await Click("EVT_GEAR_LEVER", right: !down); }
    }
    async Task Flaps(int degrees)
    {
        int wanted = degrees switch { 0 => 0, 1 => 1, 5 => 3, 15 => 5, 30 => 7, 40 => 8, _ => flaps };
        if (flaps != wanted && now - lastSwitch > 2.5)
        {
            lastSwitch = now;
            await Click("EVT_CONTROL_STAND_FLAPS_LEVER_" + degrees);
        }
    }

    switch (state)
    {
        case "roll":
            throttle = Math.Min(0.88, throttle + dt * 0.25);
            if (ias > 80 && now - since > 3) Brakes(0);
            double steer = Math.Clamp(Wrap(runway - heading) * 0.06 - cross * 25, -0.5, 0.5);
            Rudder(steer);
            // The rudder's direction was not confirmed on the ground: if the nose keeps going the wrong way, turn it round.
            double off = Wrap(heading - runway);
            if (!rudderChecked && Math.Abs(off) > 3 && Math.Sign(off) == -Math.Sign(steer) && Math.Abs(off) > Math.Abs(lastOff) && gs < 70)
            {
                if (++wrongWay > 20) { signRudder = -signRudder; rudderChecked = true; Console.WriteLine("dümen yönü ters çevrildi"); }
            }
            else if (Math.Abs(off) <= 3) wrongWay = 0;
            lastOff = off;
            if (Math.Abs(off) > 15 && ias < 120) Say("abort");
            Aileron(Math.Clamp(-bank * 0.05, -0.3, 0.3));
            if (ias > 145) { pitchTarget = Math.Min(13, pitchTarget + dt * 3); flyingControl = true; wantPitch = pitchTarget; wantHeading = null; }
            else Elevator(0);
            if (!ground && agl > 30) Say("lift");
            if (along > 1.9 && ground && ias < 120) { Say("abort"); }
            break;
        case "abort":
            throttle = 0; Brakes(1); Rudder(Math.Clamp(Wrap(runway - heading) * 0.06 - cross * 25, -0.5, 0.5)); Elevator(0);
            if (gs < 1) Say("stopped");
            break;
        case "lift":
            throttle = 0.9; wantPitch = 13; wantHeading = runway; Rudder(0);
            if (vsSmooth > 500 && agl > 100) await Gear(false);
            if (agl > 2200) Say("clean");
            break;
        case "clean": // flaps up in the climb: After takeoff
            wantVs = 1800; wantSpeed = 225; wantHeading = runway;
            await Gear(false);
            if (ias > 195 && flaps > 1) await Flaps(1);
            else if (ias > 205 && flaps == 1) await Flaps(0);
            if (flaps == 0 && agl > 3500) Say("climb");
            break;
        case "climb":
            wantVs = alt > 10800 ? Math.Clamp((11500 - alt) * 4, 0, 1800) : 2200; wantSpeed = 240; wantHeading = runway;
            if (alt > 11300) Say("level");
            break;
        case "level":
            wantVs = Math.Clamp((11500 - alt) * 4, -500, 500); wantSpeed = 230; wantHeading = Wrap(runway + 90);
            if (cross > 5.0 || now - since > 240) Say("downwind");
            break;
        case "downwind": // back past the runway, descending: Descent, then Approach below 10000 ft
        {
            double goalAlt = elevation + 3500;
            wantVs = alt > goalAlt ? Math.Max(-2000, (goalAlt - alt) * 2.5) : Math.Clamp((goalAlt - alt) * 4, -500, 500);
            wantSpeed = alt > goalAlt + 2000 ? 235 : 210;
            wantHeading = Wrap(runway + 180 + Math.Clamp((cross - 5.0) * 15, -35, 35));
            if (ias < 215 && flaps == 0 && along < 0) await Flaps(1);
            if (along < -13 && alt < goalAlt + 600) Say("base");
            else if (along < -22) Say("base");
            break;
        }
        case "base":
            wantVs = Math.Clamp((elevation + 3000 - alt) * 4, -1200, 600); wantSpeed = 195;
            wantHeading = Wrap(runway - 90);
            if (ias < 205) await Flaps(5);
            if (cross < 1.6) Say("final");
            break;
        case "final": // gear down here: Landing
        {
            double toAim = aimNm - along; // nautical miles still to run
            double slope = elevation + 50 + toAim * 6076 * Math.Tan(3 * Math.PI / 180);
            double onSlope = -gs * 5.31;
            wantVs = alt > slope + 30 ? Math.Max(-1500, onSlope - (alt - slope) * 4)
                : Math.Clamp((slope - alt) * 5 + (toAim < (alt - elevation) * 0.0036 ? onSlope : 0), -1100, 400);
            wantSpeed = toAim > 7 ? 185 : toAim > 4.5 ? 165 : 150;
            double intercept = Math.Clamp(-cross * (toAim > 5 ? 28 : 45), -40, 40);
            wantHeading = Wrap(runway + intercept + Wrap(heading - track));
            if (toAim < 9 && ias < 200) await Gear(true);
            if (toAim < 8 && gear == 1 && ias < 190) await Flaps(15);
            if (toAim < 5 && ias < 172) await Flaps(30);
            if (agl < 60 && Math.Abs(cross) < 0.05) Say("flare");
            else if (agl < 300 && (Math.Abs(cross) > 0.12 || Math.Abs(Wrap(track - runway)) > 12)) Say("around");
            break;
        }
        case "around":
            throttle = 0.92; wantPitch = 12; wantHeading = runway;
            if (agl > 800) { Say("again"); }
            break;
        case "again":
            wantVs = Math.Clamp((elevation + 3000 - alt) * 4, -500, 1500); wantSpeed = 200;
            await Gear(false);
            wantHeading = along < 6 && now - since < 90 ? runway : Wrap(runway + 90);
            if (cross > 4) Say("downwind");
            break;
        case "flare":
            throttle = Math.Max(0, throttle - dt * 0.35);
            wantVs = agl > 25 ? -350 : -140;
            wantHeading = Wrap(runway + Math.Clamp(-cross * 60, -4, 4));
            if (agl < 15) Rudder(Math.Clamp(Wrap(runway - heading) * 0.05, -0.4, 0.4));
            if (ground) Say("rollout");
            break;
        case "rollout":
            throttle = 0; flyingControl = false;
            Rudder(Math.Clamp(Wrap(runway - heading) * 0.07 - cross * 20, -0.6, 0.6));
            Elevator(0); Aileron(Math.Clamp(-bank * 0.05, -0.3, 0.3));
            Brakes(now - since > 2 ? 0.75 : 0.2);
            if (gs < 1) Say("stopped");
            if (!ground && agl > 30) Say("around");
            break;
        case "stopped":
            throttle = 0; flyingControl = false; Brakes(1); Elevator(0); Aileron(0); Rudder(0);
            if (now - since > 100) goto done; // held long enough for "After landing"
            break;
    }

    // Angle of attack as it is now; it changes slowly with speed and flaps.
    double path = ground || gs < 60 ? 0 : Math.Atan(vs / (gs * 101.27)) * 180 / Math.PI;
    if (!ground) aoa += (Math.Clamp(pitch - path, -2, 14) - aoa) * Math.Min(1, dt / 4);
    iasTrend += ((ias - lastIas) / dt - iasTrend) * Math.Min(1, dt);
    lastIas = ias;
    if (flyingControl)
    {
        if (wantSpeed is { } speed)
        {
            double slow = speed - ias - iasTrend * 5;
            throttleI = Math.Clamp(throttleI + slow * 0.0012 * dt, 0.0, 0.9);
            double lever = Math.Clamp(throttleI + slow * 0.012, 0.0, 0.93);
            throttle += Math.Clamp(lever - throttle, -0.15 * dt, 0.15 * dt);
        }
        else throttleI = Math.Min(throttle, 0.9);
        if (wantVs is { } climb)
        {
            // Aim the flight path, not the vertical speed: pitch = wanted path + angle of attack.
            double wantedPath = gs < 60 ? 0 : Math.Atan(climb / (gs * 101.27)) * 180 / Math.PI;
            double aim = Math.Clamp(wantedPath + aoa + (wantedPath - path) * 0.5, -6, 14);
            stick += Math.Clamp(aim - stick, -1.5 * dt, 1.5 * dt);
            wantPitch = stick;
        }
        else if (wantPitch is { } fixedPitch) stick = pitch;
        double target = wantPitch ?? 3;
        double pitchError = target - pitch;
        elevatorI = Math.Clamp(elevatorI + pitchError * 0.03 * dt, -0.7, 0.7);
        double elevator = Math.Clamp(pitchError * 0.06 + elevatorI - pitchRate * 0.07, -1, 1);
        Elevator(elevator);
        // Trim takes over a held force, so that the elevator keeps authority.
        if (!ground && Math.Abs(elevatorI) > 0.22 && now - lastTrim > 0.9)
        {
            lastTrim = now;
            Event(elevatorI > 0 ? "ELEV_TRIM_UP" : "ELEV_TRIM_DN", 0);
        }
        if (!ground)
        {
            double wanted = wantHeading is { } hdg ? Math.Clamp(Wrap(hdg - heading) * 1.4, -27, 27) : 0;
            if (agl < 200) wanted = Math.Clamp(wanted, -6, 6);
            bankTarget += Math.Clamp(wanted - bankTarget, -8 * dt, 8 * dt);
            Aileron(Math.Clamp((bankTarget - bank) * 0.035 - rollRate * 0.03, -0.8, 0.8));
        }
    }
    Throttle(throttle);

    if (now - lastLog > 1)
    {
        lastLog = now;
        log.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{DateTime.Now:HH:mm:ss};{state};{ias:0};{vsSmooth:0};{alt:0};{agl:0};{pitch:0.0};{bank:0.0};{heading:0};{along:0.00};{cross:0.00};{throttle:0.00};{elevatorI:0.00};{gear};{flaps};{d[17]:0}"));
        // Out of control: stop rather than fight it.
        if (!ground && (Math.Abs(bank) > 60 || pitch > 35 || pitch < -25)) Say("upset");
    }
    if (state == "upset") { wantPitch = 5; elevatorI = 0; Aileron(Math.Clamp(-bank * 0.04, -1, 1)); Elevator(Math.Clamp((5 - pitch) * 0.05 - pitchRate * 0.04, -1, 1)); throttle = 0.7; if (Math.Abs(bank) < 15 && Math.Abs(pitch - 5) < 6) Say("again"); }
}
done:
Event("AXIS_ELEVATOR_SET", 0); Event("AXIS_AILERONS_SET", 0); Event("AXIS_RUDDER_SET", 0);
Throttle(0);
Brakes(state == "stopped" ? 1 : 0);
Console.WriteLine($"{DateTime.Now:HH:mm:ss} bitti ({state})");
Native.Close(h);
return 0;

static class Native
{
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Open", CharSet = CharSet.Ansi)] internal static extern int Open(out nint handle, string name, nint window, uint msg, nint ev, uint config);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Close")] internal static extern int Close(nint h);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToDataDefinition", CharSet = CharSet.Ansi)] internal static extern int Add(nint h, uint id, string name, string unit, uint type, float epsilon, uint datum);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestDataOnSimObject")] internal static extern int Request(nint h, uint request, uint definition, uint obj, uint period, uint flags, uint origin, uint interval, uint limit);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetNextDispatch")] internal static extern int Next(nint h, out nint data, out uint size);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_MapClientEventToSimEvent", CharSet = CharSet.Ansi)] internal static extern int Map(nint h, uint id, string name);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_TransmitClientEvent")] internal static extern int Transmit(nint h, uint obj, uint id, uint data, uint group, uint flags);
}
