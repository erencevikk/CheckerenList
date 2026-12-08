using System.Globalization;
using System.Text.Json;

namespace CheckerenList.Core;

public sealed record SimBriefPlan
{
    public string RequestId { get; init; } = "";
    public string Callsign { get; init; } = "";
    public string Origin { get; init; } = "";
    public string OriginRunway { get; init; } = "";
    public string Destination { get; init; } = "";
    public string DestinationRunway { get; init; } = "";
    public string AircraftIcao { get; init; } = "";
    public string AircraftName { get; init; } = "";
    public string Units { get; init; } = "kgs";
    public double? BlockFuelKg { get; init; }
    public double? ZfwKg { get; init; }
    public double? TowKg { get; init; }
    public int? CruiseAltitudeFt { get; init; }
    public int? TransitionAltitudeFt { get; init; }
    public int? TransitionLevelFt { get; init; }
    public string TakeoffFlaps { get; init; } = "";
    public int? V1 { get; init; }
    public int? Vr { get; init; }
    public int? V2 { get; init; }
    public DateTimeOffset? GeneratedUtc { get; init; }

    public string SummaryLine(bool turkish) => SummaryLine(turkish ? "tr" : "en");

    public string SummaryLine(string? language)
    {
        var culture = I18n.Culture(language);
        string dep = OriginRunway.Length > 0 ? $"{Origin}/{OriginRunway}" : Origin;
        string arr = DestinationRunway.Length > 0 ? $"{Destination}/{DestinationRunway}" : Destination;
        var parts = new List<string>();
        if (Callsign.Length > 0) parts.Add(Callsign);
        if (Origin.Length > 0 || Destination.Length > 0) parts.Add($"{dep} → {arr}");
        if (BlockFuelKg is { } fuel) parts.Add(I18n.T(language, "Blok: ", "Block: ") + $"{fuel.ToString("N0", culture)} kg");
        if (TakeoffFlaps.Length > 0) parts.Add("Flap " + TakeoffFlaps);
        if (V1 is { } v1 && Vr is { } vr && V2 is { } v2) parts.Add($"V1/VR/V2 {v1}/{vr}/{v2}");
        if (TransitionAltitudeFt is { } ta) parts.Add($"TA {ta} ft");
        if (TransitionLevelFt is { } tl) parts.Add($"TL FL{tl / 100:000}");
        return string.Join(" · ", parts);
    }

    /// <summary>Contextual hint or discrepancy warning for the currently active checklist item.</summary>
    public (string Text, bool Warn)? ItemHint(ChecklistItem? item, Snapshot snapshot, FlightPhase phase, bool turkish) =>
        ItemHint(item, snapshot, phase, turkish ? "tr" : "en");

    /// <summary>Contextual hint or discrepancy warning for the currently active checklist item.</summary>
    public (string Text, bool Warn)? ItemHint(ChecklistItem? item, Snapshot snapshot, FlightPhase phase, string? language)
    {
        if (item is null) return null;
        string id = item.Id.ToLowerInvariant();
        string ch = item.Challenge.ToLowerInvariant();
        var culture = I18n.Culture(language);

        // 1. Fuel quantity check (exclude fuel pumps, fuel control switches, crossfeed)
        if ((id.Contains("fuel") || ch.Contains("fuel")) &&
            !ch.Contains("pump") && !ch.Contains("control") && !ch.Contains("lever") && !ch.Contains("valve") && !ch.Contains("cross"))
        {
            if (BlockFuelKg is not { } planned) return null;
            double? actual = snapshot.Read(Sig.FuelKg);
            if (actual is null)
                return (I18n.F(language, "SimBrief OFP blok yakıt: {0:N0} kg", "SimBrief OFP block fuel: {0:N0} kg", planned), false);
            double diff = actual.Value - planned;
            bool low = diff < -250;
            string sign = diff >= 0 ? "+" : "";
            string suffix = low
                ? I18n.T(language, " — OFP yakıtının altında!", " — Below OFP block fuel!")
                : " ✓";
            string msg = I18n.F(language,
                "SimBrief: {0:N0} kg · Uçakta: {1:N0} kg ({2}{3:N0} kg)",
                "SimBrief: {0:N0} kg · On board: {1:N0} kg ({2}{3:N0} kg)",
                planned, actual.Value, sign, diff) + suffix;
            return (msg, low);
        }

        // 2. Departure flaps / V-speeds check
        if (phase <= FlightPhase.Takeoff && (id.Contains("flap") || ch.Contains("flap")))
        {
            var bits = new List<string>();
            if (TakeoffFlaps.Length > 0) bits.Add(I18n.T(language, "OFP Kalkış Flap: ", "OFP T/O Flaps: ") + TakeoffFlaps);
            if (V1 is { } v1 && Vr is { } vr && V2 is { } v2) bits.Add($"V1 {v1} · VR {vr} · V2 {v2}");
            if (bits.Count == 0) return null;
            return ("SimBrief · " + string.Join(" · ", bits), false);
        }

        if (phase <= FlightPhase.Takeoff && (ch.Contains("v1") || ch.Contains("v2") || ch.Contains("speeds") || id.Contains("speed")))
        {
            if (V1 is { } v1 && Vr is { } vr && V2 is { } v2)
                return ($"SimBrief · V1 {v1} · VR {vr} · V2 {v2}" + (TakeoffFlaps.Length > 0 ? $" (Flap {TakeoffFlaps})" : ""), false);
        }

        // 3. Altimeter / Baro / Transition check
        if (id.Contains("altimeter") || id.Contains("baro") || ch.Contains("altimeter") || ch.Contains("baro"))
        {
            double? qnh = snapshot.Read(Sig.AltimeterHpa);
            string qnhStr = qnh is { } hpa and > 800
                ? I18n.F(language, " · Kokpit: {0:0} hPa", " · Cockpit: {0:0} hPa", hpa)
                : "";
            if (phase <= FlightPhase.Climb && TransitionAltitudeFt is { } ta)
                return (I18n.F(language, "SimBrief Kalkış ({0}): Geçiş irtifası (TA) {1} ft", "SimBrief Dep ({0}): Transition Alt {1} ft", Origin, ta) + qnhStr, false);
            if (phase >= FlightPhase.Descent && TransitionLevelFt is { } tl)
                return (I18n.F(language, "SimBrief Varış ({0}): Geçiş seviyesi (TL) {1} ft (FL{2:000})", "SimBrief Arr ({0}): Transition Level {1} ft (FL{2:000})", Destination, tl, tl / 100) + qnhStr, false);
        }

        return null;
    }
}

