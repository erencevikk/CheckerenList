// SimKayit: records, with timestamps, every value change the app would see (through the app's own adapter and the
// matched profile) and, on the PMDG 737, what PMDG's own data broadcast says. Read-only.
//
//   SimKayit [minutes]      record (default 120; Ctrl+C or a file named "dur" in the output folder stops it)
//   SimKayit layout         print the PMDG field offsets (needs no simulator)
using System.Globalization;
using System.Text;
using CheckerenList.Core;
using CheckerenList.Sim;

var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "CheckerenList.sln"))) root = Path.GetDirectoryName(root);
if (root is null) { Console.WriteLine("repository root not found"); return 2; }

string headerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    @"Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\Packages\Community\pmdg-aircraft-738\Documentation\SDK\PMDG_NG3_SDK.h");
string header777Path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    @"Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\Packages\Community\pmdg-aircraft-77f\Documentation\SDK\PMDG_777X_SDK.h");
if (!File.Exists(header777Path))
    header777Path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\Packages\Community\pmdg-aircraft-77w\Documentation\SDK\PMDG_777X_SDK.h");

PmdgLayout? layout = null, layout777 = null;
try { layout = PmdgLayout.Parse(File.ReadAllText(headerPath, Encoding.Latin1)); }
catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
{ Console.WriteLine("PMDG 737 başlığı okunamadı: " + e.Message); }

try { layout777 = PmdgLayout.Parse(File.ReadAllText(header777Path, Encoding.Latin1), "PMDG_777X_Data", pack: 4); }
catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
{ Console.WriteLine("PMDG 777 başlığı okunamadı: " + e.Message); }

if (args is ["layout" or "layout777"])
{
    var chosen = args[0] == "layout777" ? layout777 : layout;
    if (chosen is null) return 1;
    foreach (var f in chosen.Fields) Console.WriteLine($"{f.Offset} {f.Name} {f.Count}x{f.Size}");
    Console.WriteLine("size " + chosen.Size);
    return 0;
}

double minutes = args.Length > 0 && double.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m : 120;
var loaded = ProfileLibrary.Load(Path.Combine(root, "profiles"));
foreach (var error in loaded.Errors) Console.WriteLine("profil hatası: " + error);

// Extra values to watch on the iFly, FlyByWire and iniBuilds aircraft: their own switch positions from cockpit XML / FSUIPC7
// presets, to compare with what the app reads. Added to this process's copy of the profile only.
void WatchLvars(string profileId, string[] names)
{
    if (loaded.Profiles.FirstOrDefault(p => p.Id == profileId) is not { } target) return;
    foreach (var name in names)
        target.Signals["izle." + name] = System.Text.Json.JsonSerializer.Deserialize<SignalDefinition>(
            "{\"label\":\"" + name + "\",\"msfs\":{\"var\":\"L:" + name + "\",\"unit\":\"number\"}}", AircraftProfile.Json)!;
}
WatchLvars("ifly-737max", new[] { "VC_Beacon_Light_SW", "VC_Fasten_Belts_SW", "VC_Landing_Light_1_SW", "VC_Landing_Light_2_SW",
    "VC_Battery_SW", "VC_Ground_Power_SW", "VC_APU_SW",
    "VC_Engine_1_Start_SW", "VC_Engine_2_Start_SW", "VC_Engine_1_Start_Lever", "VC_Engine_2_Start_Lever", "VC_Parking_Brake_SW",
    "VC_FLAP_Lever", "VC_Gear_Lever", "VC_Taxi_Light_SW", "VC_Position_Light_SW", "VC_APU_Bleed_Air_SW", "VC_Pack_1_SW", "VC_Spoiler_Lever", "VC_Pack_2_SW", "VC_Isolation_Valve_SW", "VC_Duct_Pressure_L_Pointer", "VC_Duct_Pressure_R_Pointer" }
    .Select(n => n + "_VAL").ToArray());
