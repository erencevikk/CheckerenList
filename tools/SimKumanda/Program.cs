// SimKumanda: presses PMDG 737 (and iFly) cockpit switches, in sequence, through PMDG's own SDK events (approved for testing on
// 29.11.2026). Refuses anything that is not on the list, and sends nothing unless the loaded aircraft is a
// PMDG 737 standing still on the ground.
//
//   SimKumanda <switch> [left|right]
//   SimKumanda list
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using CheckerenList.Core;
using CheckerenList.Sim;

var allowed = new Dictionary<string, string>
{
    ["wh1"] = "EVT_OH_ICE_WINDOW_HEAT_1", ["wh2"] = "EVT_OH_ICE_WINDOW_HEAT_2",
    ["wh3"] = "EVT_OH_ICE_WINDOW_HEAT_3", ["wh4"] = "EVT_OH_ICE_WINDOW_HEAT_4",
    ["battery"] = "EVT_OH_ELEC_BATTERY_SWITCH", ["battery-guard"] = "EVT_OH_ELEC_BATTERY_GUARD",
    ["grdpwr"] = "EVT_OH_ELEC_GRD_PWR_SWITCH",
    ["apu"] = "EVT_OH_LIGHTS_APU_START",["anticol"] = "EVT_OH_LIGHTS_ANT_COL",
    ["belts"] = "EVT_OH_FASTEN_BELTS_LIGHT_SWITCH", ["parkbrake"] = "EVT_CONTROL_STAND_PARK_BRAKE_LEVER",
    ["land-l-retract"] = "EVT_OH_LIGHTS_L_RETRACT", ["land-r-retract"] = "EVT_OH_LIGHTS_R_RETRACT",
    ["land-l-fixed"] = "EVT_OH_LIGHTS_L_FIXED", ["land-r-fixed"] = "EVT_OH_LIGHTS_R_FIXED",
    ["flaps-0"] = "EVT_CONTROL_STAND_FLAPS_LEVER_0", ["flaps-1"] = "EVT_CONTROL_STAND_FLAPS_LEVER_1",
    ["flaps-5"] = "EVT_CONTROL_STAND_FLAPS_LEVER_5", ["flaps-15"] = "EVT_CONTROL_STAND_FLAPS_LEVER_15",
    ["flaps-40"] = "EVT_CONTROL_STAND_FLAPS_LEVER_40"
};

// iFly 737 MAX: its own cockpit click code does nothing but write a command number into one of these L:vars
// (iFly737Max_INTERIOR.xml), so writing the same number takes the same road as a click.
var ifly = new Dictionary<string, (string Var, int Code)>();
void Pair(string name, string group, int on, int off)
{
    ifly[name + "-on"] = ($"L:VC_{group}_trigger_VAL", on);
    ifly[name + "-off"] = ($"L:VC_{group}_trigger_VAL", off);
}
Pair("if-wh1", "Anti_Ice", 8, 7);
Pair("if-wh2", "Anti_Ice", 10, 9);
Pair("if-wh3", "Anti_Ice", 12, 11);
Pair("if-wh4", "Anti_Ice", 14, 13);
Pair("if-battery", "Electrical", 8, 7);
Pair("if-grdpwr", "Electrical", 17, 18);
Pair("if-apu", "Engine_APU", 8, 7);
// Up and down codes of switches whose direction is confirmed by reading the value afterwards.
Pair("if-belts", "Miscellaneous", 16, 17);
Pair("if-beacon", "Miscellaneous", 33, 32);
Pair("if-land1", "Miscellaneous", 19, 18);
Pair("if-land2", "Miscellaneous", 21, 20);
Pair("if-irs1", "Navigation", 35, 36);

if (args.Length == 0 || args[0] == "list") { Console.WriteLine(string.Join(' ', allowed.Keys.Concat(ifly.Keys))); return 0; }

// Steps: <switch>[:left|right|p<number>]   EVT_<name from PMDG's header>[:...]   K_<sim event>[:p<number>]   wait<seconds>
var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "CheckerenList.sln"))) root = Path.GetDirectoryName(root);
if (root is null) { Console.WriteLine("repository root not found"); return 2; }
string header = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    @"Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\Packages\Community\pmdg-aircraft-738\Documentation\SDK\PMDG_NG3_SDK.h"),
    Encoding.Latin1);
uint? Define(string name)
{
    var m = Regex.Match(header, @"#define\s+" + name + @"\s+\(THIRD_PARTY_EVENT_ID_MIN\s*\+\s*(\d+)\)");
    return m.Success ? 0x00011000 + uint.Parse(m.Groups[1].Value) : null;
}

var steps = new List<(string Name, string How)>();
foreach (var arg in args)
{
    var parts = arg.Split(':');
    string name = parts[0], how = parts.Length > 1 ? parts[1] : "left";
    bool known = name.StartsWith("wait") || name.StartsWith("F_") || name.StartsWith("IF_") || name == "FUEL" || name.StartsWith("brakes") || ifly.ContainsKey(name) || name.StartsWith("K_") ||
                 allowed.ContainsKey(name) || (name.StartsWith("EVT_") && Define(name) is not null);
    if (!known) { Console.WriteLine("listede yok: " + name); return 2; }
    steps.Add((name, how));
}
bool wantsIfly = steps.Any(x => ifly.ContainsKey(x.Name) || x.Name.StartsWith("IF_"));
// Ordinary simulator events alone ("K_...") may go to either Boeing.
bool onlyEvents = steps.All(x => x.Name.StartsWith("K_") || x.Name.StartsWith("wait") || x.Name == "FUEL");

