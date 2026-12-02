using System.Runtime.InteropServices;
using CheckerenList.Core;

namespace CheckerenList.Sim;

/// <summary>
/// Read-only MSFS 2020 / 2024 client on the official x64 SimConnect C ABI, adapted from PilotPing's Msfs.cs.
/// There is deliberately no client event, key event or data write in this class.
/// Poll must be called from one thread at a time.
/// </summary>
public sealed class MsfsSource(Func<string> configuredPath) : ISimSource
{
    private const uint CoreDefinition = 1, ModelDefinition = 2, FirstSignalDefinition = 100;
    private const uint AircraftStateRequest = 20, SimStateRequest = 21;
    private const uint PmdgOnceRequest = 30, PmdgChangeRequest = 31;
    private const uint EventPause = 10, EventSim = 11, EventFlightLoaded = 13, EventPauseEx1 = 14, EventAircraftLoaded = 15;

    /// <summary>Known-good block, requested as one packet.</summary>
    private static readonly (string Name, string Variable, string Unit)[] Core =
    [
        (Sig.OnGround, "SIM ON GROUND", "Bool"), (Sig.GroundSpeed, "GROUND VELOCITY", "knots"),
        (Sig.Ias, "AIRSPEED INDICATED", "knots"), (Sig.VerticalSpeed, "VERTICAL SPEED", "feet per minute"),
        (Sig.Agl, "PLANE ALT ABOVE GROUND", "feet"), (Sig.Altitude, "PLANE ALTITUDE", "feet"),
        (Sig.Latitude, "PLANE LATITUDE", "degrees"), (Sig.Longitude, "PLANE LONGITUDE", "degrees"),
        ("_slew", "IS SLEW ACTIVE", "Bool"), ("_rate", "SIMULATION RATE", "number"), ("_time", "ABSOLUTE TIME", "seconds")
    ];

    private const string CameraSignal = "_camera";

    /// <summary>CAMERA STATE values of screens where nobody is flying yet: waiting, world map, menu, the loading
    /// screen and "Ready to fly". The simulator runs behind them (an add-on already starts engines and lights, and
    /// "on a runway" still reads 0), so nothing there may count. Measured in MSFS 2024 on 29.11.2026: loading 31,
    /// Ready to fly 16, cockpit 2. The pause menu reports its own pause.</summary>
    public static bool IsLoadingScreen(double cameraState) => (int)Math.Round(cameraState) is 11 or 12 or 15 or 16 or 31;

    private bool OnLoadingScreen => signals.TryGetValue(CameraSignal, out var camera) && IsLoadingScreen(camera.Value);

    /// <summary>Each gets its own definition, so a variable the sim rejects cannot shift the others.</summary>
    private static readonly (string Name, string Variable, string Unit)[] Standard =
    [
        (Sig.Engine1, "GENERAL ENG COMBUSTION:1", "Bool"), (Sig.Engine2, "GENERAL ENG COMBUSTION:2", "Bool"),
        (Sig.ParkBrake, "BRAKE PARKING POSITION", "position"), (Sig.FlapsHandle, "FLAPS HANDLE INDEX", "number"),
        (Sig.GearHandle, "GEAR HANDLE POSITION", "Bool"), (Sig.GearExtended, "GEAR TOTAL PCT EXTENDED", "percent"),
        (Sig.Beacon, "LIGHT BEACON", "Bool"), (Sig.PushbackState, "PUSHBACK STATE", "Enum"),
        (Sig.ForwardSpeed, "VELOCITY BODY Z", "knots"), (Sig.OnRunway, "ON ANY RUNWAY", "Bool"),
        (Sig.Strobe, "LIGHT STROBE", "Bool"), (Sig.N1First, "TURB ENG N1:1", "percent"), (Sig.N1Second, "TURB ENG N1:2", "percent"),
        (CameraSignal, "CAMERA STATE", "Enum")
    ];

    private static nint library;
    private static readonly object LibraryGate = new();
    public static string? LibraryPath { get; private set; }