WatchLvars("a32x-flybywire", [
    "A32NX_PARK_BRAKE_LEVER_POS", "XMLVAR_SWITCH_OVHD_INTLT_SEATBELT_Position",
    "LIGHTING_BEACON_0", "LIGHTING_STROBE_0", "STROBE_0_Auto", "STROBE_1_Auto",
    "LIGHTING_LANDING_1", "LIGHTING_LANDING_2", "LIGHTING_LANDING_3", "LANDING_2_Retracted", "LANDING_3_Retracted", "LIGHTING_WING_0",
    "A32NX_AUTOBRAKES_ARMED_MODE", "A32NX_AUTOBRAKES_SELECTED_MODE", "A32NX_BTN_TOCONFIG", "PUSH_ECAM_TOCONFIG",
    "XMLVAR_ENG_MODE_SEL", "XMLVAR_A320_WEATHERRADAR_SYS", "XMLVAR_A320_WEATHERRADAR_MODE", "A32NX_SWITCH_RADAR_PWS_POSITION",
    "A32NX_FCU_EFIS_L_DISPLAY_BARO_MODE", "XMLVAR_Baro1_Mode",
    "A32NX_OVHD_COND_PACK_1_PB_IS_ON", "A32NX_OVHD_COND_PACK_2_PB_IS_ON",
    "A32NX_OVHD_APU_MASTER_SW_PB_IS_ON", "A32NX_OVHD_APU_START_PB_IS_ON"
]);
WatchLvars("a32x-inibuilds", [
    "INI_SEATBELTS_SWITCH", "INI_BEACON_LIGHT_SWITCH", "INI_LIGHTS_BEACON", "INI_STROBE_LIGHT_SWITCH", "INI_LIGHTS_STROBE",
    "INI_LANDING_LIGHT_L_SWITCH", "INI_LANDING_LIGHT_R_SWITCH", "INI_LIGHTS_LANDING", "INI_WING_LIGHT_SWITCH", "INI_LIGHTS_WING",
    "INI_IRS1_STATE", "INI_IRS2_STATE", "INI_IRS3_STATE",
    "INI_BATTERY_1_SWITCH", "INI_BATTERY_2_SWITCH", "INI_BAT1_ON", "INI_BAT2_ON",
    "INI_OVHD_ELEC_BAT_1_PB_IS_AUTO_SWITCH", "INI_OVHD_ELEC_BAT_2_PB_IS_AUTO_SWITCH",
    "INI_APU_MASTER_SWITCH", "INI_APU_START_BUTTON", "INI_APU_AVAILABLE", "INI_AIR_BLEED_APU", "INI_apu_bleed",
    "INI_PACK1_BUTTON", "INI_PACK2_BUTTON", "INI_AIR_PACK1_BUTTON", "INI_AIR_PACK2_BUTTON",
    "INI_EMER_EXIT_SWITCH", "INI_IGNITION_KNOB", "INI_SPOILERS_ARMED", "INI_SPOILERS_HANDLE_POSITION", "INI_GEAR_HANDLE_STATUS",
    "INI_TAKEOFF_CONFIG_PRESSED", "PUSH_ECAM_TOCONFIG", "INI_WXR_SYS", "INI_WXR_MODE",
    "INI_tcas_mode", "INI_tcas_mode_pedestal", "XMLVAR_Baro1_Mode"
]);
WatchLvars("inibuilds-a350", [
    "INI_FMC_PAGE1", "INI_FMC_PAGE2", "INI_FMC_PAGE1_PREV", "INI_FMC_PAGE2_PREV", "INI_MFD_STATE",
    "INI_CHECKLIST_MENU_FMC1", "INI_CHECKLIST_MENU_FMC2", "INI_MCDU1_CL_MENU", "INI_MCDU2_CL_MENU",
    "INI_ECAM_CHECKLIST_LEFT", "INI_ECAM_CHECKLIST_RIGHT", "INI_ECAM_CURRENT_PAGE", "INI_ECAM_ACTIVE_PAGE",
    "INI_AUTOBRAKE_LEVEL", "INI_WXR_ON", "INI_WXR_SYS", "INI_WXR_MODE", "INI_RWY_COND_BRK_ACT",
    "PUSH_ECAM_TOCONFIG_PRESSED", "INI_TAKEOFF_CONFIG_PRESSED", "INI_EFB1_POWERED", "INI_EFB2_POWERED", "INI_EFB2_STATE",
    "INI_COCKPIT_DOOR", "INI_DOOR_LOCKG_SYS", "INI_XPDR_KNOB", "INI_TCAS_MODE_PEDESTAL",
    "INI_SEATBELTS_SWITCH", "INI_BEACON_LIGHT_SWITCH", "INI_STROBE_LIGHT_SWITCH", "INI_LANDING_LIGHT_SWITCH",
    "INI_WING_LIGHT_SWITCH", "INI_EMER_EXIT_SWITCH", "INI_BATTERY_1_SWITCH", "INI_BATTERY_2_SWITCH",
    "INI_BATTERY_EMER_1_SWITCH", "INI_BATTERY_EMER_2_SWITCH", "INI_IRS1_KNOB", "INI_IRS2_KNOB", "INI_IRS3_KNOB",
    "INI_APU_MASTER_SWITCH", "INI_APU_AVAILABLE", "INI_APU_BLEED_BUTTON", "INI_AIR_PACK1_BUTTON", "INI_AIR_PACK2_BUTTON",
    "INI_PARKING_BRAKE_SWITCH", "INI_SPOILERS_ARMED", "INI_FLAPS_HANDLE_INDEX", "INI_GEAR_HANDLE_STATUS"
]);

