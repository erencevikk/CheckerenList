using System.Runtime.InteropServices;
using CheckerenList.Core;

namespace CheckerenList.Sim;

public sealed partial class MsfsSource
{
    private const uint LandingSampleId = 91, RunwayDefinitionId = 92, AirportListId = 93, FirstRunwayRequestId = 50000;
    private const int AirportListPacket = 18, FacilityDataPacket = 28, FacilityEndPacket = 29;

    private static readonly (string Name, string Unit)[] LandingVariables =
    [
        ("SIM ON GROUND", "Bool"), ("ABSOLUTE TIME", "seconds"), ("G FORCE", "GForce"),
        ("AIRSPEED INDICATED", "knots"), ("PLANE TOUCHDOWN NORMAL VELOCITY", "feet per second"),
        ("PLANE TOUCHDOWN LATITUDE", "degrees"), ("PLANE TOUCHDOWN LONGITUDE", "degrees"),
        ("PLANE TOUCHDOWN PITCH DEGREES", "degrees"), ("PLANE TOUCHDOWN BANK DEGREES", "degrees"),
        ("PLANE TOUCHDOWN HEADING DEGREES TRUE", "degrees"), ("GPS GROUND TRUE TRACK", "degrees"),
        ("AMBIENT WIND DIRECTION", "degrees"), ("AMBIENT WIND VELOCITY", "knots"),
        ("IS SLEW ACTIVE", "Bool"), ("SIMULATION RATE", "number"),
        ("PLANE LATITUDE", "degrees"), ("PLANE LONGITUDE", "degrees"),
        ("PLANE ALT ABOVE GROUND", "feet"), ("VERTICAL SPEED", "feet per minute"),
        ("GROUND VELOCITY", "knots")
    ];

    private readonly double[] landingSample = new double[LandingVariables.Length];
    private bool landingAvailable, landingSampling, runwayAvailable, wasLandingAirborne;
    private double lastAirIas, lastAirTrack, lastAirGroundSpeed, touchdownTime, departedGroundTime = double.NaN;
    private double lastAirVsFpm, lastAirTime, contactVsFpm;
    private LandingContact? landingContact;
    private DateTimeOffset? landingContactStamp;
    private (double Rate, double Lat, double Lon, double Pitch, double Bank, double Heading)? previousTouchdown;
    private double? pendingTouchdown, pendingPeak;
    private readonly Queue<LandingReplayFrame> landingReplay = new();
    private double lastReplayTime = double.NegativeInfinity;
    private DateTimeOffset lastApproachUtc, nextAirportRequest;
    private readonly List<LandingRunway> landingRunways = [];
    private readonly Dictionary<uint, string> runwayRequests = [];
    private readonly HashSet<string> queriedAirports = new(StringComparer.Ordinal);
    private readonly List<(string Icao, string Region, double Distance)> airportCandidates = [];
    private readonly Dictionary<(uint Request, int UniqueId), RunwayPacket> runwayPackets = [];
    private uint nextRunwayRequest = FirstRunwayRequestId;

    private sealed record RunwayPacket(LandingRunway Primary, LandingRunway Secondary)
    {
        public List<double> Thresholds { get; } = [];
    }

    private void RegisterLanding()
    {
        landingAvailable = LandingVariables.All(v => Native.Add(connection, LandingSampleId, v.Name, v.Unit, 4, 0, uint.MaxValue) >= 0);
        runwayAvailable = NativeLibrary.TryGetExport(library, "SimConnect_AddToFacilityDefinition", out _)
            && NativeLibrary.TryGetExport(library, "SimConnect_RequestFacilityData", out _)
            && NativeLibrary.TryGetExport(library, "SimConnect_RequestFacilitiesList_EX1", out _)
            && new[] { "OPEN AIRPORT", "OPEN RUNWAY", "LATITUDE", "LONGITUDE", "HEADING", "LENGTH", "WIDTH",
                "PRIMARY_NUMBER", "PRIMARY_DESIGNATOR", "SECONDARY_NUMBER", "SECONDARY_DESIGNATOR",
                "OPEN PRIMARY_THRESHOLD", "LENGTH", "ENABLE", "CLOSE PRIMARY_THRESHOLD",
                "OPEN SECONDARY_THRESHOLD", "LENGTH", "ENABLE", "CLOSE SECONDARY_THRESHOLD",
                "CLOSE RUNWAY", "CLOSE AIRPORT" }.All(v => AddFacility(connection, RunwayDefinitionId, v) >= 0);
    }

