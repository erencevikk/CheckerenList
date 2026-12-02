// Fenix A320 AI Pilot: a test pilot for the Fenix A320 in the simulator (29.11.2026), made to bring CheckerenList's
// flight checklists up live. Simulator only. It WRITES to the sim, so it is never part of the app or the release.
// Technique and limits follow the A320 SOP and FCTM the user supplied (kept outside the project, no text copied):
// take-off thrust in two steps, half forward stick to 80 kt, about 3 deg/s rotation, stabilised at 1000 ft or go
// around, flare from about 30 ft without pushing forward. It is not a certified or complete procedure.
// The Fenix flies by wire: the stick asks for a pitch rate / roll rate and neutral holds the flight path, so the
// controller is proportional with damping. Thrust is set by hand with the lever axis.
// Create docs\simtest\kayitlar\birak to make it let go (throttle idle, controls centred, exit).
//
//   FenixA320AIPilot check                                   on the ground: move each control a little, print the response
//   FenixA320AIPilot fly <thrLat> <thrLon> <course> <elevFt> <cruiseFt> <side>
//       takes off along the present heading and lands on the runway given by its threshold and true course;
//       side = +1 / -1: which side of the extended centreline (right / left) to join the final from
//   FenixA320AIPilot resume <state> <thrLat> <thrLon> <course> <elevFt> <cruiseFt> <side> <takeoffHdg>
using System.Globalization;
using System.Runtime.InteropServices;
using CheckerenList.Sim;

var inv = CultureInfo.InvariantCulture;
var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "CheckerenList.sln"))) root = Path.GetDirectoryName(root);
if (root is null || args.Length == 0) return 2;
string folder = Path.Combine(root, "docs", "simtest", "kayitlar");
string letGo = Path.Combine(folder, "birak");
File.Delete(letGo);