// The same gear fact in other units and per wheel: the app reads 0.01 with the gear down on two aircraft.
foreach (var each in loaded.Profiles)
    foreach (var (key, variable, unit) in new[]
    {
        ("gear_percent", "GEAR TOTAL PCT EXTENDED", "percent"), ("gear_number", "GEAR TOTAL PCT EXTENDED", "number"),
        ("gear_center", "GEAR CENTER POSITION", "percent over 100"), ("gear_left", "GEAR LEFT POSITION", "percent over 100"),
        ("gear_right", "GEAR RIGHT POSITION", "percent over 100"),
        ("flaps_pct", "FLAPS HANDLE PERCENT", "percent"), ("spoilers_armed", "SPOILERS ARM POSITION", "Bool"),
        ("brake_left", "BRAKE LEFT POSITION", "position"), ("brake_right", "BRAKE RIGHT POSITION", "position"),
        ("park_lever", "L:switch_693_73X", "number"),
        // To tell the loading and "Ready to fly" screens from the cockpit.
        ("camera", "CAMERA STATE", "Enum"), ("user_input", "USER INPUT ENABLED", "Bool"), ("on_runway", "ON ANY RUNWAY", "Bool")
    })
        each.Signals["izle." + key] = System.Text.Json.JsonSerializer.Deserialize<SignalDefinition>(
            "{\"label\":\"" + key + "\",\"msfs\":{\"var\":\"" + variable + "\",\"unit\":\"" + unit + "\"}}", AircraftProfile.Json)!;

string folder = Path.Combine(root, "docs", "simtest", "kayitlar");
Directory.CreateDirectory(folder);
string file = Path.Combine(folder, $"kayit_{DateTime.Now:yyyy-MM-dd_HHmmss}.csv");
string stopFile = Path.Combine(folder, "dur");
File.Delete(stopFile);
using var output = new StreamWriter(file, false, new UTF8Encoding(true)) { AutoFlush = true };
output.WriteLine("zaman;kaynak;ad;deger");

var last = new Dictionary<string, string>();
void Write(string source, string name, string value)
{
    string key = source + "/" + name;
    if (last.TryGetValue(key, out var old) && old == value) return;
    last[key] = value;
    output.WriteLine($"{DateTime.Now:HH:mm:ss.f};{source};{name};{value.Replace(';', ',').ReplaceLineEndings(" ")}");
}