    private void ResetLanding()
    {
        if (landingSampling && connection != 0) _ = Native.Request(connection, LandingSampleId, LandingSampleId, 0, 0, 0, 0, 0, 0);
        landingSampling = wasLandingAirborne = false;
        landingContact = null;
        landingContactStamp = null;
        previousTouchdown = null;
        pendingTouchdown = pendingPeak = null;
        departedGroundTime = double.NaN;
        landingReplay.Clear();
        lastReplayTime = double.NegativeInfinity;
        lastApproachUtc = nextAirportRequest = default;
        landingRunways.Clear();
        queriedAirports.Clear();
        airportCandidates.Clear();
        runwayRequests.Clear();
        runwayPackets.Clear();
    }

    private void UpdateLandingSubscriptions(DateTimeOffset now, bool paused)
    {
        bool onGround = signals.TryGetValue(Sig.OnGround, out var og) && og.Value > 0.5;
        double agl = signals.TryGetValue(Sig.Agl, out var aglS) ? aglS.Value : 99999;
        double gs = signals.TryGetValue(Sig.GroundSpeed, out var gsS) ? gsS.Value : 0;

        bool approach = !onGround && agl < 1800 && gs >= 15 && !slew && !paused;
        if (approach) lastApproachUtc = now;
        bool wanted = approach || now - lastApproachUtc < TimeSpan.FromSeconds(35);
        if (landingAvailable && wanted != landingSampling)
        {
            landingSampling = wanted && Native.Request(connection, LandingSampleId, LandingSampleId, 0, 3, 0, 0, 0, 0) >= 0;
            if (!wanted)
            {
                _ = Native.Request(connection, LandingSampleId, LandingSampleId, 0, 0, 0, 0, 0, 0);
                wasLandingAirborne = false;
                departedGroundTime = double.NaN;
                landingContact = null;
                previousTouchdown = null;
                pendingTouchdown = pendingPeak = null;
                landingReplay.Clear();
                lastReplayTime = double.NegativeInfinity;
            }
        }
        if (runwayAvailable && wanted && now >= nextAirportRequest)
        {
            nextAirportRequest = now.AddSeconds(12);
            runwayRequests.Clear();
            runwayPackets.Clear();
            airportCandidates.Clear();
            if (queriedAirports.Count >= 48)
            {
                queriedAirports.Clear();
                landingRunways.Clear();
            }
            _ = RequestAirportList(connection, 0, AirportListId);
        }
    }

    private bool ReadLandingPacket(int id, nint packet, uint size, DateTimeOffset now)
    {
        if (size < 16) return false;
        uint request = unchecked((uint)Marshal.ReadInt32(packet, 12));
        if (id == 8 && request == LandingSampleId)
        {
            if (landingSampling && size >= 40 + landingSample.Length * 8)
            {
                Marshal.Copy(packet + 40, landingSample, 0, landingSample.Length);
                CaptureLandingFrame(now);
            }
            return true;
        }
        if (id == AirportListPacket && request == AirportListId)
        {
            ReadAirportList(packet, size);
            return true;
        }
        if (!runwayRequests.TryGetValue(request, out string? airport)) return false;
        if (id == FacilityDataPacket)
        {
            ReadRunway(packet, size, request, airport);
            return true;
        }
        if (id == FacilityEndPacket)
        {
            FinishRunwayRequest(request, airport);
            return true;
        }
        return false;
    }

