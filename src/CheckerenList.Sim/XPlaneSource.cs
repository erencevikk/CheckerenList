using System.Net;
using System.Text;
using System.Text.Json;
using CheckerenList.Core;

namespace CheckerenList.Sim;

/// <summary>
/// Read-only X-Plane 12 client on the local Web API (X-Plane 12.1.1+), adapted from PilotPing's XPlane.cs.
/// Only GET requests are ever sent.
/// </summary>
public sealed class XPlaneSource : ISimSource
{
    private sealed record Source(string Dataref, int? Index = null, double Scale = 1);

    private const double MetresToFeet = 3.280839895, MsToKnots = 1.943844492;
    private static readonly Dictionary<string, Source> Standard = new()
    {
        [Sig.OnGround] = new("sim/flightmodel/failures/onground_any"),
        [Sig.GroundSpeed] = new("sim/flightmodel/position/groundspeed", Scale: MsToKnots),
        [Sig.Ias] = new("sim/flightmodel/position/indicated_airspeed"),
        [Sig.VerticalSpeed] = new("sim/flightmodel/position/vh_ind_fpm"),
        [Sig.Agl] = new("sim/flightmodel/position/y_agl", Scale: MetresToFeet),
        [Sig.Altitude] = new("sim/flightmodel/position/elevation", Scale: MetresToFeet),
        [Sig.Latitude] = new("sim/flightmodel/position/latitude"),
        [Sig.Longitude] = new("sim/flightmodel/position/longitude"),
        [Sig.Engine1] = new("sim/flightmodel/engine/ENGN_running", 0),
        [Sig.Engine2] = new("sim/flightmodel/engine/ENGN_running", 1),
        [Sig.ParkBrake] = new("sim/flightmodel/controls/parkbrake"),
        [Sig.FlapsHandle] = new("sim/cockpit2/controls/flap_handle_deploy_ratio"),
        [Sig.GearHandle] = new("sim/cockpit2/controls/gear_handle_down"),
        [Sig.Beacon] = new("sim/cockpit2/switches/beacon_on"),
        ["_paused"] = new("sim/time/paused"),
        ["_rate"] = new("sim/time/sim_speed"),
        ["_flightTime"] = new("sim/time/total_flight_time_sec"),
        ["_simReplay"] = new("sim/time/is_in_replay")
    };
    private static readonly string[] Required = [Sig.OnGround, Sig.GroundSpeed, Sig.Latitude, Sig.Longitude, "_paused"];
    private static readonly Dictionary<string, string> Text = new()
    {
        ["path"] = "sim/aircraft/view/acf_relative_path", ["icao"] = "sim/aircraft/view/acf_ICAO",
        ["title"] = "sim/aircraft/view/acf_ui_name", ["description"] = "sim/aircraft/view/acf_descrip",
        ["author"] = "sim/aircraft/view/acf_author"
    };

    private readonly HttpClient http;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, long> ids = [];
    private AircraftIdentity aircraft = new("", "");
    private AircraftProfile? profile;
    private bool resolve = true;
    private string api = "v1", session = Guid.NewGuid().ToString("N"), aircraftPath = "";
    private string flight = Guid.NewGuid().ToString("N");
    private double? previousFlightTime;
    private DateTimeOffset nextAttempt, nextMissingLookup, nextIdentityRead;

    private readonly Func<string?>? language;
    private Func<string> status;
    public string Status => status();
    /// <summary>Datarefs the running simulator does not offer (a missing add-on, for example).</summary>
    public List<string> Missing { get; } = [];

    public XPlaneSource(HttpMessageHandler? handler = null, int port = 8086, TimeProvider? clock = null, Func<string?>? language = null)
    {
        this.clock = clock ?? TimeProvider.System;
        this.language = language;
        status = () => I18n.T(language?.Invoke(), "X-Plane bekleniyor", "X-Plane waiting");
        http = handler is null ? new HttpClient() : new HttpClient(handler);
        http.BaseAddress = new Uri($"http://127.0.0.1:{port}");
        http.Timeout = TimeSpan.FromSeconds(2.5);
    }

    public void SetProfile(AircraftProfile? value)
    {
        if (ReferenceEquals(value, profile)) return;
        profile = value;
        resolve = true;
    }

    private Dictionary<string, Source> Wanted()
    {
        var wanted = new Dictionary<string, Source>(Standard);
        foreach (var (name, definition) in profile?.Signals ?? [])
            if (definition.Xplane is { Dataref.Length: > 0 } x)
                wanted[name] = new(x.Dataref, x.Index, x.Scale);
        return wanted;
    }

    private async Task<JsonElement> Get(string url, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        return document.RootElement.Clone();
    }

    private async Task Resolve(CancellationToken ct)
    {
        try
        {
            var capabilities = await Get("/api/capabilities", ct).ConfigureAwait(false);
            var versions = capabilities.GetProperty("api").GetProperty("versions").EnumerateArray().Select(v => v.GetString()).ToArray();
            api = new[] { "v3", "v2", "v1" }.FirstOrDefault(versions.Contains) ?? "v1";
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { api = "v1"; }

        ids.Clear();
        Missing.Clear();
        await ResolveNames(Wanted().Values.Select(s => s.Dataref).Concat(Text.Values).Distinct(), ct).ConfigureAwait(false);
        foreach (string key in Required)
            if (!ids.ContainsKey(Standard[key].Dataref))
                throw new InvalidOperationException("Gerekli DataRef yok: " + Standard[key].Dataref);
        resolve = false;
        nextIdentityRead = default;
    }

    private async Task ResolveNames(IEnumerable<string> names, CancellationToken ct)
    {
        foreach (string name in names)
        {
            try
            {
                var root = await Get($"/api/{api}/datarefs?filter%5Bname%5D={Uri.EscapeDataString(name)}", ct).ConfigureAwait(false);
                var data = root.GetProperty("data");
                if (data.GetArrayLength() > 0) ids[name] = data[0].GetProperty("id").GetInt64();
                else Missing.Add(name);
            }
            catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) { Missing.Add(name); }
        }
        nextMissingLookup = clock.GetUtcNow().AddSeconds(20);
    }