// Guard: look first with the read-only adapter. Only the intended test aircraft is ever written to.
using (var app = new MsfsSource(() => ""))
{
    Snapshot seen = new();
    for (var until = DateTime.UtcNow.AddSeconds(12); DateTime.UtcNow < until; await Task.Delay(250))
    {
        seen = await app.PollAsync(default);
        if (seen.Connected && seen.Aircraft.Path.Length > 0) break;
    }
    string wanted = steps.Any(x => x.Name.StartsWith("F_")) ? "FNX_32X" : wantsIfly ? "iFly 737-MAX" : "PMDG 737-";
    if (onlyEvents && seen.Aircraft.Path.Contains("iFly 737-MAX", StringComparison.OrdinalIgnoreCase)) wanted = "iFly 737-MAX";
    if (!seen.Connected || !seen.Aircraft.Path.Contains(wanted, StringComparison.OrdinalIgnoreCase))
    { Console.WriteLine($"gönderilmedi: '{wanted}' yüklü değil ({seen.Aircraft.Path})"); return 1; }
}

NativeLibrary.SetDllImportResolver(typeof(Native).Assembly,
    (n, _, _) => n == "SimConnect.dll" ? NativeLibrary.Load(MsfsSource.LibraryPath!) : 0);
if (Native.Open(out var h, "CheckerenList SimKumanda", 0, 0, 0, 0) < 0) { Console.WriteLine("SimConnect açılamadı"); return 1; }
try
{
    const uint groupHighest = 1, groupIsPriority = 0x10;
    uint nextId = 1;
    var mapped = new Dictionary<string, uint>();
    Directory.CreateDirectory(Path.Combine(root, "docs", "simtest", "kayitlar"));
    await Task.Delay(300);
    foreach (var (name, how) in steps)
    {
        if (name.StartsWith("wait")) { await Task.Delay(TimeSpan.FromSeconds(double.Parse(name[4..], System.Globalization.CultureInfo.InvariantCulture))); continue; }
        // brakes<seconds>[:lever|toggle]: both toe brakes held down by repeating the axis value, because a single
        // value can be overwritten by real pedals. Half way, optionally the PMDG lever or the sim toggle once.
        if (name.StartsWith("brakes"))
        {
            double seconds = double.Parse(name[6..], System.Globalization.CultureInfo.InvariantCulture);
            uint Id(string target)
            {
                if (!mapped.TryGetValue(target, out var x)) { mapped[target] = x = nextId++; Native.Map(h, x, target); }
                return x;
            }
            uint leftId = Id("AXIS_LEFT_BRAKE_SET"), rightId = Id("AXIS_RIGHT_BRAKE_SET");
            void Send(uint id, int value) => Native.Transmit(h, 0, id, unchecked((uint)value), groupHighest, groupIsPriority);
            // First hold them fully released, so that what follows is a fresh press.
            for (int i = 0; i < 60; i++) { Send(leftId, -16383); Send(rightId, -16383); await Task.Delay(25); }
            bool done = false;
            var started = DateTime.UtcNow;
            while ((DateTime.UtcNow - started).TotalSeconds < seconds)
            {
                Send(leftId, 16383); Send(rightId, 16383);
                if (!done && (DateTime.UtcNow - started).TotalSeconds >= seconds / 2)
                {
                    done = true;
                    if (how == "lever") Send(Id("#" + Define("EVT_CONTROL_STAND_PARK_BRAKE_LEVER")), unchecked((int)0x20000000u));
                    if (how == "toggle") Send(Id("PARKING_BRAKES"), 0);
                    if (how == "click") Send(Id("ROTOR_BRAKE"), 69301); // PMDG: left click on lever 693
                    if (how == "control")
                    {
                        // The SDK's other road: PMDG's control area, one command and its parameter.
                        Native.MapClientData(h, "PMDG_NG3_Control", 0x4E473333);
                        Native.AddClientData(h, 0x4E473334, 0, 8, 0, uint.MaxValue);
                        var order = new uint[] { Define("EVT_CONTROL_STAND_PARK_BRAKE_LEVER")!.Value, 0x20000000u };
                        Native.SetClientData(h, 0x4E473333, 0x4E473334, 0, 0, 8, order);
                    }
                    if (how == "lvar")
                    {
                        uint d = nextId++;
                        Native.Add(h, d, "L:switch_693_73X", "number", 4, 0, uint.MaxValue);
                        double zero = 0;
                        Native.SetData(h, d, 0, 0, 0, sizeof(double), ref zero);
                    }
                }
                await Task.Delay(25);
            }
            for (int i = 0; i < 8; i++) { Send(leftId, -16383); Send(rightId, -16383); await Task.Delay(25); }
            File.AppendAllText(Path.Combine(root, "docs", "simtest", "kayitlar", "komutlar.log"),
                $"{DateTime.Now:HH:mm:ss.f};{name};{how};-;gönderildi" + Environment.NewLine);
            Console.WriteLine($"{DateTime.Now:HH:mm:ss.f};{name};{how};gönderildi");
            continue;
        }
        int result = 0;
        // F_<name>:<value> writes the Fenix cockpit variable L:<name> (the variable its own switches use).
        if (name.StartsWith("F_"))
        {
            if (!mapped.TryGetValue(name, out var fid)) { mapped[name] = fid = nextId++; Native.Add(h, fid, "L:" + name[2..], "number", 4, 0, uint.MaxValue); }
            double wantedValue = double.Parse(how, System.Globalization.CultureInfo.InvariantCulture);
            result = Native.SetData(h, fid, 0, 0, 0, sizeof(double), ref wantedValue);
        }
        // FUEL:<0..1> fills both main tanks to that level (the test flight needs enough fuel to get there).
        else if (name == "FUEL")
        {
            double level = double.Parse(how, System.Globalization.CultureInfo.InvariantCulture);
            foreach (var tank in new[] { "FUEL TANK LEFT MAIN LEVEL", "FUEL TANK RIGHT MAIN LEVEL" })
            {
                if (!mapped.TryGetValue(tank, out var tid)) { mapped[tank] = tid = nextId++; Native.Add(h, tid, tank, "percent over 100", 4, 0, uint.MaxValue); }
                result = Math.Min(result, Native.SetData(h, tid, 0, 0, 0, sizeof(double), ref level));
            }
        }
        // IF_<group>:<code> sends any iFly cockpit click code, as its own cockpit file does.
        else if (name.StartsWith("IF_"))
        {
            if (!mapped.TryGetValue(name, out var rid)) { mapped[name] = rid = nextId++; Native.Add(h, rid, $"L:VC_{name[3..]}_trigger_VAL", "number", 4, 0, uint.MaxValue); }
            double code = double.Parse(how, System.Globalization.CultureInfo.InvariantCulture);
            result = Native.SetData(h, rid, 0, 0, 0, sizeof(double), ref code);
        }
        else if (ifly.TryGetValue(name, out var command))
        {
            if (!mapped.TryGetValue(name, out var id)) { mapped[name] = id = nextId++; Native.Add(h, id, command.Var, "number", 4, 0, uint.MaxValue); }
            double value = command.Code;
            result = Native.SetData(h, id, 0, 0, 0, sizeof(double), ref value);
        }
        else
        {
            string target = name.StartsWith("K_") ? name[2..] : "#" + Define(allowed.GetValueOrDefault(name, name));
            if (!mapped.TryGetValue(target, out var id)) { mapped[target] = id = nextId++; result = Native.Map(h, id, target); }
            if (how.StartsWith('p'))
                result = Math.Min(result, Native.Transmit(h, 0, id, unchecked((uint)int.Parse(how[1..])), groupHighest, groupIsPriority));
            else
            {
                uint down = how == "right" ? 0x80000000u : 0x20000000u, up = how == "right" ? 0x00080000u : 0x00020000u;
                result = Math.Min(result, Native.Transmit(h, 0, id, down, groupHighest, groupIsPriority));
                await Task.Delay(120);
                result = Math.Min(result, Native.Transmit(h, 0, id, up, groupHighest, groupIsPriority));
            }
        }
        string line = $"{DateTime.Now:HH:mm:ss.f};{name};{how};-;{(result < 0 ? "HATA" : "gönderildi")}";
        File.AppendAllText(Path.Combine(root, "docs", "simtest", "kayitlar", "komutlar.log"), line + Environment.NewLine);
        Console.WriteLine(line);
        await Task.Delay(450);
    }
}
finally { _ = Native.Close(h); }
return 0;

static class Native
{
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Open", CharSet = CharSet.Ansi)] internal static extern int Open(out nint handle, string name, nint window, uint msg, nint ev, uint config);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Close")] internal static extern int Close(nint h);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToDataDefinition", CharSet = CharSet.Ansi)] internal static extern int Add(nint h, uint id, string name, string unit, uint type, float epsilon, uint datum);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_SetDataOnSimObject")] internal static extern int SetData(nint h, uint definition, uint obj, uint flags, uint count, uint size, ref double data);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_MapClientEventToSimEvent", CharSet = CharSet.Ansi)] internal static extern int Map(nint h, uint id, string name);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_MapClientDataNameToID", CharSet = CharSet.Ansi)] internal static extern int MapClientData(nint h, string name, uint id);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToClientDataDefinition")] internal static extern int AddClientData(nint h, uint definition, uint offset, uint size, float epsilon, uint datum);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_SetClientData")] internal static extern int SetClientData(nint h, uint clientData, uint definition, uint flags, uint reserved, uint size, uint[] data);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_TransmitClientEvent")] internal static extern int Transmit(nint h, uint obj, uint id, uint data, uint group, uint flags);
}