    private void CaptureLandingFrame(DateTimeOffset now)
    {
        var v = landingSample;
        if (v[13] != 0 || Math.Abs(v[14] - 1) > 0.05 || pause.IsPaused(now) || !double.IsFinite(v[1]))
        {
            wasLandingAirborne = false;
            pendingTouchdown = pendingPeak = null;
            return;
        }
        if (v[1] < lastReplayTime)
        {
            landingReplay.Clear();
            lastReplayTime = double.NegativeInfinity;
            landingContact = null;
            pendingTouchdown = pendingPeak = null;
            previousTouchdown = null;
            departedGroundTime = double.NaN;
        }
        if (v[1] - lastReplayTime >= 0.19 && double.IsFinite(v[2]) && double.IsFinite(v[3]) &&
            Math.Abs(v[15]) <= 90 && Math.Abs(v[16]) <= 180 && double.IsFinite(v[17]) && double.IsFinite(v[18]))
        {
            lastReplayTime = v[1];
            landingReplay.Enqueue(new(v[1], v[15], v[16], v[17], v[3], v[18], v[2], v[0] != 0));
            while (landingReplay.Count > 300 || v[1] - landingReplay.Peek().Seconds > 58) landingReplay.Dequeue();
        }
        if (v[0] == 0)
        {
            if (!double.IsFinite(departedGroundTime)) departedGroundTime = v[1];
            if (v[1] - departedGroundTime > 3 && (landingContact is not null || pendingTouchdown.HasValue))
            {
                landingContact = null;
                landingContactStamp = null;
                pendingTouchdown = pendingPeak = null;
                previousTouchdown = (v[4], v[5], v[6], v[7], v[8], v[9]);
            }
            previousTouchdown ??= (v[4], v[5], v[6], v[7], v[8], v[9]);
            wasLandingAirborne = true;
            lastAirIas = v[3];
            lastAirTrack = v[10];
            lastAirGroundSpeed = v[19];
            lastAirVsFpm = v[18];
            lastAirTime = v[1];
            return;
        }
        departedGroundTime = double.NaN;
        if (wasLandingAirborne && landingContact is null && pendingTouchdown is null && previousTouchdown.HasValue)
        {
            pendingTouchdown = v[1];
            pendingPeak = ValidG(v[2]);
            contactVsFpm = v[1] - lastAirTime is >= 0 and <= 0.2 && lastAirVsFpm is < -0.5 and >= -10000
                ? lastAirVsFpm : double.NaN;
        }
        if (pendingTouchdown is { } time && v[1] - time <= 1.25)
        {
            pendingPeak = Math.Max(pendingPeak ?? 0, ValidG(v[2]) ?? 0);
            var current = (v[4], v[5], v[6], v[7], v[8], v[9]);
            if (current != previousTouchdown && double.IsFinite(v[4]) && Math.Abs(v[4]) is > 0 and <= 166.67 &&
                Math.Abs(v[5]) <= 90 && Math.Abs(v[6]) <= 180 && Math.Abs(v[7]) <= 90 &&
                Math.Abs(v[8]) <= 180 && Math.Abs(v[9]) <= 360 &&
                LandingAnalysis.DistanceNm(v[5], v[6], v[15], v[16]) < 0.12)
            {
                touchdownTime = time;
                landingContactStamp = now;
                double rate = double.IsFinite(contactVsFpm) ? contactVsFpm : -Math.Abs(v[4] * 60);
                landingContact = new(rate, lastAirIas, -v[7], v[8], v[5], v[6], v[9], lastAirTrack,
                    ValidG(pendingPeak.Value), double.IsFinite(v[11]) ? v[11] : null, double.IsFinite(v[12]) ? v[12] : null)
                    { GroundSpeedKt = lastAirGroundSpeed };
                pendingTouchdown = pendingPeak = null;
            }
        }
        if (landingContact is { } contact && v[1] - touchdownTime is >= 0 and <= 1)
        {
            var peak = ValidG(v[2]);
            if (peak is { } g && g > (contact.PeakG ?? 0)) landingContact = contact with { PeakG = g };
        }
        wasLandingAirborne = false;
    }

    private static double? ValidG(double value) => value is > 0 and < 20 ? value : null;

    private LandingReplayFrame[] ReadReplaySnapshot(double time) => landingReplay
        .Where(frame => frame.Seconds - time is >= -30 and <= 10)
        .Select(frame => frame with { Seconds = frame.Seconds - time }).ToArray();

    private void ReadAirportList(nint packet, uint size)
    {
        if (size < 28) return;
        double curLat = signals.TryGetValue(Sig.Latitude, out var la) ? la.Value : 0;
        double curLon = signals.TryGetValue(Sig.Longitude, out var lo) ? lo.Value : 0;
        foreach (var (icao, region, latitude, longitude) in DecodeAirportList(packet, size))
        {
            double distance = LandingAnalysis.DistanceNm(curLat, curLon, latitude, longitude);
            if (distance <= 14) airportCandidates.Add((icao, region, distance));
        }
        if (Marshal.ReadInt32(packet, 20) + 1 < Marshal.ReadInt32(packet, 24)) return;
        foreach (var (airport, region, _) in airportCandidates.OrderBy(a => a.Distance).Take(8))
            RequestRunways(airport, region);
        airportCandidates.Clear();
    }

    private void RequestRunways(string airport, string region)
    {
        if (queriedAirports.Contains(airport) || runwayRequests.ContainsValue(airport)) return;
        uint request = nextRunwayRequest++;
        if (RequestFacility(connection, RunwayDefinitionId, request, airport, region) >= 0)
            runwayRequests[request] = airport;
    }