    private nint connection;
    private DateTimeOffset nextAttempt, lastPacket, lastIdentityRequest;
    private readonly PauseDetector pause = new();
    private readonly Dictionary<uint, string> definitions = [];
    private readonly HashSet<uint> booleans = [];
    private readonly HashSet<uint> momentaryIds = [];
    private readonly Dictionary<string, (double Raw, DateTimeOffset Pressed, double Value)> pushes = [];
    private readonly Dictionary<uint, double> offsets = [];
    private readonly Dictionary<uint, uint> sendIds = [];
    private readonly Dictionary<string, SignalSample> signals = [];
    private readonly HashSet<string> rejected = [];
    private AircraftProfile? profile;
    private AircraftProfile? requestedProfile;
    private bool profileChanged;
    /// <summary>Signals this profile takes from the PMDG data broadcast: signal name to "PMDG:..." name.</summary>
    private readonly Dictionary<string, string> pmdgSignals = [];
    private byte[]? pmdgBlock;
    private bool pmdgDefined, pmdgRequested;
    private SimKind kind = SimKind.Unknown;
    private string flight = "initial", version = "", session = "", title = "", path = "", model = "";
    private double rate = 1;
    private bool slew, haveCore, simStopped;
    private uint nextDefinition = FirstSignalDefinition;

    public string Status { get; private set; } = "MSFS bekleniyor";
    public IReadOnlyCollection<string> RejectedSignals => rejected;

    static MsfsSource() => NativeLibrary.SetDllImportResolver(typeof(MsfsSource).Assembly,
        (name, _, _) => name == "SimConnect.dll" ? library : 0);