using (var app = new MsfsSource(() => ""))
{
    CheckerenList.Core.Snapshot seen = new();
    for (var until = DateTime.UtcNow.AddSeconds(12); DateTime.UtcNow < until; await Task.Delay(250))
    {
        seen = await app.PollAsync(default);
        if (seen.Connected && seen.Aircraft.Path.Length > 0) break;
    }
    if (!seen.Aircraft.Path.Contains("FNX_32X", StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("Fenix yüklü değil"); return 1; }
}
NativeLibrary.SetDllImportResolver(typeof(Native).Assembly,
    (n, _, _) => n == "SimConnect.dll" ? NativeLibrary.Load(MsfsSource.LibraryPath!) : 0);
if (Native.Open(out var h, "Fenix A320 AI Pilot", 0, 0, 0, 0) < 0) return 1;

(string Name, string Unit)[] fields =
[
    ("PLANE PITCH DEGREES", "degrees"), ("PLANE BANK DEGREES", "degrees"), ("PLANE HEADING DEGREES TRUE", "degrees"),
    ("AIRSPEED INDICATED", "knots"), ("VERTICAL SPEED", "feet per minute"), ("PLANE ALTITUDE", "feet"),
    ("PLANE ALT ABOVE GROUND", "feet"), ("SIM ON GROUND", "Bool"), ("PLANE LATITUDE", "degrees"), ("PLANE LONGITUDE", "degrees"),
    ("GROUND VELOCITY", "knots"), ("GPS GROUND TRUE TRACK", "degrees"), ("ELEVATOR DEFLECTION", "degrees"),
    ("AILERON LEFT DEFLECTION", "degrees"), ("RUDDER DEFLECTION", "degrees"), ("L:S_MIP_GEAR", "number"),
    ("L:S_FC_FLAPS", "number"), ("TURB ENG N1:1", "percent"), ("G FORCE", "GForce"), ("SIMULATION RATE", "number"),
    ("AMBIENT WIND DIRECTION", "degrees"), ("AMBIENT WIND VELOCITY", "knots"), ("TOTAL WEIGHT", "kilograms"),
    ("PLANE TOUCHDOWN NORMAL VELOCITY", "feet per minute"), ("MAGVAR", "degrees"), ("TURB ENG N1:2", "percent"),
    ("FUEL TOTAL QUANTITY WEIGHT", "kilograms"),
    ("L:S_FC_THR_INST_DISCONNECT1", "number")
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
var vars = new Dictionary<string, uint>();
uint nextVar = 100;
void Switch(string name, double value)
{
    if (!vars.TryGetValue(name, out var id)) { vars[name] = id = nextVar++; Native.Add(h, id, "L:" + name, "number", 4, 0, uint.MaxValue); }
    var v = new double[] { value };
    Native.SetData(h, id, 0, 0, 0, sizeof(double), v);
    Console.WriteLine(string.Format(inv, "{0:HH:mm:ss} anahtar {1}={2}", DateTime.Now, name, value));
}
// Positive = nose up / right.  The simulator's axes are the other way round (as on the PMDG and in SimTaksi).
int Axis(double v) => (int)Math.Round(Math.Clamp(v, -1, 1) * 16383);
void Elevator(double up) => Event("AXIS_ELEVATOR_SET", Axis(-up));
void Aileron(double right) => Event("AXIS_AILERONS_SET", Axis(-right));
void Rudder(double right) { Event("AXIS_RUDDER_SET", Axis(-right)); Event("AXIS_STEERING_SET", Axis(-right)); }
void Throttle(double zeroToOne) { int v = Axis(zeroToOne * 2 - 1); Event("AXIS_THROTTLE1_SET", v); Event("AXIS_THROTTLE2_SET", v); }
void Brakes(double zeroToOne) { int v = Axis(zeroToOne * 2 - 1); Event("AXIS_LEFT_BRAKE_SET", v); Event("AXIS_RIGHT_BRAKE_SET", v); }

for (int i = 0; i < 200 && !have; i++) { Pump(); await Task.Delay(30); }
if (!have) { Console.WriteLine("veri gelmedi"); return 1; }

if (args[0] == "check")
{
    string Show() => string.Format(inv, "elev={0:0.0} ailL={1:0.0} rud={2:0.0} n1={3:0.0}/{4:0.0}", d[12], d[13], d[14], d[17], d[25]);
    async Task Hold(Action send, string label)
    {
        for (int i = 0; i < 70; i++) { send(); Pump(); await Task.Delay(30); }
        Console.WriteLine(label + ": " + Show());
    }
    Console.WriteLine(string.Format(inv, "rüzgâr {0:0}°/{1:0} kt, ağırlık {2:0} kg, agl(yerde) {3:0.0} ft, rakım {4:0} ft, yön {5:0.0}, magvar {6:0.0}, flap {7}, takım kolu {8}, yakıt {9:0} kg",
        d[20], d[21], d[22], d[6], d[5] - d[6], d[2], d[24], d[16], d[15], d[26]));
    await Hold(() => { Elevator(0); Aileron(0); Event("AXIS_RUDDER_SET", 0); }, "ortada       ");
    await Hold(() => Elevator(0.5), "burun yukarı ");
    await Hold(() => Elevator(-0.5), "burun aşağı  ");
    await Hold(() => { Elevator(0); Aileron(0.5); }, "yatış sağ    ");
    await Hold(() => Aileron(-0.5), "yatış sol    ");
    await Hold(() => { Aileron(0); Event("AXIS_RUDDER_SET", Axis(-0.5)); }, "dümen sağ    ");
    await Hold(() => Event("AXIS_RUDDER_SET", 0), "ortada       ");
    Native.Close(h);
    return 0;
}

bool resume = args[0] == "resume";
if (!(resume && args.Length == 9) && !(args[0] == "fly" && args.Length is 7 or 10)) { Console.WriteLine("check | fly ... | resume ..."); return 2; }
int a0 = resume ? 2 : 1;
double Arg(int i) => double.Parse(args[i], inv);
double thrLat = Arg(a0), thrLon = Arg(a0 + 1), course = Arg(a0 + 2), elevation = Arg(a0 + 3), cruise = Arg(a0 + 4), side = Math.Sign(Arg(a0 + 5));
double takeoffHdg = resume ? Arg(8) : d[2], startLat = d[8], startLon = d[9], startElev = d[5] - d[6];
double gearHeight = 12; // agl of the aircraft reference point while standing; measured below at the start
if (!resume) gearHeight = d[6];
double weight = d[22];
double factor = Math.Sqrt(Math.Clamp(weight, 45000, 78000) / 62000);
double vr = 140 * factor, vapp = 138 * factor;

static double Wrap(double a) => (a % 360 + 540) % 360 - 180;
// Nautical miles along the landing course from the threshold (negative before it) and to the right of it.
(double Along, double Cross) Where()
{
    double north = (d[8] - thrLat) * 60, east = (d[9] - thrLon) * 60 * Math.Cos(thrLat * Math.PI / 180);
    double r = course * Math.PI / 180;
    return (north * Math.Cos(r) + east * Math.Sin(r), -north * Math.Sin(r) + east * Math.Cos(r));
}
(double Lat, double Lon) At(double along, double cross)
{
    double r = course * Math.PI / 180;
    double north = along * Math.Cos(r) - cross * Math.Sin(r), east = along * Math.Sin(r) + cross * Math.Cos(r);
    return (thrLat + north / 60, thrLon + east / 60 / Math.Cos(thrLat * Math.PI / 180));
}
(double Bearing, double Distance) To((double Lat, double Lon) p)
{
    double north = (p.Lat - d[8]) * 60, east = (p.Lon - d[9]) * 60 * Math.Cos(d[8] * Math.PI / 180);
    return ((Math.Atan2(east, north) * 180 / Math.PI + 360) % 360, Math.Sqrt(north * north + east * east));
}
var entry = At(-17, 3.5 * side); // abeam, outside the final
var gate = At(-12.5, 0);         // on the extended centreline
double gateAlt = elevation + 3800;
// Optional for "fly": a point on the departure runway's centreline and its true course, to hold the take-off roll on it.
double depLat = args[0] == "fly" && args.Length == 10 ? Arg(7) : startLat, depLon = args[0] == "fly" && args.Length == 10 ? Arg(8) : startLon;
if (args[0] == "fly" && args.Length == 10) takeoffHdg = Arg(9);
double OffCentre() // metres right of the departure centreline
{
    double north = (d[8] - depLat) * 111320, east = (d[9] - depLon) * 111320 * Math.Cos(depLat * Math.PI / 180), r = takeoffHdg * Math.PI / 180;
    return -north * Math.Sin(r) + east * Math.Cos(r);
}
double lastHeading = d[2], yawRate = 0;
const double aim = 0.22;         // touch-down aim point beyond the threshold, about 400 m

using var log = new StreamWriter(Path.Combine(folder, $"fenix_ai_{DateTime.Now:HHmmss}.csv")) { AutoFlush = true };
log.WriteLine("t;state;ias;vs;alt;agl;pitch;bank;hdg;along;cross;dist;thr;stick;gear;flaps;n1;g;lat;lon");

string state = resume ? args[1] : "roll";
double throttle = resume ? 0.55 : 0.2, throttleI = 0.55, pitchI = 0, pitchTarget = resume ? -d[0] : 0, bankTarget = resume ? -d[1] : 0;
double lastPitch = -d[0], lastBank = -d[1], lastIas = d[3], iasTrend = 0, vsSmooth = d[4], aoa = 4, stick = -d[0], elevator = 0;
double toga = -1, unstableSince = -1, flarePitch = 2, disconnectRelease = -1;
double lastVsAir = 0, touchdownVs = 0, maxG = 1, maxBank = 0, maxPitch = 0;
bool touched = false;
var clock = System.Diagnostics.Stopwatch.StartNew();
double last = 0, lastLog = 0, since = 0, lastSwitch = -9;
Console.WriteLine(string.Format(inv, "ağırlık {0:0} kg, Vr {1:0}, Vapp {2:0}, kalkış yönü {3:0.0}, rüzgâr {4:0}°/{5:0}", weight, vr, vapp, takeoffHdg, d[20], d[21]));
void Say(string s) { state = s; since = clock.Elapsed.TotalSeconds; Console.WriteLine($"{DateTime.Now:HH:mm:ss} {s}"); }
if (!resume) Switch("S_MIP_PARKING_BRAKE", 0);

while (clock.Elapsed.TotalMinutes < 55 && !File.Exists(letGo))
{
    await Task.Delay(33);
    Pump();
    double now = clock.Elapsed.TotalSeconds, dt = Math.Clamp(now - last, 0.01, 0.2);
    last = now;
    double pitch = -d[0], bank = -d[1], heading = d[2], ias = d[3], vs = d[4], alt = d[5], agl = d[6] - gearHeight, gs = d[10], track = d[11];
    bool ground = d[7] > 0.5;
    double pitchRate = (pitch - lastPitch) / dt, rollRate = (bank - lastBank) / dt;
    lastPitch = pitch; lastBank = bank;
    yawRate += (Wrap(heading - lastHeading) / dt - yawRate) * Math.Min(1, dt * 5);
    lastHeading = heading;
    double groundSteer = Math.Clamp(Wrap(takeoffHdg + Math.Clamp(-OffCentre() * 0.25, -4, 4) - heading) * 0.07 - yawRate * 0.05, -0.35, 0.35);
    vsSmooth += (vs - vsSmooth) * Math.Min(1, dt * 3);
    var (along, cross) = Where();
    double fromStart = Math.Sqrt(Math.Pow((d[8] - startLat) * 60, 2) + Math.Pow((d[9] - startLon) * 60 * Math.Cos(startLat * Math.PI / 180), 2));
    double drift = gs > 60 ? Wrap(heading - track) : 0;
    int gear = (int)Math.Round(d[15]), flaps = (int)Math.Round(d[16]);
    if (!ground) { maxG = Math.Max(maxG, d[18]); maxBank = Math.Max(maxBank, Math.Abs(bank)); maxPitch = Math.Max(maxPitch, pitch); }

    void Gear(bool down) { if ((gear == 1) != down && now - lastSwitch > 3) { lastSwitch = now; Switch("S_MIP_GEAR", down ? 1 : 0); } }
    void Flaps(int wanted) { if (flaps != wanted && now - lastSwitch > 4) { lastSwitch = now; Switch("S_FC_FLAPS", flaps + Math.Sign(wanted - flaps)); } }

    double? wantVs = null, wantSpeed = null, wantHeading = null, wantPitch = null;
    switch (state)
    {
        case "roll":
        {
            // Two steps: about 50 % N1 on both engines first, then full forward (TOGA). On 29.11 a part-way lever
            // left the engines near 60 % and the aircraft ran off the end of the runway.
            bool spooled = Math.Min(d[17], d[25]) >= 42;
            if (toga < 0 && now - since > 3 && spooled) toga = now;
            throttle = toga < 0 ? Math.Min(0.62, throttle + dt * 0.12) : Math.Min(1.0, throttle + dt * 0.8);
            Brakes(0);
            Rudder(groundSteer);
            Aileron(0);
            Elevator(ias < 80 ? -0.45 : ias < 100 ? -0.45 * (100 - ias) / 20 : 0);
            double rolled = fromStart * 1852; // metres since the roll began
            string? reject =
                Math.Abs(Wrap(heading - takeoffHdg)) > 15 && ias < 100 ? "yön bozuldu"
                : toga < 0 && now - since > 20 ? "motorlar ilk adımda yükselmedi"
                : toga >= 0 && now - toga > 8 && Math.Min(d[17], d[25]) < 80 ? "N1 yetersiz"
                : ias < 80 && rolled > 700 ? "80 kt çok geç"
                : ias < vr - 8 && rolled > 1300 ? "ivme yetersiz" : null;
            if (reject is not null && ias < vr - 5)
            {
                Console.WriteLine($"KALKIŞ İPTAL: {reject} (N1 {d[17]:0}/{d[25]:0}, {ias:0} kt, {rolled:0} m)");
                throttle = 0; Brakes(1); Say("abort");
            }
            else if (ias >= vr) Say("rotate");
            break;
        }
        case "abort":
            throttle = 0; Brakes(1); Elevator(0); Aileron(0);
            Rudder(Math.Clamp(Wrap(takeoffHdg - heading) * 0.06, -0.4, 0.4));
            if (gs < 1) { Switch("S_MIP_PARKING_BRAKE", 1); Say("done"); }
            break;
        case "rotate": // about 3 deg/s; pitch held to 12 deg for the flight-report limit (the FCTM target is higher)
            throttle = 1.0; wantHeading = takeoffHdg;
            if (ground) { Rudder(groundSteer); pitchTarget = pitch; }
            else { Rudder(0); pitchTarget = Math.Min(12, Math.Max(pitchTarget, pitch) + dt * 2); }
            wantPitch = Math.Max(pitchTarget, 0);
            if (!ground && agl > 50) Say("lift");
            break;
        case "lift": // gear up with a positive climb; thrust back at the reduction height
            throttle = 1.0; wantPitch = 12; wantHeading = takeoffHdg; Rudder(0);
            if (vsSmooth > 500 && agl > 100) Gear(false);
            if (agl > 1200 || ias > 190)
            {
                // Autothrust off with its own button (press and release), so that the lever alone sets the thrust.
                Switch("S_FC_THR_INST_DISCONNECT1", d[27] + 1); disconnectRelease = now + 0.4;
                throttle = 0.72; throttleI = 0.68; Say("clean");
            }
            break;
        case "clean": // accelerate and retract on speed: After takeoff on the real aircraft
            wantVs = 1500; wantSpeed = 225; wantHeading = takeoffHdg;
            Gear(false);
            if (ias > 190) Flaps(0);
            if (flaps == 0 && agl > 2000) Say("climb");
            break;
        case "climb":
        {
            wantVs = alt > cruise - 700 ? Math.Clamp((cruise - alt) * 3, 0, 1800) : 2000; wantSpeed = 230;
            wantHeading = To(entry).Bearing + drift;
            if (alt > cruise - 150) Say("level");
            if (To(entry).Distance < 4) Say("descent");
            break;
        }
        case "level":
        {
            wantVs = Math.Clamp((cruise - alt) * 4, -500, 500); wantSpeed = 230;
            wantHeading = To(entry).Bearing + drift;
            double needed = Math.Max(0, cruise - gateAlt) / 300; // miles to lose the height at about 3 degrees
            if (To(entry).Distance + 6 < needed || To(entry).Distance < 4) Say("descent");
            break;
        }
        case "descent":
        {
            var (bearing, distance) = To(entry);
            wantVs = alt > gateAlt + 100 ? Math.Max(-1500, -(alt - gateAlt) / Math.Max(1.0, distance + 3) * gs / 60) : Math.Clamp((gateAlt - alt) * 4, -600, 600);
            wantSpeed = distance > 8 ? 230 : 205;
            wantHeading = bearing + drift;
            if (distance < 1.8) Say("join");
            break;
        }
        case "join":
        {
            var (bearing, distance) = To(gate);
            wantVs = Math.Clamp((gateAlt - alt) * 4, -1200, 600);
            wantSpeed = 195; wantHeading = bearing + drift;
            if (ias < 215) Flaps(1);
            if (distance < 2.0 || (Math.Abs(cross) < 0.8 && along > -13.5 && along < -9)) Say("final");
            break;
        }
        case "final": // gear down here: Landing
        {
            double toAim = aim - along;
            double slope = elevation + 20 + toAim * 6076 * Math.Tan(3 * Math.PI / 180);
            double onSlope = -gs * 5.31;
            wantVs = alt > slope + 30 ? Math.Max(-1400, onSlope - (alt - slope) * 4)
                : alt < slope - 80 ? Math.Clamp((slope - alt) * 4 + onSlope, -300, 300)
                : Math.Clamp(onSlope + (slope - alt) * 5, -1100, 0);
            // Level flight until the slope is met from below.
            if (alt < slope - 150) wantVs = Math.Clamp((gateAlt - alt) * 3, -500, 300);
            wantSpeed = toAim > 11 ? 195 : toAim > 8 ? 180 : toAim > 5.5 ? 158 : vapp;
            double intercept = Math.Clamp(-cross * (toAim > 5 ? 30 : 55), -35, 35);
            wantHeading = course + intercept + drift;
            if (flaps < 1 && ias < 215) Flaps(1);
            else if (toAim < 10 && ias < 197) { if (flaps < 2) Flaps(2); else if (toAim < 8.5) Gear(true); }
            if (gear == 1 && toAim < 7 && ias < 182 && flaps >= 2) Flaps(3);
            if (gear == 1 && toAim < 5.5 && ias < 172 && flaps >= 3) Flaps(4);
            // SOP: stabilised by 1000 ft above the field, otherwise go around (checked down to 100 ft).
            string? unstable = agl > 1000 || agl < 100 ? null
                : gear != 1 || flaps < 4 ? "takım veya flap hazır değil"
                : ias < vapp - 6 || ias > vapp + 12 ? "hız dışında"
                : vsSmooth < -1100 ? "alçalma hızlı"
                : Math.Abs(bank) > 7 ? "yatış fazla"
                : pitch < -2.5 || pitch > 10 ? "burun açısı dışında"
                : Math.Abs(cross) > 0.1 ? "orta hattan uzak" : null;
            if (unstable is null) unstableSince = -1; else if (unstableSince < 0) unstableSince = now;
            if (agl < 35 && Math.Abs(cross) < 0.03) { flarePitch = pitch; pitchI = 0; Say("flare"); }
            else if (unstableSince >= 0 && now - unstableSince > 4) { Console.WriteLine($"stabil değil: {unstable}; pas geçiliyor"); unstableSince = -1; Say("around"); }
            else if (agl < 35 && Math.Abs(cross) >= 0.03) Say("around");
            else if (toAim < -0.2 && !ground) Say("around");
            break;
        }
        case "around":
            throttle = Math.Min(1.0, throttle + dt * 0.8); wantPitch = 12; wantHeading = course;
            if (vsSmooth > 500 && agl > 150) Gear(false);
            if (flaps > 3) Flaps(3);
            if (agl > 1000) Say("again");
            break;
        case "again":
            wantVs = Math.Clamp((gateAlt - alt) * 4, -500, 1500); wantSpeed = 205;
            Gear(false);
            if (ias > 190) Flaps(1);
            wantHeading = along < 3 && now - since < 60 ? course : To(At(-17, 3.5 * side)).Bearing + drift;
            if (now - since > 60 && To(entry).Distance < 2.5) Say("join");
            break;
        case "flare": // from about 30 ft: gentle back stick, thrust idle by about 20 ft, never push forward
        {
            if (agl < 20) throttle = Math.Max(0, throttle - dt * 0.5);
            double target = -(70 + Math.Max(0, agl) * 11); // about 70 ft/min at the wheels
            pitchI = Math.Clamp(pitchI + (target - vsSmooth) * 0.0014 * dt, 0, 2.5);
            double want = pitch + (target - vsSmooth) * 0.007 + pitchI;
            // At most about 5 deg above the approach attitude, and well short of a tail strike.
            wantPitch = Math.Clamp(want, flarePitch, Math.Max(flarePitch, Math.Min(flarePitch + 5, 7.5)));
            wantHeading = course + Math.Clamp(-cross * 80, -3, 3);
            if (agl < 12) Rudder(Math.Clamp(Wrap(course - heading) * 0.04, -0.3, 0.3));
            if (ground) Say("rollout");
            break;
        }
        case "rollout":
            throttle = 0;
            Rudder(Math.Clamp(Wrap(course - heading) * 0.07 - cross * 18, -0.5, 0.5));
            Aileron(0);
            // Let the nose down gently.
            Elevator(pitch > 1 && pitchRate < -3 ? 0.25 : pitch > 1 ? -0.05 : 0);
            Brakes(now - since > 3 && pitch < 3 ? (gs > 40 ? 0.45 : 0.3) : 0);
            if (!ground && agl > 30) Say("around");
            if (gs < 8) Say("stopping");
            break;
        case "stopping":
            throttle = 0; Brakes(0.5); Elevator(0); Aileron(0); Rudder(0);
            if (gs < 0.5) { Switch("S_MIP_PARKING_BRAKE", 1); Say("done"); }
            break;
    }

    if (!ground) { lastVsAir = vs; touched = false; }
    else if (!touched && (state is "flare" or "rollout")) { touched = true; touchdownVs = lastVsAir; Console.WriteLine(string.Format(inv, "konma: {0:0} ft/dk, sim değeri {1:0}, G {2:0.00}, yatış {3:0.0}, yan açı {4:0.0}, merkezden {5:0} m, eşikten {6:0} m", touchdownVs, d[23], d[18], bank, Wrap(heading - track), cross * 1852, along * 1852)); }

    double path = ground || gs < 60 ? 0 : Math.Atan(vs / (gs * 101.27)) * 180 / Math.PI;
    if (!ground) aoa += (Math.Clamp(pitch - path, -1, 12) - aoa) * Math.Min(1, dt / 4);
    iasTrend += ((ias - lastIas) / dt - iasTrend) * Math.Min(1, dt);
    lastIas = ias;
    if (disconnectRelease > 0 && now > disconnectRelease) { disconnectRelease = -1; Switch("S_FC_THR_INST_DISCONNECT1", d[27] + 1); }
    bool flying = !ground || state == "rotate";
    if (wantSpeed is { } speed)
    {
        double slow = speed - ias - iasTrend * 5;
        throttleI = Math.Clamp(throttleI + slow * 0.0012 * dt, 0.0, 0.85);
        double lever = Math.Clamp(throttleI + slow * 0.012, 0.0, 0.9);
        throttle += Math.Clamp(lever - throttle, -0.12 * dt, 0.12 * dt);
    }
    else throttleI = Math.Clamp(throttle, 0.2, 0.75);
    if (flying && state is not ("rollout" or "stopping" or "abort" or "done"))
    {
        if (wantVs is { } climb)
        {
            double wantedPath = gs < 60 ? 0 : Math.Atan(climb / (gs * 101.27)) * 180 / Math.PI;
            double target = Math.Clamp(wantedPath + aoa + (wantedPath - path) * 0.5, -5, 11.5);
            stick += Math.Clamp(target - stick, -1.5 * dt, 1.5 * dt);
            wantPitch = stick;
        }
        else stick = pitch;
        double pitchError = (wantPitch ?? 3) - pitch;
        double goal = Math.Clamp(pitchError * 0.09 - pitchRate * 0.05, -0.6, 0.6);
        // On the ground the stick moves the elevator itself: steer the rotation rate towards 3 deg/s.
        if (state == "rotate" && ground) goal = Math.Clamp(0.45 + (3 - pitchRate) * 0.08, 0.1, 0.7);
        if (state == "flare") goal = Math.Max(goal, 0);
        elevator += Math.Clamp(goal - elevator, -2.0 * dt, 2.0 * dt);
        Elevator(elevator);
        if (!ground)
        {
            double wanted = wantHeading is { } hdg ? Math.Clamp(Wrap(hdg - heading) * 1.3, -23, 23) : 0;
            if (agl < 200) wanted = Math.Clamp(wanted, -5, 5);
            bankTarget += Math.Clamp(wanted - bankTarget, -6 * dt, 6 * dt);
            double roll = (bankTarget - bank) * 0.06 - rollRate * 0.02;
            Aileron(Math.Abs(bankTarget - bank) < 0.4 && Math.Abs(rollRate) < 0.5 ? 0 : Math.Clamp(roll, -0.6, 0.6));
        }
    }
    Throttle(throttle);

    if (now - lastLog > 1)
    {
        lastLog = now;
        log.WriteLine(string.Create(inv,
            $"{DateTime.Now:HH:mm:ss};{state};{ias:0};{vsSmooth:0};{alt:0};{agl:0};{pitch:0.0};{bank:0.0};{heading:0};{along:0.00};{cross:0.00};{(state is "roll" or "rotate" ? OffCentre() : To(entry).Distance):0.0};{throttle:0.00};{elevator:0.00};{gear};{flaps};{d[17]:0};{d[18]:0.00};{d[8]:0.00000};{d[9]:0.00000}"));
        if (d[19] != 1) Console.WriteLine("sim hızı " + d[19].ToString(inv));
        if (!ground && state != "upset" && (Math.Abs(bank) > 45 || pitch > 22 || pitch < -15 || (ias < 100 && agl > 100))) Say("upset");
    }
    if (state == "upset")
    {
        throttle = 0.85; Aileron(Math.Clamp(-bank * 0.04, -0.7, 0.7)); Elevator(Math.Clamp((5 - pitch) * 0.07 - pitchRate * 0.05, -0.6, 0.6)); Throttle(throttle);
        if (Math.Abs(bank) < 10 && Math.Abs(pitch - 5) < 5 && ias > 150) { bankTarget = bank; Say("again"); }
    }
    if (state == "done") break;
}
Elevator(0); Aileron(0); Rudder(0); Throttle(0); Brakes(0);
Pump();
Console.WriteLine(string.Format(inv, "{0:HH:mm:ss} bitti ({1}); havada en büyük G {2:0.00}, yatış {3:0.0}, burun {4:0.0}; konma {5:0} ft/dk", DateTime.Now, state, maxG, maxBank, maxPitch, touchdownVs));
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
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_SetDataOnSimObject")] internal static extern int SetData(nint h, uint definition, uint obj, uint flags, uint count, uint size, double[] data);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_TransmitClientEvent")] internal static extern int Transmit(nint h, uint obj, uint id, uint data, uint group, uint flags);
}