    private static IEnumerable<(string Icao, string Region, double Latitude, double Longitude)> DecodeAirportList(nint packet, uint size)
    {
        const int headerBytes = 28, regionBytes = 3, coordinatesBytes = 24;
        if (size < headerBytes) yield break;
        int count = Marshal.ReadInt32(packet, 16);
        if (count <= 0) yield break;
        long payloadBytes = size - headerBytes;
        int identBytes = payloadBytes == count * (6 + regionBytes + coordinatesBytes) ? 6
            : payloadBytes == count * (9 + regionBytes + coordinatesBytes) ? 9 : 0;
        if (identBytes == 0) yield break;
        int coordinateOffset = identBytes + regionBytes;
        int entryBytes = coordinateOffset + coordinatesBytes;
        for (int i = 0; i < count; i++)
        {
            nint entry = packet + headerBytes + i * entryBytes;
            string? icao = Marshal.PtrToStringAnsi(entry, identBytes)?.TrimEnd('\0', ' ');
            if (string.IsNullOrEmpty(icao)) continue;
            string region = Marshal.PtrToStringAnsi(entry + identBytes, regionBytes)?.TrimEnd('\0', ' ') ?? "";
            double latitude = ReadDouble(entry + coordinateOffset), longitude = ReadDouble(entry + coordinateOffset + 8);
            if (Math.Abs(latitude) <= 90 && Math.Abs(longitude) <= 180 && (Math.Abs(latitude) > 0.001 || Math.Abs(longitude) > 0.001))
                yield return (icao, region, latitude, longitude);
        }
    }

    private void ReadRunway(nint packet, uint size, uint request, string airport)
    {
        const int data = 40;
        if (size < data) return;
        int type = Marshal.ReadInt32(packet, 24);
        if (type == 1 && size >= data + 44)
        {
            nint p = packet + data;
            double lat = ReadDouble(p), lon = ReadDouble(p + 8), heading = ReadFloat(p + 16);
            double length = ReadFloat(p + 20), width = ReadFloat(p + 24);
            if (!(Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180 && length > 30 && width > 1 && double.IsFinite(heading))) return;
            var primary = new LandingRunway(airport, Ident(p + 28), lat, lon, heading, length, width, 0);
            var secondary = primary with { Ident = Ident(p + 36), HeadingDeg = (heading + 180) % 360 };
            runwayPackets[(request, Marshal.ReadInt32(packet, 16))] = new(primary, secondary);
        }
        else if (type == 23 && size >= data + 8 && runwayPackets.TryGetValue((request, Marshal.ReadInt32(packet, 20)), out var runway))
        {
            double length = ReadFloat(packet + data);
            runway.Thresholds.Add(Marshal.ReadInt32(packet, data + 4) == 0 || !double.IsFinite(length) || length < 0 ? 0 : length);
        }
    }

    private void FinishRunwayRequest(uint request, string airport)
    {
        bool receivedRunways = false;
        foreach (var pair in runwayPackets.Where(p => p.Key.Request == request).ToArray())
        {
            receivedRunways = true;
            var runway = pair.Value;
            landingRunways.Add(runway.Primary with { DisplacedThresholdM = Math.Clamp(runway.Thresholds.ElementAtOrDefault(0), 0, runway.Primary.LengthM / 2) });
            landingRunways.Add(runway.Secondary with { DisplacedThresholdM = Math.Clamp(runway.Thresholds.ElementAtOrDefault(1), 0, runway.Secondary.LengthM / 2) });
            runwayPackets.Remove(pair.Key);
        }
        if (receivedRunways) queriedAirports.Add(airport);
        runwayRequests.Remove(request);
    }

    private static string Ident(nint p)
    {
        int side = Marshal.ReadInt32(p, 4);
        return $"{Marshal.ReadInt32(p):00}{(side is >= 0 and <= 6 ? new[] { "", "L", "R", "C", "W", "A", "B" }[side] : "")}";
    }

    private static double ReadDouble(nint p) => BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p));
    private static float ReadFloat(nint p) => BitConverter.Int32BitsToSingle(Marshal.ReadInt32(p));

    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToFacilityDefinition", CharSet = CharSet.Ansi)]
    private static extern int AddFacility(nint handle, uint definition, string field);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestFacilitiesList_EX1")]
    private static extern int RequestAirportList(nint handle, uint type, uint request);
    [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestFacilityData", CharSet = CharSet.Ansi)]
    private static extern int RequestFacility(nint handle, uint definition, uint request, string icao, string region);
}