    public async Task<Snapshot> PollAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (now < nextAttempt) return new() { Time = now };
        try
        {
            // A plugin may register its datarefs after the aircraft has loaded.
            if (resolve || ids.Count == 0) await Resolve(cancellationToken).ConfigureAwait(false);
            else if (Missing.Count > 0 && now >= nextMissingLookup)
            {
                string[] missing = Missing.ToArray();
                Missing.Clear();
                await ResolveNames(missing, cancellationToken).ConfigureAwait(false);
            }
            var wanted = Wanted();
            bool readIdentity = now >= nextIdentityRead;
            var names = wanted.Values.Select(s => s.Dataref);
            if (readIdentity) names = names.Concat(Text.Values);
            async Task<(string Key, JsonElement? Value)> Read(string key, long id)
            {
                try { return (key, (await Get($"/api/{api}/datarefs/{id}/value", cancellationToken).ConfigureAwait(false)).GetProperty("data")); }
                // The server answered but refused this one: leave only this value unreadable.
                catch (HttpRequestException e) when (e.StatusCode is not null && !Required.Any(r => Standard[r].Dataref == key)) { return (key, null); }
            }
            var values = (await Task.WhenAll(names.Distinct().Where(ids.ContainsKey).Select(name => Read(name, ids[name]))).ConfigureAwait(false))
                .Where(x => x.Value is not null).ToDictionary(x => x.Key, x => x.Value!.Value);
            now = clock.GetUtcNow();

            double? Number(Source source)
            {
                if (!values.TryGetValue(source.Dataref, out var v)) return null;
                if (v.ValueKind == JsonValueKind.Array)
                {
                    // An array needs an explicit, valid index; anything else is unreadable.
                    return source.Index is { } index && index >= 0 && index < v.GetArrayLength() ? v[index].GetDouble() * source.Scale : null;
                }
                return v.ValueKind == JsonValueKind.Number && source.Index is null ? v.GetDouble() * source.Scale : null;
            }

            string String(string key)
            {
                if (!values.TryGetValue(Text[key], out var v) || v.ValueKind != JsonValueKind.String) return "";
                try { return Encoding.UTF8.GetString(Convert.FromBase64String(v.GetString()!)).Split('\0')[0]; }
                catch (FormatException) { return ""; }
            }

            if (readIdentity)
            {
                nextIdentityRead = now.AddSeconds(2);
                string path = String("path").Replace('/', '\\');
                string title = String("title") is { Length: > 0 } ui ? ui : String("description");
                if (path.Length > 0 || aircraftPath.Length == 0)
                    aircraft = new(title, path, String("icao"), "", String("author"));
                if (path.Length > 0 && path != aircraftPath)
                {
                    if (aircraftPath.Length > 0)
                    {
                        session = Guid.NewGuid().ToString("N");
                        flight = Guid.NewGuid().ToString("N");
                        previousFlightTime = null;
                        resolve = true; // add-on datarefs differ per aircraft
                        wanted = Standard;
                    }
                    aircraftPath = path;
                }
            }
            var signals = new Dictionary<string, SignalSample>();
            foreach (var (name, source) in wanted)
                if (Number(source) is { } value && double.IsFinite(value))
                    signals[name] = new(value, now);
            if (signals.TryGetValue("_flightTime", out var missionTime) && missionTime.Value >= 0 &&
                (!signals.TryGetValue("_simReplay", out var simReplay) || simReplay.Value == 0))
            {
                if (previousFlightTime is { } previous && missionTime.Value + 3 < previous)
                    flight = Guid.NewGuid().ToString("N");
                previousFlightTime = missionTime.Value;
            }
            string apiCopy = api;
            status = () => I18n.F(language?.Invoke(), "X-Plane 12 • canlı (Web API {0})", "X-Plane 12 • live (Web API {0})", apiCopy);
            return new Snapshot
            {
                Time = now,
                Connected = true,
                Sim = SimKind.XPlane12,
                SimVersion = "Web API " + api,
                Paused = signals.TryGetValue("_paused", out var paused) && paused.Value != 0,
                SimRate = signals.TryGetValue("_rate", out var speed) && speed.Value > 0 ? speed.Value : 1,
                Session = session,
                Flight = flight,
                Aircraft = aircraft,
                Signals = signals
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            if (ids.Count > 0) session = Guid.NewGuid().ToString("N");
            ids.Clear();
            aircraft = new("", "");
            aircraftPath = "";
            resolve = true;
            nextAttempt = clock.GetUtcNow().AddSeconds(5);
            status = e switch
            {
                HttpRequestException { StatusCode: null } or TaskCanceledException => () => I18n.T(language?.Invoke(),
                    "X-Plane bekleniyor (kapalı ya da yerel Web API yanıt vermiyor)",
                    "X-Plane waiting (closed or local Web API not responding)"),
                InvalidOperationException => () => I18n.F(language?.Invoke(), "X-Plane okunamıyor: {0}", "X-Plane unreadable: {0}", e.Message),
                _ => () => I18n.F(language?.Invoke(), "X-Plane okunamıyor: {0}", "X-Plane unreadable: {0}", e.GetType().Name)
            };
            return new() { Time = now };
        }
    }

    public void Dispose() => http.Dispose();
}