    public static IEnumerable<string> Candidates()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "SimConnect.dll");
        foreach (string candidate in SimConnectFiles.InstalledCandidates(true)) yield return candidate;
    }

    private void Load()
    {
        lock (LibraryGate)
        {
            if (library != 0) return;
            var candidates = string.IsNullOrWhiteSpace(configuredPath()) ? Candidates() : Candidates().Prepend(configuredPath());
            foreach (var candidate in candidates.Where(File.Exists))
            {
                if (!SimConnectFiles.IsX64Dll(candidate)) continue;
                if (!NativeLibrary.TryLoad(Path.GetFullPath(candidate), out var loaded)) continue;
                if (new[] { "SimConnect_Open", "SimConnect_Close", "SimConnect_GetNextDispatch", "SimConnect_AddToDataDefinition",
                        "SimConnect_RequestDataOnSimObject", "SimConnect_RequestSystemState", "SimConnect_SubscribeToSystemEvent" }
                    .All(e => NativeLibrary.TryGetExport(loaded, e, out _)))
                {
                    library = loaded;
                    LibraryPath = candidate;
                    return;
                }
                NativeLibrary.Free(loaded);
            }
        }
        throw new DllNotFoundException("SimConnect.dll");
    }

    public void SetProfile(AircraftProfile? value)
    {
        if (ReferenceEquals(value, requestedProfile)) return;
        requestedProfile = value;
        profileChanged = true;
    }

    public Task<Snapshot> PollAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Poll(DateTimeOffset.UtcNow));
    }

    private Snapshot Poll(DateTimeOffset now)
    {
        try
        {
            if (connection == 0)
            {
                if (now < nextAttempt) return new() { Time = now };
                nextAttempt = now.AddSeconds(5);
                Open(now);
                if (connection == 0) return new() { Time = now };
            }
            if (profileChanged) RegisterProfile();
            Dispatch(now);
            if (connection == 0) return new() { Time = now };
            StampPmdg();
            StampPushes(now);

            bool stoppedOnPurpose = haveCore && (simStopped || pause.IsPaused(now) || OnLoadingScreen);
            if (now - lastPacket > (stoppedOnPurpose ? TimeSpan.FromMinutes(30) : TimeSpan.FromSeconds(30)))
            {
                Disconnect("SimConnect veri akışı durdu; yeniden bağlanılacak");
                return new() { Time = now };
            }
            if (now - lastIdentityRequest > TimeSpan.FromSeconds(10)) RequestIdentity(now);
            if (!haveCore) return new() { Time = now };

            bool paused = pause.IsPaused(now) || simStopped || OnLoadingScreen;
            return new Snapshot
            {
                // While paused MSFS may stop sending; the old signal values stay old and cannot confirm anything.
                Time = paused ? now : lastPacket,
                Connected = true,
                Sim = kind,
                SimVersion = version,
                Paused = paused,
                Slew = slew,
                SimRate = rate,
                Session = session,
                Flight = flight,
                Aircraft = new(title, path, "", model),
                Signals = new Dictionary<string, SignalSample>(signals)
            };
        }
        catch (DllNotFoundException)
        {
            nextAttempt = now.AddSeconds(30);
            Status = "SimConnect.dll bulunamadı. Ayarlar'dan resmi x64 SimConnect.dll seçin.";
            return new() { Time = now };
        }
        catch (Exception e) when (e is EntryPointNotFoundException or BadImageFormatException or COMException or IOException or UnauthorizedAccessException)
        {
            Disconnect("MSFS bağlantısı kurulamadı: " + e.GetType().Name);
            return new() { Time = now };
        }
    }

    private void Open(DateTimeOffset now)
    {
        Load();
        if (Native.Open(out connection, "CheckerenList", 0, 0, 0, 0) < 0)
        {
            connection = 0;
            Status = "MSFS bekleniyor (simülatör kapalı)";
            return;
        }
        session = Guid.NewGuid().ToString("N");
        kind = SimKind.Unknown;
        version = "";
        title = path = model = "";
        haveCore = false;
        simStopped = false;
        lastPacket = now;
        pause.Reset();
        definitions.Clear();
        sendIds.Clear();
        signals.Clear();
        rejected.Clear();
        nextDefinition = FirstSignalDefinition;
        profile = null;
        profileChanged = true;
        pmdgDefined = pmdgRequested = false;

        foreach (var field in Core)
            Check(Native.Add(connection, CoreDefinition, field.Variable, field.Unit, 4, 0, uint.MaxValue));
        Check(Native.Add(connection, CoreDefinition, "TITLE", null, 9, 0, uint.MaxValue));
        // Period SECOND without the "changed" flag: every value arrives each second, so its age is real.
        Check(Native.Request(connection, CoreDefinition, CoreDefinition, 0, 4, 0, 0, 0, 0));
        _ = Native.Add(connection, ModelDefinition, "ATC MODEL", null, 9, 0, uint.MaxValue);
        _ = Native.Request(connection, ModelDefinition, ModelDefinition, 0, 4, 0, 0, 0, 0);
        Check(Native.Subscribe(connection, EventPause, "Pause"));
        _ = Native.Subscribe(connection, EventPauseEx1, "Pause_EX1");
        Check(Native.Subscribe(connection, EventSim, "Sim"));
        _ = Native.Subscribe(connection, EventFlightLoaded, "FlightLoaded");
        _ = Native.Subscribe(connection, EventAircraftLoaded, "AircraftLoaded");
        RequestIdentity(now);
        Status = "SimConnect açıldı; uçuş verisi bekleniyor";
    }

    private void RequestIdentity(DateTimeOffset now)
    {
        lastIdentityRequest = now;
        _ = Native.SystemState(connection, AircraftStateRequest, "AircraftLoaded");
        _ = Native.SystemState(connection, SimStateRequest, "Sim");
    }

    /// <summary>A push button only sends when it changes: keep its reading fresh, and keep a press visible long
    /// enough for the once-a-second logic to see it.</summary>
    private void StampPushes(DateTimeOffset now)
    {
        foreach (var (name, push) in pushes)
        {
            bool recent = now - push.Pressed < MomentaryMemory;
            signals[name] = new SignalSample(recent ? push.Value : push.Raw, lastPacket);
        }
    }

    private static readonly TimeSpan MomentaryMemory = TimeSpan.FromSeconds(6);

    private void RegisterProfile()
    {
        profileChanged = false;
        profile = requestedProfile;
        Unregister();

        var wanted = Standard.ToDictionary(s => s.Name, s => (s.Variable, s.Unit));
        if (profile is not null)
            foreach (var (name, definition) in profile.Signals)
                if (definition.Msfs is { Var.Length: > 0 } msfs)
                    wanted[name] = (msfs.Var, msfs.Unit);

        foreach (var (name, (variable, unit)) in wanted)
        {
            if (variable.StartsWith(PmdgNg3.Prefix, StringComparison.Ordinal))
            {
                pmdgSignals[name] = variable;
                continue;
            }
            uint id = nextDefinition++;
            definitions[id] = name;
            if (profile?.Signals.GetValueOrDefault(name)?.Msfs is { Offset: not 0 } shifted) offsets[id] = shifted.Offset;
            if (unit.Equals("Bool", StringComparison.OrdinalIgnoreCase)) booleans.Add(id);
            Track(name, id, Native.Add(connection, id, variable, unit, 4, 0, uint.MaxValue));
            bool momentary = profile?.Signals.GetValueOrDefault(name)?.Msfs is { Momentary: true };
            if (momentary) momentaryIds.Add(id);
            // Every second for ordinary values; a push button is up again before the next second.
            Track(name, id, Native.Request(connection, id, id, 0, momentary ? 2u : 4u, momentary ? 1u : 0u, 0, 0, 0));
        }
        if (pmdgSignals.Count > 0) RequestPmdg();
    }

    /// <summary>
    /// Asks for the PMDG data block: what is there now, then every change. These calls only read; PMDG's control
    /// area, through which a program could press switches, is never opened.
    /// </summary>
    private void RequestPmdg()
    {
        if (!pmdgDefined)
        {
            if (Native.MapClientData(connection, PmdgNg3.DataName, PmdgNg3.DataId) < 0 ||
                Native.AddClientData(connection, PmdgNg3.DataDefinition, 0, PmdgNg3.Size, 0, uint.MaxValue) < 0)
            {
                foreach (var name in pmdgSignals.Keys) rejected.Add(name);
                return;
            }
            pmdgDefined = true;
        }
        const uint once = 1, onSet = 3, changed = 1;
        _ = Native.RequestClientData(connection, PmdgNg3.DataId, PmdgOnceRequest, PmdgNg3.DataDefinition, once, 0, 0, 0, 0);
        _ = Native.RequestClientData(connection, PmdgNg3.DataId, PmdgChangeRequest, PmdgNg3.DataDefinition, onSet, changed, 0, 0, 0);
        pmdgRequested = true;
    }

    /// <summary>
    /// PMDG sends only changes, so the last block stays true while the simulator keeps running; it carries the
    /// time of the latest ordinary packet, and goes stale with it.
    /// </summary>
    private void StampPmdg()
    {
        if (!haveCore || pmdgBlock is null) return;
        foreach (var (name, variable) in pmdgSignals)
        {
            if (PmdgNg3.TryRead(variable, pmdgBlock, out double value)) signals[name] = new(value, lastPacket);
            else signals.Remove(name);
        }
    }

    /// <summary>Definition ids are never reused, so late packets of old registrations are ignored.</summary>
    private void Unregister()
    {
        foreach (uint id in definitions.Keys)
        {
            _ = Native.Request(connection, id, id, 0, 0, 0, 0, 0, 0); // stop
            _ = Native.Clear(connection, id);
        }
        if (pmdgRequested)
        {
            _ = Native.RequestClientData(connection, PmdgNg3.DataId, PmdgChangeRequest, PmdgNg3.DataDefinition, 0, 0, 0, 0, 0); // stop
            pmdgRequested = false;
        }
        pmdgSignals.Clear();
        pmdgBlock = null;
        definitions.Clear();
        booleans.Clear();
        momentaryIds.Clear();
        pushes.Clear();
        offsets.Clear();
        sendIds.Clear();
        rejected.Clear();
        foreach (var name in signals.Keys.Except(Core.Select(c => c.Name)).ToList()) signals.Remove(name);
    }

    private void Track(string name, uint definition, int result)
    {
        if (result < 0) { rejected.Add(name); return; }
        if (Native.LastSentPacketId(connection, out uint sendId) >= 0) sendIds[sendId] = definition;
    }

    private void Dispatch(DateTimeOffset now)
    {
        for (int i = 0; i < 1024 && connection != 0; i++)
        {
            if (Native.Next(connection, out var packet, out uint size) < 0) break;
            if (packet == 0 || size < 12) continue;
            int id = Marshal.ReadInt32(packet, 8);
            switch (id)
            {
                case 1 when size >= 24: // exception: isolate the failing variable, keep the session
                    if (sendIds.TryGetValue(unchecked((uint)Marshal.ReadInt32(packet, 16)), out var failed) &&
                        definitions.TryGetValue(failed, out var failedName))
                    {
                        rejected.Add(failedName);
                        signals.Remove(failedName);
                    }
                    break;
                case 2 when size >= 276: // open: which simulator is this?
                    int major = Marshal.ReadInt32(packet, 268), minor = Marshal.ReadInt32(packet, 272);
                    string application = Marshal.PtrToStringAnsi(packet + 12) ?? "";
                    kind = major switch { 11 => SimKind.Msfs2020, 12 => SimKind.Msfs2024, _ => SimKind.Unknown };
                    version = $"{application} {major}.{minor}";
                    break;
                case 3:
                    Disconnect("MSFS kapandı");
                    nextAttempt = now.AddSeconds(5);
                    break;
                case 4 when size >= 24:
                    int eventId = Marshal.ReadInt32(packet, 16);
                    uint data = unchecked((uint)Marshal.ReadInt32(packet, 20));
                    if (eventId == EventPause) pause.SetPauseEvent(data != 0, now);
                    else if (eventId == EventSim) { simStopped = data == 0; pause.SetRunning(data != 0); }
                    else if (eventId == EventPauseEx1) pause.SetPauseEx1(data, now);
                    break;
                case 6 when size >= 24: // a flight or aircraft file was loaded
                    if (Marshal.ReadInt32(packet, 16) == EventFlightLoaded) flight = Guid.NewGuid().ToString("N");
                    NewSession(now);
                    break;
                case 15 when size >= 284: // system state
                    int request = Marshal.ReadInt32(packet, 12);
                    if (request == AircraftStateRequest)
                    {
                        string loaded = Marshal.PtrToStringAnsi(packet + 24, 260).Split('\0')[0];
                        if (loaded.Length > 0 && !loaded.Equals(path, StringComparison.OrdinalIgnoreCase))
                        {
                            bool replaced = path.Length > 0;
                            path = loaded;
                            if (replaced) NewSession(now);
                        }
                    }
                    else if (request == SimStateRequest)
                    {
                        simStopped = Marshal.ReadInt32(packet, 16) == 0;
                        pause.SetRunning(!simStopped);
                    }
                    break;
                case 8 when size >= 40:
                    ReadData(packet, size, now);
                    break;
                case 16 when size >= 40 + PmdgNg3.Size: // client data: the PMDG block
                    uint answered = unchecked((uint)Marshal.ReadInt32(packet, 12));
                    if (pmdgRequested && answered is PmdgOnceRequest or PmdgChangeRequest)
                    {
                        var block = new byte[PmdgNg3.Size];
                        Marshal.Copy(packet + 40, block, 0, block.Length);
                        if (PmdgNg3.Written(block)) pmdgBlock = block;
                    }
                    break;
            }
        }
    }

    private void NewSession(DateTimeOffset now)
    {
        session = Guid.NewGuid().ToString("N");
        Unregister();
        signals.Clear();
        haveCore = false;
        pause.ResetSamples();
        profileChanged = true; // re-register add-on variables after the reload
        RequestIdentity(now);
    }

    private void ReadData(nint packet, uint size, DateTimeOffset now)
    {
        uint request = unchecked((uint)Marshal.ReadInt32(packet, 12));
        if (request == CoreDefinition)
        {
            if (size < 40 + Core.Length * 8 + 256) return;
            var values = new double[Core.Length];
            Marshal.Copy(packet + 40, values, 0, values.Length);
            if (values.Any(v => !double.IsFinite(v))) return;
            string aircraft = (Marshal.PtrToStringAnsi(packet + 40 + Core.Length * 8, 256) ?? "").Split('\0')[0];
            double latitude = values[6], longitude = values[7];
            if (Math.Abs(latitude) > 90 || Math.Abs(longitude) > 180) return;
            // Main menu: camera at 0/0 with nothing loaded.
            if (Math.Abs(latitude) < 0.01 && Math.Abs(longitude) < 0.01)
            {
                lastPacket = now;
                haveCore = false;
                Status = "SimConnect açık; uçuş yüklenmedi";
                return;
            }
            if (title.Length > 0 && aircraft != title)
            {
                title = aircraft;
                NewSession(now);
                return;
            }
            title = aircraft;
            for (int i = 0; i < Core.Length; i++)
                signals[Core[i].Name] = new(Core[i].Unit == "Bool" ? Flag(values[i]) : values[i], now);
            slew = values[8] != 0;
            rate = values[9] <= 0 ? 1 : values[9];
            pause.Sample(latitude, longitude, values[1], values[0] != 0, values[10], now);
            lastPacket = now;
            haveCore = true;
            Status = $"{kind.Display()} • canlı";
        }
        else if (request == ModelDefinition)
        {
            if (size >= 40 + 256) model = (Marshal.PtrToStringAnsi(packet + 40, 256) ?? "").Split('\0')[0];
        }
        else if (definitions.TryGetValue(request, out var name) && !rejected.Contains(name) && size >= 48)
        {
            var value = new double[1];
            Marshal.Copy(packet + 40, value, 0, 1);
            if (!double.IsFinite(value[0])) return;
            double read = (booleans.Contains(request) ? Flag(value[0]) : value[0]) + offsets.GetValueOrDefault(request);
            signals[name] = new(read, now);
            if (momentaryIds.Contains(request))
            {
                var before = pushes.GetValueOrDefault(name);
                pushes[name] = value[0] != 0 ? (read, now, read) : (read, before.Pressed, before.Value);
            }
        }
    }

    private static double Flag(double raw) => raw != 0 ? 1 : 0;

    private void Disconnect(string status)
    {
        if (connection != 0) _ = Native.Close(connection);
        connection = 0;
        haveCore = false;
        signals.Clear();
        Status = status;
    }

    private static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }

    public void Dispose() => Disconnect("Durduruldu");

    private static class Native
    {
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Open", CharSet = CharSet.Ansi)] internal static extern int Open(out nint handle, string name, nint window, uint msg, nint ev, uint config);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Close")] internal static extern int Close(nint h);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToDataDefinition", CharSet = CharSet.Ansi)] internal static extern int Add(nint h, uint id, string name, string? unit, uint type, float epsilon, uint datum);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_ClearDataDefinition")] internal static extern int Clear(nint h, uint id);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestDataOnSimObject")] internal static extern int Request(nint h, uint request, uint definition, uint obj, uint period, uint flags, uint origin, uint interval, uint limit);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetNextDispatch")] internal static extern int Next(nint h, out nint data, out uint size);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_SubscribeToSystemEvent", CharSet = CharSet.Ansi)] internal static extern int Subscribe(nint h, uint id, string name);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestSystemState", CharSet = CharSet.Ansi)] internal static extern int SystemState(nint h, uint id, string name);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetLastSentPacketID")] internal static extern int LastSentPacketId(nint h, out uint sendId);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_MapClientDataNameToID", CharSet = CharSet.Ansi)] internal static extern int MapClientData(nint h, string name, uint id);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToClientDataDefinition")] internal static extern int AddClientData(nint h, uint definition, uint offset, uint size, float epsilon, uint datum);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestClientData")] internal static extern int RequestClientData(nint h, uint clientData, uint request, uint definition, uint period, uint flags, uint origin, uint interval, uint limit);
    }
}