Console.WriteLine("kayıt: " + file);
using var app = new MsfsSource(() => "");
PmdgReader? pmdg = null;
bool stop = false;
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };
DateTime? pmdgSince = null;
bool warned = false;
var noChoices = new Dictionary<string, string>();

for (var until = DateTime.UtcNow.AddMinutes(minutes); !stop && DateTime.UtcNow < until && !File.Exists(stopFile); await Task.Delay(250))
{
    var snapshot = await app.PollAsync(default);
    Write("durum", "baglanti", app.Status);
    if (!snapshot.Connected) continue;

    AircraftProfile? profile = null;
    if (snapshot.Aircraft.Known)
    {
        string currentAircraft = $"{snapshot.Aircraft.Title} | {snapshot.Aircraft.Path}";
        if (last.TryGetValue("durum/ucak", out var previousAircraft) && previousAircraft != currentAircraft)
            foreach (var k in last.Keys.Where(k => !k.StartsWith("durum/")).ToList()) last.Remove(k);
        profile = ProfileMatcher.Match(loaded.Profiles, snapshot.Sim, snapshot.Aircraft, noChoices).Profile;
        app.SetProfile(profile);
        Write("durum", "ucak", currentAircraft);
        Write("durum", "profil", profile?.Id ?? "(eşleşmedi)");
    }
    Write("durum", "duraklatma_slew_hiz", $"{snapshot.Paused} {snapshot.Slew} {snapshot.SimRate.ToString(CultureInfo.InvariantCulture)}");
    Write("durum", "reddedilen", string.Join(' ', app.RejectedSignals.Order()));

    foreach (var (name, sample) in snapshot.Signals)
    {
        // Position and speeds change all the time; coarse steps keep the record readable.
        int digits = name is Sig.Latitude or Sig.Longitude ? 4 : 2;
        double value = name == Sig.Altitude || name == Sig.Agl || name == Sig.VerticalSpeed ? Math.Round(sample.Value / 100) * 100
            : name == Sig.GroundSpeed || name == Sig.Ias || name == Sig.ForwardSpeed ? Math.Round(sample.Value)
            : Math.Round(sample.Value, digits);
        if (name is "_time") continue;
        Write("uygulama", name, value.ToString(CultureInfo.InvariantCulture));
    }

    (PmdgLayout? activeLayout, string pmdgDataName, uint pmdgDataId, uint pmdgDefId) = profile?.Id switch
    {
        "pmdg-737" => (layout, "PMDG_NG3_Data", 0x4E473331u, 0x4E473332u),
        "pmdg-777" => (layout777, Pmdg777X.DataName, Pmdg777X.DataId, Pmdg777X.DataDefinition),
        _ => (null, "", 0u, 0u)
    };
    if (pmdg is not null && pmdg.ProfileDataName != pmdgDataName)
    {
        pmdg.Dispose();
        pmdg = null;
        pmdgSince = null;
        warned = false;
    }
    if (activeLayout is null) continue;
    if (pmdg is null && MsfsSource.LibraryPath is { } library)
    {
        PmdgReader.UseLibrary(library);
        pmdg = new PmdgReader(activeLayout, pmdgDataName, pmdgDataId, pmdgDefId);
    }
    if (pmdg is null) continue;
    pmdgSince ??= DateTime.UtcNow;
    if (pmdg.Poll() is { } block)
        foreach (var (name, value) in activeLayout.Decode(block)) Write("pmdg", name, value);
    Write("durum", "pmdg_hata", pmdg.Errors.ToString());
    // PMDG sends only when something changes, so silence may just mean nothing has moved yet.
    if (!warned && pmdg.Packets == 0 && DateTime.UtcNow - pmdgSince > TimeSpan.FromSeconds(30))
    {
        warned = true;
        Write("durum", "pmdg_uyari", "30 sn içinde PMDG verisi gelmedi: bir anahtar oynat; yine gelmezse veri yayını çalışmıyor");
        Console.WriteLine("PMDG verisi henüz yok");
    }
}
pmdg?.Dispose();
Console.WriteLine("kayıt bitti");
return 0;