/// <summary>
/// Fetches and parses public SimBrief OFP JSON using Pilot ID or Username (no password or API key),
/// adapted from PilotPing's FlightServices.SimBrief and extended with fuel, transition and TLR performance fields.
/// </summary>
public static class SimBriefClient
{
    public static readonly TimeSpan PeriodicRefreshInterval = TimeSpan.FromMinutes(10);

    public static string MaskId(string? identifier)
    {
        string s = (identifier ?? "").Trim();
        if (s.Length == 0) return "";
        return new string('•', Math.Clamp(s.Length, 6, 12));
    }

    public static bool ShouldAutoRefresh(
        bool autoFetchEnabled,
        string? identifier,
        bool isFetching,
        DateTimeOffset now,
        DateTimeOffset lastFetchUtc,
        bool simConnected,
        bool isReplay,
        string simSession,
        string lastAutoFetchedSession)
    {
        if (!autoFetchEnabled || isFetching || string.IsNullOrWhiteSpace(identifier)) return false;
        if (simConnected && !isReplay && simSession.Length > 0 && simSession != lastAutoFetchedSession)
            return true;
        if (lastFetchUtc == default) return true;
        return now - lastFetchUtc >= PeriodicRefreshInterval;
    }

    public static async Task<SimBriefPlan> FetchAsync(string identifier, CancellationToken ct, HttpClient? customHttp = null)
    {
        string trimmed = (identifier ?? "").Trim();
        if (trimmed.Length == 0) throw new InvalidOperationException("SimBrief Pilot ID veya kullanıcı adı gerekli.");
        string parameter = trimmed.All(char.IsAsciiDigit) ? "userid" : "username";
        string url = $"https://www.simbrief.com/api/xml.fetcher.php?{parameter}={Uri.EscapeDataString(trimmed)}&json=1";

        using var owned = customHttp is null ? new HttpClient { Timeout = TimeSpan.FromSeconds(15) } : null;
        var http = customHttp ?? owned!;
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url, ct);
        }
        catch (HttpRequestException)
        {
            throw new InvalidOperationException("SimBrief sunucusuna bağlanılamadı.");
        }
        using (response)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.BadRequest || response.StatusCode == System.Net.HttpStatusCode.NotFound)
                throw new InvalidOperationException("Bu Pilot ID / kullanıcı adı için aktif SimBrief OFP bulunamadı.");
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"SimBrief yanıt hatası ({(int)response.StatusCode}).");
            string json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            return ParseJson(doc.RootElement);
        }
    }

    public static SimBriefPlan ParseJson(JsonElement root)
    {
        if (!root.TryGetProperty("general", out _))
            throw new InvalidOperationException("SimBrief üzerinde aktif OFP bulunamadı.");

        static string Str(JsonElement parent, string section, string key) =>
            parent.TryGetProperty(section, out var s) && s.ValueKind == JsonValueKind.Object &&
            s.TryGetProperty(key, out var v) && v.ValueKind is JsonValueKind.String or JsonValueKind.Number
                ? v.ToString().Trim() : "";

        static double? Num(string text) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) ? value : null;

        static int? IntNum(string text) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;

        string units = Str(root, "params", "units").ToLowerInvariant();
        double toKg = units is "lbs" or "lb" or "pounds" ? 0.45359237 : 1.0;

        string airline = Str(root, "general", "icao_airline");
        string flightNum = Str(root, "general", "flight_number");
        string callsign = Str(root, "atc", "callsign");
        if (callsign.Length == 0) callsign = (airline + flightNum).Trim();

        double? blockRaw = Num(Str(root, "fuel", "plan_ramp"));
        double? zfwRaw = Num(Str(root, "weights", "est_zfw"));
        double? towRaw = Num(Str(root, "weights", "est_tow"));

        int? transAlt = IntNum(Str(root, "origin", "trans_alt"));
        int? transLevel = IntNum(Str(root, "destination", "trans_level"));
        // Some OFPs write transition level as flight level (e.g. 60 or 110) instead of feet (6000 / 11000).
        if (transLevel is > 0 and < 500) transLevel *= 100;

        DateTimeOffset? generated = null;
        if (long.TryParse(Str(root, "params", "time_generated"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long unix) && unix > 0)
            generated = DateTimeOffset.FromUnixTimeSeconds(unix);

        string toFlaps = "";
        int? v1 = null, vr = null, v2 = null;
        string depRwy = Str(root, "origin", "plan_rwy");
        if (root.TryGetProperty("tlr", out var tlr) && tlr.ValueKind == JsonValueKind.Object &&
            tlr.TryGetProperty("takeoff", out var takeoff) && takeoff.ValueKind == JsonValueKind.Object)
        {
            if (takeoff.TryGetProperty("runway", out var rwys))
            {
                IEnumerable<JsonElement> list = rwys.ValueKind == JsonValueKind.Array
                    ? rwys.EnumerateArray()
                    : rwys.ValueKind == JsonValueKind.Object ? [rwys] : [];
                JsonElement? chosen = null;
                foreach (var r in list)
                {
                    if (r.ValueKind != JsonValueKind.Object) continue;
                    chosen ??= r;
                    string id = r.TryGetProperty("identifier", out var idEl) ? idEl.ToString().Trim() : "";
                    if (depRwy.Length > 0 && id.Equals(depRwy, StringComparison.OrdinalIgnoreCase)) { chosen = r; break; }
                }
                if (chosen is { } rwy)
                {
                    toFlaps = rwy.TryGetProperty("flap_setting", out var fl) && fl.ValueKind is JsonValueKind.String or JsonValueKind.Number ? fl.ToString().Trim() : "";
                    v1 = rwy.TryGetProperty("speeds_v1", out var sv1) ? IntNum(sv1.ToString()) : null;
                    vr = rwy.TryGetProperty("speeds_vr", out var svr) ? IntNum(svr.ToString()) : null;
                    v2 = rwy.TryGetProperty("speeds_v2", out var sv2) ? IntNum(sv2.ToString()) : null;
                }
            }
        }

        return new SimBriefPlan
        {
            RequestId = Str(root, "params", "request_id"),
            Callsign = callsign,
            Origin = Str(root, "origin", "icao_code"),
            OriginRunway = depRwy,
            Destination = Str(root, "destination", "icao_code"),
            DestinationRunway = Str(root, "destination", "plan_rwy"),
            AircraftIcao = Str(root, "aircraft", "icaocode"),
            AircraftName = Str(root, "aircraft", "name"),
            Units = units.Length == 0 ? "kgs" : units,
            BlockFuelKg = blockRaw is { } b && b > 0 ? Math.Round(b * toKg) : null,
            ZfwKg = zfwRaw is { } z && z > 0 ? Math.Round(z * toKg) : null,
            TowKg = towRaw is { } t && t > 0 ? Math.Round(t * toKg) : null,
            CruiseAltitudeFt = IntNum(Str(root, "general", "initial_altitude")),
            TransitionAltitudeFt = transAlt is > 0 ? transAlt : null,
            TransitionLevelFt = transLevel is > 0 ? transLevel : null,
            TakeoffFlaps = toFlaps,
            V1 = v1,
            Vr = vr,
            V2 = v2,
            GeneratedUtc = generated
        };
    }

    /// <summary>Reads PilotPing's local settings.json (read-only) so existing PilotPing users do not have to retype their SimBrief ID.</summary>
    public static string? TryReadPilotPingId(string? customSettingsPath = null)
    {
        try
        {
            string path = customSettingsPath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PilotPing", "settings.json");
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("SimBriefId", out var idEl) && idEl.ValueKind == JsonValueKind.String)
            {
                string val = idEl.GetString()?.Trim() ?? "";
                return val.Length > 0 ? val : null;
            }
        }
        catch { }
        return null;
    }
}
