using System.Net;
using System.Text;
using CheckerenList.Core;
using CheckerenList.Sim;

// "probe msfs|xplane [seconds]": connect with the app's own adapter and print what it reads (read-only).
if (args is ["probe", var target, ..])
{
    int seconds = args.Length > 2 ? int.Parse(args[2]) : 10;
    using ISimSource probe = target == "msfs" ? new MsfsSource(() => "") : new XPlaneSource();
    Snapshot seen = new();
    for (var until = DateTime.UtcNow.AddSeconds(seconds); DateTime.UtcNow < until; await Task.Delay(500))
    {
        var next = await probe.PollAsync(default);
        if (!next.Connected) continue;
        seen = next;
        if (seen.Signals.Count > 12 && seen.Aircraft.Known) { await Task.Delay(2500); seen = await probe.PollAsync(default); break; }
    }
    Console.WriteLine("status: " + probe.Status);
    if (target == "msfs") Console.WriteLine("SimConnect.dll: " + (MsfsSource.LibraryPath ?? "not loaded"));
    if (probe is XPlaneSource x && x.Missing.Count > 0) Console.WriteLine("missing datarefs: " + string.Join(", ", x.Missing));
    if (!seen.Connected) return 1;
    Console.WriteLine($"sim: {seen.Sim} ({seen.SimVersion}) paused={seen.Paused}");
    Console.WriteLine($"aircraft: title='{seen.Aircraft.Title}' icao='{seen.Aircraft.Icao}' path='{seen.Aircraft.Path}'");
    foreach (var (name, sample) in seen.Signals.OrderBy(s => s.Key))
        Console.WriteLine(FormattableString.Invariant($"  {name} = {sample.Value:0.####}"));
    return 0;
}

var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "CheckerenList.sln"))) root = Path.GetDirectoryName(root);
if (root is null) { Console.WriteLine("repository root not found"); return 2; }

// "recording-list <output.md>": the recording sheet, generated from the same ids the app looks for.
if (args is ["recording-list", var output, ..])
{
    var sheet = RecordingList.Build(ProfileLibrary.Load(Path.Combine(root, "profiles")).Profiles, args.Length <= 2 ? "fenix-a320" : args[2] == "all" ? null : args[2]);
    File.WriteAllText(output, RecordingList.ToMarkdown(sheet, Path.Combine(root, "recordings")));
    Console.WriteLine($"{sheet.Count} lines -> {output}");
    return 0;
}

if (args is ["voice-matrix", var ffmpeg, ..] && args.Length >= 3)
{
    VoiceMatrix.Run(root, ffmpeg, args.Skip(2));
    return 0;
}

if (args is ["voice-clips", var ffmpegClips, var modelDir, ..] && args.Length >= 4)
{
    VoiceMatrix.InspectClips(root, ffmpegClips, modelDir, args.Skip(3));
    return 0;
}

int passed = 0, failed = 0;
void Test(string name, Action body)
{
    try { body(); passed++; Console.WriteLine("PASS  " + name); }
    catch (Exception e) { failed++; Console.WriteLine("FAIL  " + name + " — " + e.Message); }
}
static void Check(bool condition, string what) { if (!condition) throw new Exception(what); }

var load = ProfileLibrary.Load(Path.Combine(root, "profiles"));
var fenix = load.Profiles.FirstOrDefault(p => p.Id == "fenix-a320")!;
var epoch = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

Test("all shipped profiles load", () =>
{
    Check(load.Errors.Count == 0, string.Join(" | ", load.Errors));
    Check(load.Profiles.Count == 14, "expected 14 approved profiles (A32X + A330 + B737 + PMDG 777 + iniBuilds A350 + Phenom 300E + generic), got " + load.Profiles.Count);
});

Test("Phenom 300E is recognised and its lists open through a whole flight", () =>
{
    var none = new Dictionary<string, string>();
    foreach (var (title, path) in new[] { ("Some livery", @"SimObjects\Airplanes\fsreborn-fsr300e\aircraft.cfg"), ("FSReborn Phenom 300E", "") })
        Check(ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024, new(title, path), none).Profile?.Id == "fsreborn-phenom-300e", "not matched: " + title);

    // The sample flight, with the Airbus readings renamed to the standard ones this profile reads.
    var script = ReplayScript.Load(Path.Combine(root, "samples", "fenix-tam-ucus.json"));
    var names = new Dictionary<string, string>
    {
        ["a32x.parkBrake"] = Sig.ParkBrake, ["a32x.beacon"] = Sig.Beacon, ["a32x.flaps"] = Sig.FlapsHandle,
        ["a32x.gearLever"] = Sig.GearHandle, ["a32x.landingL"] = Sig.Strobe,
    };
    void Rename(Dictionary<string, double> values)
    {
        foreach (var (from, to) in names)
            if (values.Remove(from, out double value)) values[to] = value;
    }
    Rename(script.Initial);
    foreach (var step in script.Steps)
    {
        Rename(step.Set);
        step.Ramp = step.Ramp.Select(n => names.GetValueOrDefault(n, n)).ToList();
    }
    script.Aircraft = new() { Title = "FSReborn Phenom 300E", Path = @"SimObjects\Airplanes\fsreborn-fsr300e\aircraft.cfg" };

    var time = epoch;
    var source = new ReplaySource(script, () => time);
    var (session, _, _, history) = NewSession();
    var started = new List<(string Id, int At)>();
    ChecklistDefinition? running = null;
    int openSince = 0, index = -1;
    for (int second = 0; second <= 2400; second++, time = time.AddSeconds(1))
    {
        session.Tick(source.PollAsync(default).Result, time);
        var engine = session.Engine;
        if (second % 5 == 0 && history.Any(h => h.Item == "beacon_off") && !started.Any(x => x.Id == "secure"))
            session.FlowByVoice("last passenger left");
        if (engine.Active && !ReferenceEquals(engine.Checklist, running)) { running = engine.Checklist; started.Add((running!.Id, second)); }
        if (engine.Index != index) { index = engine.Index; openSince = second; }
        if (engine.Current is { } current && second % 2 == 0)
        {
            if (!current.Readable) session.Command(VoiceCommandKind.Confirm, true, time, "checked");
            else if (second - openSince > 12) session.Command(VoiceCommandKind.Skip, false, time);
        }
    }
    var wanted = new[] { "before_start", "after_start", "taxi", "before_takeoff", "after_takeoff", "descent", "approach", "landing", "after_landing", "shutdown", "secure" };
    // Whatever comes after "secure" belongs to the next leg.
    Check(started.Select(x => x.Id).Take(wanted.Length).SequenceEqual(wanted), "opened: " + string.Join(", ", started.Select(x => x.Id + "@" + x.At)));
});

Test("no shipped mapping claims live verification", () =>
    Check(load.Profiles.SelectMany(p => p.Signals.Values).All(s => s.VerifiedOn.Count == 0), "verifiedOn must stay empty until a live test"));

Test("L:Var existence comes from fresh raw values before translation", () =>
{
    const string name = "a32x.landingL";
    var (verify, memory, _) = NewVerifier();
    Snapshot With(int t, double raw, double value, int age = 0)
    {
        var s = Live(t, []);
        return s with { Signals = new Dictionary<string, SignalSample>
        {
            [name] = new(value, s.Time.AddSeconds(-age)) { RawValue = raw }
        } };
    }
    CheckState State(Snapshot s, double expected)
    {
        memory.Observe(s);
        return verify.Evaluate(fenix, Condition.Of(name, "eq", expected), s, s.Time).State;
    }
    Check(State(With(0, 1, 0, 10), 0) == CheckState.Unknown, "stale value became readable");
    Check(State(With(1, 0, -1), -1) == CheckState.Unknown, "missing L:Var appeared retracted");
    memory.Observe(With(0, 1, 0), epoch.AddSeconds(30));
    Check(State(With(31, 0, -1), -1) == CheckState.Unknown, "delayed snapshot proved presence");
    Check(State(With(2, 1, 0), 0) == CheckState.Met, "real off position was not readable");
    Check(State(With(3, 0, -1), -1) == CheckState.Met, "proven L:Var lost its genuine zero");
    memory.Reset();
    Check(State(With(4, 10, double.NaN), 0) == CheckState.Unknown, "unmapped position became readable");
    Check(State(With(5, 0, -1), -1) == CheckState.Met, "unmapped nonzero raw value did not prove existence");
});

Test("mapping keys distinguish transforms and preserve plain mapping confirmations", () =>
{
    var p = new AircraftProfile { Id = "fixture" };
    const string name = "toggle";
    var msfs = new MsfsSignal { Var = "L:SWITCH", Unit = "number" };
    p.Signals[name] = new SignalDefinition { Msfs = msfs };
    string Key() => Verifier.TrustKey(p, SimKind.Msfs2024, name);
    Check(Key() == "fixture|msfs2024|toggle|L:SWITCH (number)", "plain key changed");
    msfs.Map = new() { ["0"] = 0, ["10"] = 1 };
    var first = Key();
    msfs.Map = new() { ["10"] = 1, ["0"] = 0 };
    Check(Key() == first, "map order changed the key");
    msfs.Map["10"] = 2;
    Check(Key() != first, "edited map retained trust");
    var mapped = Key();
    msfs.Momentary = true;
    Check(Key() != mapped, "momentary mapping retained trust");
    msfs.Map = null;
    msfs.Offset = 0.001;
    var offset = Key();
    msfs.Offset = 0.002;
    Check(Key() != offset, "rounded offset retained trust");
});

Test("delayed voice commands carry their own confidence and phrase context", () =>
{
    var dispatch = new Queue<Action>();
    var results = new List<(string Text, string Context, bool Clear)>();
    void Enqueue(CheckerenList.App.RecognizedSpeech speech) =>
        dispatch.Enqueue(() => results.Add((speech.Text, speech.Context, speech.ClearForFlow)));
    Enqueue(CheckerenList.App.VoiceInput.Decode("""
        {"text":"restart checklist","result":[{"conf":0.65},{"conf":0.97}]}
        """, "first/item"));
    Enqueue(CheckerenList.App.VoiceInput.Decode("""
        {"text":"cabin report received","result":[{"conf":0.95},{"conf":0.96},{"conf":0.99}]}
        """, "second/item"));
    while (dispatch.TryDequeue(out var action)) action();
    Check(results.SequenceEqual(new[] { ("restart checklist", "first/item", false), ("cabin report received", "second/item", true) }),
        "a delayed command lost its own confidence or context");
});

Test("voice input drops a stopped capture and retries after backoff", () =>
{
    long now = 100;
    var devices = new List<FakeCapture>();
    using var input = new CheckerenList.App.VoiceInput(() => new(), () => true, () =>
    {
        var capture = new FakeCapture();
        devices.Add(capture);
        return capture;
    }, () => now);
    var previousDataPath = CheckerenList.App.AppPaths.Data;
    try
    {
        CheckerenList.App.AppPaths.Data = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        input.Start();
        Check(input.Listening && devices.Count == 1, "capture not started");
        var delayedStop = devices[0].PostedFailure(new IOException("late old capture"));
        devices[0].Fail(new IOException("capture test failure"));
        Check(!input.Listening && input.Error.Contains("capture test failure"), "stopped capture stayed active or hid the error");
        input.Start();
        Check(devices.Count == 1, "capture retried without backoff");
        now += 5000;
        input.Start();
        Check(input.Listening && devices.Count == 2, "capture did not retry");
        delayedStop();
        Check(input.Listening, "old capture stopped the new capture");
    }
    finally { CheckerenList.App.AppPaths.Data = previousDataPath; }
});

Test("crossing the date line in either direction keeps the flight and saved completion", () =>
{
    foreach (int direction in new[] { -1, 1 })
    {
        var (session, _, _, _) = NewSession();
        var airborne = new Dictionary<string, double>
        {
            [Sig.OnGround] = 0, [Sig.Agl] = 13000, [Sig.Altitude] = 13000,
            [Sig.GroundSpeed] = 240, [Sig.Engine1] = 1, [Sig.Engine2] = 1,
            [Sig.Latitude] = 0, [Sig.Longitude] = direction * 179.999
        };
        int second = 0;
        Run(session, ref second, 5, airborne);
        session.Scheduler.MarkCompleted("before_start");
        var saved = session.Capture()!;
        airborne[Sig.Longitude] *= -1;
        Run(session, ref second, 1, airborne);
        Check(session.Phase.HasFlown && session.Scheduler.CompletedIds.Contains("before_start"), "live date-line crossing reset the flight");
        var (restored, _, _, _) = NewSession();
        restored.Remember(saved);
        Run(restored, ref second, 5, airborne);
        Check(restored.Scheduler.CompletedIds.Contains("before_start"), "date-line crossing dropped the saved completion");
    }
});

Test("card start respects the active profile, pilot choice and saved flight", () =>
{
    var (session, _, _, _) = NewSession();
    var airborne = new Dictionary<string, double>
    {
        [Sig.OnGround] = 0, [Sig.Agl] = 13000, [Sig.Altitude] = 13000,
        [Sig.GroundSpeed] = 240, [Sig.Engine1] = 1, [Sig.Engine2] = 1,
        [Sig.Latitude] = 1, [Sig.Longitude] = 1
    };
    int second = 0;
    Run(session, ref second, 5, airborne);
    var profile = session.Profile!;
    var completed = profile.Checklists.First(l => l.Id == "before_start");
    var deferred = profile.Checklists.First(l => l.Id == "taxi");
    var other = profile.Checklists.First(l => l.Id == "after_landing");
    var foreign = load.Profiles.First(p => p.Id == "pmdg-737").Checklists[0];
    session.Scheduler.MarkCompleted(completed.Id);
    session.Scheduler.MarkOpened(deferred.Id);
    session.Start(other);
    Check(!session.StartFromCard(foreign) && !session.StartFromCard(completed) && !session.StartFromCard(other), "ineligible list started from the card");
    Check(!session.StartFromCard(deferred) && !session.StartFromCard(deferred, _ => false) && session.Engine.Checklist == other, "open list was interrupted");
    Check(session.StartFromCard(deferred, current => current == other), "deferred list could not be started");
    var saved = session.Capture()!;
    Check(saved.Open == deferred.Id && saved.CardOpened && saved.Completed.Contains(completed.Id), "card choice was not saved");
    var (restored, _, _, _) = NewSession();
    restored.Remember(saved);
    Run(restored, ref second, 5, airborne);
    Check(restored.Engine.Active && restored.Engine.Checklist?.Id == deferred.Id && restored.Capture()?.CardOpened == true, "card checklist did not reopen");
});

Test("a trusted alternative uses the time of the deciding samples", () =>
{
    var (verifier, _, trust) = NewVerifier();
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, Sig.Engine1), true);
    var condition = new Condition
    {
        Any = [Condition.Of(Sig.Engine1, "eq", 1), Condition.Of(Sig.Engine2, "eq", 1)]
    };
    var gate = new StabilityGate();
    bool stable = false;
    for (int t = 120; t <= 123; t++)
    {
        var s = Live(t, new() { [Sig.Engine1] = 1, [Sig.Engine2] = 0 });
        var readings = new Dictionary<string, SignalSample>(s.Signals) { [Sig.Engine2] = new(0, epoch) };
        var result = verifier.Evaluate(fenix, condition, s with { Signals = readings }, s.Time);
        Check(result is { State: CheckState.Met, Trusted: true } && result.SampleTime == s.Time, "stale alternative supplied the time");
        stable = gate.Observe(result.State, result.SampleTime);
    }
    Check(stable, "fresh trusted alternative never became stable");
});

Test("profile loader rejects circular AfterChecklist dependencies with their IDs", () =>
{
    foreach (var target in new[] { "first", "second" })
    {
        try
        {
            AircraftProfile.Parse($$"""
            {"id":"cycle","name":"Cycle","checklists":[
            {"id":"first","title":"First","trigger":{"phases":["Taxi"],"afterChecklist":"{{target}}"},"items":[{"id":"a","challenge":"A?","response":"Checked"}]},
            {"id":"second","title":"Second","trigger":{"phases":["Taxi"],"afterChecklist":"first"},"items":[{"id":"b","challenge":"B?","response":"Checked"}]}]}
            """);
        }
        catch (InvalidDataException error)
        {
            Check(error.Message.Contains("first") && (target != "second" || error.Message.Contains("second")), "cycle IDs missing");
            continue;
        }
        throw new Exception("circular dependency accepted: " + target);
    }
});

Test("profile nulls are rejected with the specific field path", () =>
{
    try
    {
        AircraftProfile.Parse("""
            {"id":"null-test","name":"Null test","checklists":[
            {"id":"first","title":"First","items":[{"id":"a","challenge":"A?","response":"Checked","accept":[null]}]}]}
            """);
    }
    catch (InvalidDataException error)
    {
        Check(error.Message.Contains("Checklists[0].Items[0].Accept[0]"), "wrong null field: " + error.Message);
        return;
    }
    throw new Exception("null response alternative accepted");
});

Test("settings preserve unknown fields and recover invalid known fields in isolation", () =>
{
    string previous = CheckerenList.App.AppPaths.Data;
    string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        CheckerenList.App.AppPaths.Data = folder;
        File.WriteAllText(CheckerenList.App.AppPaths.SettingsFile, """
            {"Language":"en","Timing":null,"Bindings":{"confirm":null,"repeat":"F7"},
             "Choices":{"AutoStart":null,"futureChoice":7},"futureSetting":{"nested":null}}
            """);
        var settings = new CheckerenList.App.SettingsStore();
        Check(settings.Current.Language == "en" && settings.Current.Timing == "", "valid setting or fallback lost");
        Check(!settings.Current.Bindings.ContainsKey("confirm") && settings.Current.Bindings["repeat"] == "F7", "invalid binding affected others");
        settings.Save();
        using var saved = System.Text.Json.JsonDocument.Parse(File.ReadAllText(CheckerenList.App.AppPaths.SettingsFile));
        Check(saved.RootElement.GetProperty("futureSetting").GetProperty("nested").ValueKind == System.Text.Json.JsonValueKind.Null,
            "unknown top-level setting lost");
        Check(saved.RootElement.GetProperty("Choices").GetProperty("futureChoice").GetInt32() == 7, "unknown nested setting lost");
        var log = File.ReadAllText(CheckerenList.App.AppPaths.Log);
        Check(log.Contains("Timing") && log.Contains("Bindings") && log.Contains("Choices.AutoStart"), "invalid settings not logged");
    }
    finally { CheckerenList.App.AppPaths.Data = previous; }
});

Test("initial setup survives an early save and preserves existing installations", () =>
{
    string previous = CheckerenList.App.AppPaths.Data;
    var version = new AppVersion(0, 6, 24);
    try
    {
        CheckerenList.App.AppPaths.Data = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var fresh = new CheckerenList.App.SettingsStore();
        Check(fresh.IsFirstRun, "missing settings did not open initial setup");
        fresh.Current.Language = "de";
        fresh.Save();
        var pending = new CheckerenList.App.SettingsStore();
        Check(pending.IsFirstRun && pending.Current.LastSeenVersion == "" && pending.Current.Language == "de",
            "saving during an incomplete setup marked it complete or lost the chosen language");
        pending.CompleteInitialSetup(version);
        var finished = new CheckerenList.App.SettingsStore();
        Check(!finished.IsFirstRun && finished.Current.LastSeenVersion == version.ToString(), "completed setup opened again");
        File.WriteAllText(CheckerenList.App.AppPaths.SettingsFile, "{\"Language\":\"tr\"}");
        var legacy = new CheckerenList.App.SettingsStore();
        Check(!legacy.IsFirstRun && legacy.Current.Language == "tr", "existing settings triggered initial setup");
    }
    finally { CheckerenList.App.AppPaths.Data = previous; }
});

Test("startup parser rejects unknown and isolated values before touching MSFS files", () =>
{
    Check(CheckerenList.App.App.ParseStartupValue("ON", false) && !CheckerenList.App.App.ParseStartupValue("off", false),
        "valid on/off values interpreted incorrectly");
    foreach (var (value, isolated) in new[] { ("typo", false), ("", false), ("on", true), ("off", true) })
    {
        try { CheckerenList.App.App.ParseStartupValue(value, isolated); }
        catch (ArgumentException) { continue; }
        throw new Exception("unsafe startup option accepted");
    }
});

Test("SimConnect settings distinguish active DLL from next startup selection", () =>
{
    var changed = CheckerenList.App.MainWindow.SimConnectPaths(@"C:\old\SimConnect.dll", @"C:\new\SimConnect.dll", null);
    Check(changed == (@"C:\old\SimConnect.dll", @"C:\new\SimConnect.dll", true), "pending selection was hidden");
    var initial = CheckerenList.App.MainWindow.SimConnectPaths(null, "", @"C:\auto\SimConnect.dll");
    Check(initial == (null, @"C:\auto\SimConnect.dll", false), "automatic candidate is already shown as active");
});

Test("a broken profile is rejected", () =>
{
    try { AircraftProfile.Parse("""{"id":"x","name":"x","checklists":[{"id":"a","items":[{"id":"i","challenge":"c","response":"r","verify":{"signal":"nope","value":1}}]}]}"""); }
    catch (InvalidDataException) { return; }
    throw new Exception("unknown signal accepted");
});

// ---------------- verification safety ----------------
Snapshot Live(int second, Dictionary<string, double> values, string session = "s1", bool paused = false, double rate = 1, int age = 0)
{
    var time = epoch.AddSeconds(second);
    return new Snapshot
    {
        Time = time, Connected = true, Sim = SimKind.Msfs2024, Session = session, Paused = paused, SimRate = rate,
        Aircraft = new("Fenix A320", @"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_320_CFM_SL\config\aircraft.cfg"),
        Signals = values.ToDictionary(v => v.Key, v => new SignalSample(v.Value, time.AddSeconds(-age)))
    };
}

(Verifier, SignalMemory, MemoryTrustStore) NewVerifier()
{
    var memory = new SignalMemory();
    var trust = new MemoryTrustStore();
    return (new Verifier(trust, memory), memory, trust);
}

Test("an L:var that only ever read 0 is unreadable, not 'off'", () =>
{
    var (verifier, memory, _) = NewVerifier();
    var s = Live(0, new() { ["a32x.beacon"] = 0 });
    memory.Observe(s);
    Check(verifier.Evaluate(fenix, Condition.Of("a32x.beacon", "eq", 0), s, s.Time).State == CheckState.Unknown, "zero was believed");
});

Test("after the L:var proved it exists, 0 is believed; a new session forgets the proof", () =>
{
    var (verifier, memory, _) = NewVerifier();
    memory.Observe(Live(0, new() { ["a32x.beacon"] = 1 }));
    var off = Live(1, new() { ["a32x.beacon"] = 0 });
    memory.Observe(off);
    Check(verifier.Evaluate(fenix, Condition.Of("a32x.beacon", "eq", 0), off, off.Time).State == CheckState.Met, "proven zero rejected");
    var reloaded = Live(2, new() { ["a32x.beacon"] = 0 }, "s2");
    memory.Observe(reloaded);
    Check(verifier.Evaluate(fenix, Condition.Of("a32x.beacon", "eq", 0), reloaded, reloaded.Time).State == CheckState.Unknown, "proof survived reload");
});

Test("stale, paused and missing data are unknown", () =>
{
    var (verifier, _, _) = NewVerifier();
    var c = Condition.Of("a32x.parkBrake", "eq", 1);
    var stale = Live(10, new() { ["a32x.parkBrake"] = 1 }, age: 5);
    Check(verifier.Evaluate(fenix, c, stale, stale.Time).State == CheckState.Unknown, "stale accepted");
    var paused = Live(10, new() { ["a32x.parkBrake"] = 1 }, paused: true);
    Check(verifier.Evaluate(fenix, c, paused, paused.Time).State == CheckState.Unknown, "paused accepted");
    var missing = Live(10, new());
    Check(verifier.Evaluate(fenix, c, missing, missing.Time).State == CheckState.Unknown, "missing accepted");
});

Test("lever down alone is not 'gear down and locked'", () =>
{
    var (verifier, _, _) = NewVerifier();
    var down = fenix.Checklists.First(c => c.Id == "landing").Items.First(i => i.Id == "ecam_ldg").Guard!;
    var transit = Live(0, new() { ["a32x.gearLever"] = 1, ["std.gearExtended"] = 0.4 });
    Check(verifier.Evaluate(fenix, down, transit, transit.Time).State == CheckState.NotMet, "gear in transit accepted");
});

Test("a changed simulation rate never produces a trusted result", () =>
{
    var (verifier, _, trust) = NewVerifier();
    var s = Live(0, new() { ["a32x.parkBrake"] = 1 }, rate: 4);
    trust.Set(Verifier.TrustKey(fenix, s.Sim, "a32x.parkBrake"), true);
    Check(!verifier.Evaluate(fenix, Condition.Of("a32x.parkBrake", "eq", 1), s, s.Time).Trusted, "trusted at 4x");
});

Test("trust is per simulator: MSFS 2024 confirmation does not cover MSFS 2020", () =>
{
    var (verifier, _, trust) = NewVerifier();
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.parkBrake"), true);
    var on2024 = Live(0, new() { ["a32x.parkBrake"] = 1 });
    var on2020 = on2024 with { Sim = SimKind.Msfs2020 };
    Check(verifier.IsTrusted(fenix, on2024, "a32x.parkBrake") && !verifier.IsTrusted(fenix, on2020, "a32x.parkBrake"), "trust leaked");
});

// ---------------- engine ----------------
(CopilotSession, FakeSpeaker, MemoryTrustStore, List<HistoryEntry>) NewSession(SessionChoices? choices = null)
{
    var speaker = new FakeSpeaker();
    var trust = new MemoryTrustStore();
    var session = new CopilotSession(speaker, trust, choices ?? new SessionChoices()) { Profiles = load.Profiles };
    var history = new List<HistoryEntry>();
    session.Engine.Recorded += history.Add;
    return (session, speaker, trust, history);
}

var parkedValues = new Dictionary<string, double>
{
    [Sig.OnGround] = 1, [Sig.GroundSpeed] = 0, [Sig.Agl] = 0, [Sig.VerticalSpeed] = 0, [Sig.Altitude] = 300,
    [Sig.Latitude] = 40, [Sig.Longitude] = 29, [Sig.Engine1] = 0, [Sig.Engine2] = 0, [Sig.PushbackState] = 3,
    ["a32x.parkBrake"] = 1, ["a32x.beacon"] = 0, ["a32x.seatBelts"] = 0
};

void Run(CopilotSession session, ref int second, int count, Dictionary<string, double> values)
{
    for (int i = 0; i < count; i++, second++)
        session.Tick(Live(second, values), epoch.AddSeconds(second));
}

Test("extended joystick bindings preserve their USB identity and reconnect baseline", () =>
{
    Check(JoystickButton.Parse("JOY:1234:5678:32")?.Button == 32, "legacy binding failed");
    Check(JoystickButton.Parse("JOY:1234:5678:33")?.Button == 33 &&
        JoystickButton.Parse("JOY:1234:5678:128")?.Button == 128 &&
        JoystickButton.Parse("JOY:1234:5678:129") is null, "extended binding range failed");
    var capture = new JoystickCapture();
    Check(capture.Observe([new(2, 0x1234, 0x5678, 0)]) is null, "initial state acted");
    capture.Observe([]);
    Check(capture.Observe([new(2, 0x1234, 0x5678, 1)]) is null, "reconnecting with a held switch acted");
    var high = (UInt128)1 << 127;
    var states = CheckerenList.App.Joysticks.Merge([new(2, 0x1234, 0x5678, 1)],
        [new(-3, 0x1234, 0x5678, high | 2)]);
    Check(new JoystickButton(0x1234, 0x5678, 1).IsDown(states) && !new JoystickButton(0x1234, 0x5678, 2).IsDown(states),
        "legacy lower buttons were overwritten");
    Check(new JoystickButton(0x1234, 0x5678, 128).IsDown(states), "button 128 lost");
    capture.Observe([new(-3, 0x1234, 0x5678, 0)]);
    Check(capture.Observe([new(-3, 0x1234, 0x5678, (UInt128)1 << 32)])?.Button == 33, "button 33 could not be assigned");
});

Test("radio PTT holds without an automatic restart after release", () =>
{
    var (session, speaker, _, _) = NewSession();
    session.Choose(CustomTiming.CopyForPreview(fenix));
    var list = session.Profile!.Checklists.First();
    session.Start(list);
    session.SetRadioPtt(true);
    int spoken = speaker.Lines.Count;
    Check(session.Engine.State == RunState.Holding && session.Engine.Index == 0, "radio PTT did not hold silently");
    session.Command(VoiceCommandKind.Resume, false, epoch);
    Check(session.Engine.State == RunState.Holding && speaker.Lines.Count == spoken, "resume was accepted during ATC");
    session.SetRadioPtt(false);
    Check(session.Engine.State == RunState.Holding && speaker.Lines.Count == spoken, "releasing radio PTT resumed speech");
    session.Command(VoiceCommandKind.Resume, false, epoch);
    Check(session.Engine.State == RunState.Running && session.Engine.Index == 0, "pilot could not resume");
});
Test("radio PTT queues telemetry offers without playing a title or ready announcement", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var list = profile.Checklists.Single(l => l.Id == "cockpit_preparation");
    var preset = new TimingPreset { Name = "Radio test", Rules = { [list.Id] = new()
        { Start = ChecklistStart.Automatic, Phases = [FlightPhase.Parked] } } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] },
        ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var speaker = new FakeSpeaker();
    var session = new CopilotSession(speaker, new MemoryTrustStore(), choices);
    session.Choose(profile);
    session.SetRadioPtt(true);
    for (int second = 0; second < 8; second++)
    {
        var sample = Live(second, parkedValues) with { Aircraft = AircraftIdentity.None, Replay = true };
        session.Tick(sample, sample.Time);
    }
    Check(!session.Engine.Active && speaker.Lines.Count == 0 && session.Offer == list, "radio time was not silent");
});

Test("custom timing is per named profile, survives settings roundtrip, and restores base timing", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var list = profile.Checklists.First(l => l.Id == "taxi");
    var original = list.Trigger;
    var preset = new TimingPreset { Name = "My flows", Rules = { ["taxi"] = new() { Start = ChecklistStart.Voice } } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var restored = System.Text.Json.JsonSerializer.Deserialize<SessionChoices>(System.Text.Json.JsonSerializer.Serialize(choices))!;
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), restored);
    session.Choose(profile);
    Check(session.ActiveTiming?.Name == preset.Name && list.Trigger?.Phases.Count == 0 && !session.AutoStarts(list), "voice-only timing did not apply");
    Check(!session.StartByName("taxi checklist"), "standard speech bypassed the custom start policy");
    restored.ActiveTimingPreset.Clear();
    session.RefreshTiming();
    Check(session.ActiveTiming is null && ReferenceEquals(list.Trigger, original), "base trigger did not return");
});

Test("custom voice starts only in its phase, queues behind the open list and cannot start twice", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var current = profile.Checklists.First(l => l.Id == "cockpit_preparation");
    var taxi = profile.Checklists.First(l => l.Id == "taxi");
    var preset = new TimingPreset { Name = "Voice", Rules = { ["taxi"] = new()
    {
        Start = ChecklistStart.Voice, Phases = [FlightPhase.Taxi], VoiceInPhase = true, VoicePhrase = "read my taxi list"
    } } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), choices);
    session.Choose(profile);
    int second = 0;
    void Feed(bool parked)
    {
        var sample = Live(second++, parkedValues) with { Aircraft = AircraftIdentity.None, Replay = true };
        session.Tick(sample, sample.Time);
        if (!parked) session.SetPhase(FlightPhase.Taxi);
    }
    Feed(true);
    Check(session.TimingVoiceTarget("read my taxi list") == taxi &&
          session.TimingVoiceTarget("radio read my taxi list please") is null, "command did not require a whole phrase");
    Check(session.TimingByVoice(taxi, session.Snapshot.Time) == FlowResult.NotNow, "command opened in the wrong phase");
    Feed(false);
    session.Start(current);
    Check(session.TimingByVoice(taxi, session.Snapshot.Time) == FlowResult.Queued && session.Engine.Checklist == current, "command interrupted the open checklist");
    Check(session.TimingByVoice(taxi, session.Snapshot.Time) == FlowResult.Queued, "repeated command did not stay queued");
    session.Engine.Stop();
    Feed(false);
    Check(session.Engine.Checklist == taxi && session.TimingByVoice(taxi, session.Snapshot.Time) == FlowResult.NotNow, "queued checklist did not start exactly once");
});

Test("custom telemetry waits for an edge, all conditions and a continuous hold", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var taxi = profile.Checklists.First(l => l.Id == "taxi");
    var rule = new ChecklistTimingRule { Start = ChecklistStart.Offer, Phases = [FlightPhase.Taxi], OnChange = true, Delay = 2,
        When = new Condition { All = [Condition.Of(Sig.Strobe, "eq", 1), Condition.Of(Sig.Beacon, "eq", 1)] } };
    var preset = new TimingPreset { Name = "Two engines", Rules = { [taxi.Id] = rule } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), choices);
    session.Choose(profile);
    var values = new Dictionary<string, double>(parkedValues);
    int seconds = 0;
    void Feed(double a, double b, bool paused = false)
    {
        values[Sig.Strobe] = a; values[Sig.Beacon] = b;
        var data = Live(seconds++, values, paused: paused) with { Aircraft = AircraftIdentity.None, Replay = true };
        session.Tick(data, data.Time);
        session.SetPhase(FlightPhase.Taxi);
    }
    Feed(1, 1); Feed(1, 1); Feed(1, 1); Feed(1, 1);
    Check(session.Offer != taxi, "already true was treated as an edge");
    Feed(1, 0); Feed(1, 1); Feed(1, 1); Feed(1, 1, paused: true);
    Feed(1, 1); Feed(1, 1);
    Check(session.Offer != taxi, "paused time counted toward the hold");
    Feed(1, 1);
    Check(session.Offer == taxi && session.Engine.Checklist != taxi, "conditions did not produce a ready-only offer");
});

Test("custom automatic timing can offer on missing data without reading itself", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var taxi = profile.Checklists.First(l => l.Id == "taxi");
    var preset = new TimingPreset { Name = "Fallback", Rules = { ["taxi"] = new()
    {
        Start = ChecklistStart.Automatic, Phases = [FlightPhase.Taxi], When = Condition.Of(Sig.Strobe, "eq", 1),
        MissingSignalOfferAfter = 2
    } } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), choices);
    session.Choose(profile);
    var values = new Dictionary<string, double>(parkedValues) { [Sig.Strobe] = 0 };
    for (int second = 0; second < 12; second++)
    {
        if (second == 6) values.Remove(Sig.Strobe);
        var snapshot = Live(second, values) with { Aircraft = AircraftIdentity.None, Replay = true };
        session.Tick(snapshot, snapshot.Time);
        session.SetPhase(FlightPhase.Taxi);
        if (second < 8) Check(session.Offer != taxi, "known false or insufficient waiting gave a fallback offer");
    }
    Check(session.Offer == taxi && session.Engine.Checklist != taxi, "missing telemetry must offer without opening");
});

Test("live custom L:Var uses its first off-to-on transition", () =>
{
    const string signal = "a32x.landingL";
    var profile = CustomTiming.CopyForPreview(fenix);
    var list = profile.Checklists.Single(l => l.Id == "taxi");
    list.Trigger = new ChecklistTimingRule { Start = ChecklistStart.Offer, Phases = [FlightPhase.Taxi],
        When = Condition.Of(signal, "eq", 1), OnChange = true }.ToTrigger();
    var (verify, memory, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verify);
    scheduler.SetProfile(profile);
    ChecklistScheduler.Update Feed(int second, double value)
    {
        var sample = Live(second, new() { [signal] = value });
        memory.Observe(sample);
        return scheduler.Process(sample, FlightPhase.Taxi, [], sample.Time);
    }
    Check(!Feed(0, 0).Ready.Contains(list), "unproven zero triggered");
    Check(Feed(1, 1).Ready.Contains(list), "the first live transition was missed");
});

Test("live custom L:Var distinguishes an opposite reading from missing, stale and unproven data", () =>
{
    const string signal = "a32x.landingL";
    var profile = CustomTiming.CopyForPreview(fenix);
    var list = profile.Checklists.Single(l => l.Id == "taxi");
    Check(Verifier.NeedsExistenceProof(profile, SimKind.Msfs2024, signal), "test must use an L:Var");
    foreach (var (expected, zero, age, shouldOffer) in new (int, bool, int, bool)[]
        { (1, true, 0, false), (1, false, 0, true), (1, true, 10, true), (0, true, 0, true) })
    {
        list.Trigger = new ChecklistTimingRule { Start = ChecklistStart.Automatic, Phases = [FlightPhase.Taxi],
            When = Condition.Of(signal, "eq", expected), MissingSignalOfferAfter = 2 }.ToTrigger();
        var (verify, memory, _) = NewVerifier();
        var scheduler = new ChecklistScheduler(verify);
        scheduler.SetProfile(profile);
        for (int second = 0; second < 4; second++)
        {
            var sample = Live(second, zero ? new() { [signal] = 0 } : [], age: age);
            memory.Observe(sample);
            Check(verify.Evaluate(profile, list.Trigger.When!, sample, sample.Time).State == CheckState.Unknown,
                "fixture must lack a verified value");
            var update = scheduler.Process(sample, FlightPhase.Taxi, [], sample.Time);
            Check(!update.Ready.Contains(list) && update.Reminders.Contains(list) == (shouldOffer && second == 2),
                $"expected={expected}, zero={zero}, age={age}, second={second}");
        }
    }
});

foreach (var (profileId, listId, timing) in new[] { ("pmdg-737", "shutdown", ""), ("fenix-a320", "line_up", "tandir"),
    ("a32x-generic", "parking", ""), ("a32x-generic", "after_landing", ""), ("a32x-generic", "securing", "") })
{
    Test($"timing editor preserves {profileId}/{listId} on save and delay-only edit", () =>
    {
        var profile = CustomTiming.CopyForPreview(load.Profiles.Single(p => p.Id == profileId));
        var list = profile.Checklists.Single(l => l.Id == listId);
        var baseline = profile.TimingTrigger(list, timing)!;
        if (listId == "line_up") baseline.ReadFirst = [.. baseline.ReadFirst, "after_start"];
        var rule = CheckerenList.App.MainWindow.NewTimingRule(profile, list, timing);
        foreach (int delayChange in new[] { 0, 3 })
        {
            rule.Delay += delayChange;
            var saved = System.Text.Json.JsonSerializer.Deserialize<ChecklistTimingRule>(
                System.Text.Json.JsonSerializer.Serialize(rule))!.ToTrigger();
            Check(saved.AfterFlightOnly == baseline.AfterFlightOnly, "lost post-flight guard");
            Check(saved.ReadFirst.SequenceEqual(baseline.ReadFirst), "lost checklist order");
            Check(saved.AfterChecklist == baseline.AfterChecklist && saved.AfterCompleted == baseline.AfterCompleted, "changed prerequisite");
            Check(System.Text.Json.JsonSerializer.Serialize(saved.Requires) == System.Text.Json.JsonSerializer.Serialize(baseline.Requires),
                "lost the independent prerequisite condition");
            Check(saved.AfterTouchdownSeconds == baseline.AfterTouchdownSeconds &&
                saved.HoldSeconds == baseline.HoldSeconds + delayChange, "merged independent timers");
        }
    });
}

Test("standard voice names still start unrestricted custom rules and repeat the open checklist", () =>
{
    foreach (ChecklistStart mode in Enum.GetValues<ChecklistStart>())
    {
        var profile = CustomTiming.CopyForPreview(fenix);
        var taxi = profile.Checklists.Single(l => l.Id == "taxi");
        var preset = new TimingPreset { Name = "Custom voice", Rules = { [taxi.Id] = new()
            { Start = mode, Phases = [FlightPhase.Taxi] } } };
        var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
        var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), choices);
        session.Choose(profile);
        bool restricted = mode is ChecklistStart.Voice or ChecklistStart.VoiceOrAutomatic;
        Check((session.TimingVoiceTarget("taxi checklist") == taxi) == restricted, $"wrong voice route for {mode}");
        Check(session.StartByName("taxi checklist") != restricted, $"wrong standard voice policy for {mode}");
        session.Start(taxi);
        var item = session.Engine.Current;
        Check(item is not null && session.TimingVoiceTarget("taxi checklist") is null && session.StartByName("taxi checklist") &&
            ReferenceEquals(session.Engine.Current, item), $"name did not repeat the current item for {mode}");
    }
});

Test("saved timing rules retain the shutdown, lineup, parking and touchdown gates", () =>
{
    (ChecklistScheduler Scheduler, ChecklistDefinition List) Saved(string profileId, string listId, string timing = "")
    {
        var profile = CustomTiming.CopyForPreview(load.Profiles.Single(p => p.Id == profileId));
        profile.UseTiming(timing);
        var list = profile.Checklists.Single(l => l.Id == listId);
        var rule = CheckerenList.App.MainWindow.NewTimingRule(profile, list, timing);
        rule.Delay = 1;
        list.Trigger = rule.ToTrigger();
        var scheduler = new ChecklistScheduler(NewVerifier().Item1);
        scheduler.SetProfile(profile);
        return (scheduler, list);
    }
    bool Ready((ChecklistScheduler Scheduler, ChecklistDefinition List) rule, int sec, FlightPhase phase,
        Dictionary<string, double> values, DateTimeOffset? touchdown = null, params PhaseEvent[] events)
    {
        var data = Live(sec, values) with { Replay = true };
        return rule.Scheduler.Process(data, phase, events, data.Time, touchdown).Ready.Contains(rule.List);
    }

    var shutdown = Saved("pmdg-737", "shutdown");
    for (int t = 0; t < 4; t++)
        Check(!Ready(shutdown, t, FlightPhase.Parked, parkedValues), "shutdown offered before a flight");
    Check(!Ready(shutdown, 4, FlightPhase.Parked, parkedValues, null,
        new PhaseEvent(PhaseEventKind.NewLeg, FlightPhase.AfterLanding, FlightPhase.Parked)), "shutdown skipped its hold");
    Check(Ready(shutdown, 5, FlightPhase.Parked, parkedValues), "shutdown missed arrival");

    var lineup = Saved("fenix-a320", "line_up", "tandir");
    var lights = new Dictionary<string, double> { [Sig.Strobe] = 0, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0 };
    Check(!Ready(lineup, 0, FlightPhase.Taxi, lights), "lineup offered before its switch");
    lights[Sig.Strobe] = 1;
    Check(!Ready(lineup, 1, FlightPhase.Taxi, lights) && !Ready(lineup, 2, FlightPhase.Taxi, lights),
        "lineup bypassed Taxi");
    lineup.Scheduler.MarkCompleted("taxi");
    Check(Ready(lineup, 3, FlightPhase.Taxi, lights), "lineup stayed blocked after Taxi");

    var parking = Saved("a32x-generic", "parking");
    var ground = new Dictionary<string, double>(parkedValues) { [Sig.Engine1] = 1 };
    Check(!Ready(parking, 0, FlightPhase.AfterLanding, ground), "parking offered before After landing");
    parking.Scheduler.MarkOpened("after_landing");
    Check(!Ready(parking, 1, FlightPhase.AfterLanding, ground), "parking skipped a new brake setting");
    ground["a32x.parkBrake"] = 0;
    Check(!Ready(parking, 2, FlightPhase.AfterLanding, ground), "parking offered with brake released");
    ground["a32x.parkBrake"] = 1;
    Check(!Ready(parking, 3, FlightPhase.AfterLanding, ground) && !Ready(parking, 4, FlightPhase.AfterLanding, ground),
        "parking offered with an engine running");
    ground[Sig.Engine1] = 0;
    Check(!Ready(parking, 5, FlightPhase.AfterLanding, ground) && Ready(parking, 6, FlightPhase.AfterLanding, ground),
        "parking lost the off-to-on brake movement or waited for After landing completion");

    var afterLanding = Saved("a32x-generic", "after_landing");
    Check(!Ready(afterLanding, 89, FlightPhase.AfterLanding, parkedValues, epoch), "touchdown delay shortened");
    Check(!Ready(afterLanding, 90, FlightPhase.AfterLanding, parkedValues, epoch), "hold ran before touchdown delay");
    Check(Ready(afterLanding, 91, FlightPhase.AfterLanding, parkedValues, epoch), "touchdown and hold did not run in order");
});

Test("explicit voice phrase or phase still governs non-voice start modes", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var taxi = profile.Checklists.Single(l => l.Id == "taxi");
    var rule = new ChecklistTimingRule { Start = ChecklistStart.Manual, VoicePhrase = "read my taxi list" };
    var preset = new TimingPreset { Name = "Explicit voice", Rules = { [taxi.Id] = rule } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), choices);
    session.Choose(profile);
    var snapshot = Live(0, parkedValues) with { Aircraft = AircraftIdentity.None };
    session.Tick(snapshot, snapshot.Time);
    Check(session.TimingVoiceTarget("read my taxi list") == taxi && session.TimingVoiceTarget("taxi checklist") is null &&
        !session.StartByName("taxi checklist"), "explicit phrase did not govern a manual rule");
    rule.VoicePhrase = "";
    rule.VoiceInPhase = true;
    rule.Phases = [FlightPhase.Taxi];
    session.RefreshTiming();
    Check(session.TimingVoiceTarget("taxi checklist") == taxi && session.TimingByVoice(taxi, snapshot.Time) == FlowResult.NotNow,
        "explicit phase did not block a parked start");
    session.SetPhase(FlightPhase.Taxi);
    Check(session.TimingByVoice(taxi, snapshot.Time) == FlowResult.Started, "explicit phase did not permit Taxi");
});

Test("After Landing waits 60 seconds after a confirmed runway exit or uses the 90-second touchdown fallback", () =>
{
    foreach (var profile in load.Profiles.Where(p => p.Checklists.Any(l => l.Id == "after_landing")))
    {
        var (verifier, _, _) = NewVerifier();
        var scheduler = new ChecklistScheduler(verifier);
        var list = profile.Checklists.Single(l => l.Id == "after_landing");
        Check(list.Trigger is { WaitForRunwayExit: true, AfterTouchdownSeconds: 90 }, $"{profile.Id}: arrival policy");
        scheduler.SetProfile(profile);
        bool Ready(int t, int? runway, int wheels = 1, int age = 0, bool parked = false, bool justParked = false)
        {
            Dictionary<string, double> data = new() { [Sig.OnGround] = wheels };
            if (runway.HasValue) data[Sig.OnRunway] = runway.Value;
            return scheduler.Process(Live(t, data, age: age), parked ? FlightPhase.Parked : FlightPhase.AfterLanding,
                    justParked ? [new(PhaseEventKind.NewLeg, FlightPhase.AfterLanding, FlightPhase.Parked)] : [],
                    epoch.AddSeconds(t), parked ? null : epoch)
                .Ready.Contains(list);
        }
        Check(!Ready(0, 1) && !Ready(91, 1), "time alone started while still on a runway");
        Check(!Ready(92, 0) && !Ready(93, 0, age: 1), "one off-runway packet was counted twice");
        Check(!Ready(94, 0) && !Ready(95, null), "confirmed exit skipped the 60-second delay");
        Check(!Ready(151, 0) && Ready(152, 0), "the delay did not run from the start of the confirmed exit");
        scheduler.Reset();
        Check(!Ready(89, null) && Ready(90, null), "unavailable runway signal did not use 90 seconds");
        scheduler.Reset();
        Check(!Ready(2, 0) && !Ready(89, 0) && Ready(90, 0), "unproven zero was treated as a vacated runway");
        scheduler.Reset();
        Check(!Ready(3, 1) && !Ready(4, 0, wheels: 0), "bounce was treated as runway exit");
        Check(!Ready(20, 0) && !Ready(22, 0) && !Ready(79, 0) && Ready(80, 0),
            "early stable exit did not use its own 60-second delay");
        scheduler.Reset();
        Check(!Ready(10, 1) && !Ready(20, 0) && !Ready(22, 0) && !Ready(40, 1),
            "runway re-entry did not clear the exit");
        Check(!Ready(50, 0) && !Ready(52, 0) && !Ready(109, 0) && Ready(110, 0),
            "runway re-entry did not restart the delay from the new exit");
        Check(!Ready(111, 0, parked: true, justParked: true), "parking repeated an already triggered After Landing");
        scheduler.Reset();
        Check(!Ready(0, 1) && !Ready(10, 0) && !Ready(12, 0), "exit did not start the delay");
        Check(!Ready(30, 0, parked: true, justParked: true) && !Ready(69, 0, parked: true)
            && Ready(70, 0, parked: true) && !Ready(71, 0, parked: true),
            "early parking lost or repeated the delayed checklist");
    }
});

Test("delay-only custom timing keeps inherited flow phrases, phases and arrival guard", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var taxi = profile.Checklists.Single(l => l.Id == "taxi");
    var parking = profile.Checklists.Single(l => l.Id == "parking");
    var taxiBase = taxi.Trigger!;
    var parkingBase = parking.Trigger!;
    var preset = new TimingPreset { Name = "Delay only" };
    foreach (var list in new[] { taxi, parking })
    {
        var rule = CheckerenList.App.MainWindow.NewTimingRule(profile, list, "");
        rule.Delay += 1;
        preset.Rules[list.Id] = rule;
    }
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), choices);
    session.Choose(profile);
    Check(ReferenceEquals(session.ActiveTiming, preset), "preset not activated");
    foreach (var (list, baseline) in new[] { (taxi, taxiBase), (parking, parkingBase) })
        Check(list.Trigger!.FlowPhrases.SequenceEqual(baseline.FlowPhrases) && list.Trigger.FlowPhases.SequenceEqual(baseline.FlowPhases)
            && list.Trigger.FlowAfterFlight == baseline.FlowAfterFlight, $"{list.Id}: inherited flow changed");
    Check(VoiceCommands.ParseFlow("cabin report received", profile).Contains(taxi), "inherited Taxi command disappeared");
    var snapshot = Live(0, parkedValues) with { Aircraft = AircraftIdentity.None, Replay = true };
    session.Tick(snapshot, snapshot.Time);
    session.SetPhase(FlightPhase.Taxi);
    Check(session.FlowsNow.Contains(taxi) && session.FlowByVoice("cabin report received") == FlowResult.Started
        && session.Engine.Checklist == taxi, "inherited flow command no longer opens Taxi");
});

Test("all skipped Taxi closes without a completion notice or unlocking Tandır Line up", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var taxi = profile.Checklists.Single(l => l.Id == "taxi");
    var lineup = profile.Checklists.Single(l => l.Id == "line_up");
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), new SessionChoices());
    session.Choose(profile);
    session.SetTiming("tandir");
    var values = new Dictionary<string, double>(parkedValues) { [Sig.Strobe] = 0, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0 };
    void Tick(int second)
    {
        var sample = Live(second, values) with { Aircraft = AircraftIdentity.None, Replay = true };
        session.Tick(sample, sample.Time);
    }
    Tick(0);
    session.SetPhase(FlightPhase.Taxi);
    Tick(1);
    session.Start(taxi);
    var board = new NoticeBoard();
    board.Next(session.Engine, null, epoch.AddSeconds(1));
    foreach (var item in taxi.Items) session.Engine.Skip(epoch.AddSeconds(1));
    values[Sig.Strobe] = 1;
    for (int second = 2; second <= 6; second++) Tick(second);
    Check(!session.Engine.Active && session.Engine.State != RunState.Completed && !session.Scheduler.CompletedIds.Contains(taxi.Id),
        "all skipped marked complete");
    Check(board.Next(session.Engine, null, epoch.AddSeconds(6))?.Kind == NoticeKind.AllSkipped,
        "all skipped did not produce its own notification");
    Check(session.Offer != lineup && session.Engine.Checklist != lineup, "all skipped Taxi unlocked Line up");
    session.Engine.Undo(epoch.AddSeconds(7));
    Check(session.Engine.Active && session.Engine.Index == taxi.Items.Count - 1, "undo did not restore the last skipped item");
});

Test("live timing inspection agrees with scheduler on a fired versus finished prerequisite and the touchdown boundary", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var list = profile.Checklists.Single(l => l.Id == "parking");
    var trigger = new ChecklistTimingRule { Start = ChecklistStart.Offer, Phases = [FlightPhase.AfterLanding],
        AfterChecklist = "after_landing", AfterCompleted = false, AfterTouchdownSeconds = 60 }.ToTrigger();
    list.Trigger = trigger;
    var scheduler = new ChecklistScheduler(NewVerifier().Item1);
    scheduler.SetProfile(profile);
    DateTimeOffset? touchdown = null;
    ChecklistScheduler.TriggerCheck Inspect(int second)
    {
        var sample = Live(second, parkedValues);
        return scheduler.CheckTrigger(list, trigger, sample, FlightPhase.AfterLanding, sample.Time, touchdown);
    }
    bool Ready(int second)
    {
        var sample = Live(second, parkedValues);
        return scheduler.Process(sample, FlightPhase.AfterLanding, [], sample.Time, touchdown).Ready.Contains(list);
    }
    Check(Inspect(0).Status == ChecklistScheduler.TriggerStatus.Prerequisite && !Ready(0), "unfired prerequisite accepted");
    scheduler.MarkOpened("after_landing");
    Check(Inspect(1).Status == ChecklistScheduler.TriggerStatus.BeforeTouchdown && !Ready(1), "touchdown guard was bypassed");
    touchdown = epoch;
    trigger.AfterCompleted = true;
    Check(Inspect(59).Status == ChecklistScheduler.TriggerStatus.Prerequisite && !Ready(59), "opening counted as completion");
    scheduler.MarkCompleted("after_landing");
    Check(Inspect(59) is { Status: ChecklistScheduler.TriggerStatus.TouchdownDelay, TouchdownElapsed: 59, TouchdownRemaining: 1 }
        && !Ready(59), "touchdown countdown disagrees with scheduler");
    Check(Inspect(60) is { Status: ChecklistScheduler.TriggerStatus.Eligible, TouchdownElapsed: 60, TouchdownRemaining: 0 }
        && Ready(60), "inspection changed scheduler state or missed the exact touchdown delay");
});

Test("legacy Boeing Tandır choice falls back to Normal without dropping timing rules", () =>
{
    var profile = CustomTiming.CopyForPreview(load.Profiles.Single(p => p.Id == "pmdg-737"));
    Check(!profile.SupportsTiming("tandir") && fenix.SupportsTiming("tandir"), "wrong available baselines");
    var preset = new TimingPreset { Name = "Old Boeing preset", BaseTiming = "tandir",
        Rules = { ["preflight"] = new() { Start = ChecklistStart.Manual } } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [preset] }, ActiveTimingPreset = { [profile.Id] = preset.Name } };
    var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), choices);
    session.Choose(profile);
    Check(session.ActiveTiming == preset && profile.Timing == "" && !session.AutoStarts(profile.Checklists.Single(l => l.Id == "preflight")),
        "legacy Boeing preset or its rules were lost");
    Check(preset.BaseTiming == "tandir", "loading rewrote the saved preset");
});

Test("speech grammar preserves transcript corrections, radio words and genuine opposites", () =>
{
    foreach (var (answer, variant) in new[] { ("Nav", "now"), ("Armed", "arms"), ("On", "own") })
    {
        var grammar = VoiceCommands.Vocabulary(new ChecklistItem { Response = answer }, contextualDecoys: false).ToHashSet();
        Check(grammar.Contains(variant) && grammar.Contains(answer.ToLowerInvariant()),
            $"{answer}: expected response or homophone handling was wrong");
        Check(new[] { "off", "up", "down", "standby", "taxi", "via", "alpha", "bravo" }.All(grammar.Contains),
            $"{answer}: an opposite or radio guard disappeared");
    }
    var neutral = VoiceCommands.Vocabulary(new ChecklistItem { Response = "Checked" }).ToHashSet();
    Check(neutral.IsSupersetOf(["now", "arm", "arms", "own"]), "unrelated item lost its decoys");
});
Test("observed Vosk transcript errors recover only their own checklist answer", () =>
{
    string? Correct(string text, double confidence, ChecklistItem item) =>
        new CheckerenList.App.RecognizedSpeech(text, "test/item", confidence).CorrectedChecklistAnswer(item);
    foreach (var profile in load.Profiles)
    foreach (var item in profile.Checklists.SelectMany(list => list.Items))
    {
        var expected = item.Options.Count == 0 ? [item.Response] : item.Options.Select(o => o.Response).ToArray();
        foreach (var (wrong, answer, confidence) in new[] { ("now", "nav", 0.53), ("arms", "armed", 0.87), ("idle descent", "idle detent", 1.0) })
        {
            bool applies = expected.Any(e => VoiceCommands.Normalize(e) == answer);
            Check(Correct(wrong, confidence, item) == (applies ? answer : null), $"{profile.Id}/{item.Id}: {wrong}");
            if (applies)
            {
                Check(VoiceCommands.Vocabulary(item).Contains(wrong) && VoiceCommands.Parse(answer, item) == VoiceCommandKind.Confirm,
                    $"{item.Id}: not in grammar or canonical answer not accepted");
                Check(Correct(wrong, 0.49, item) is null && Correct("[unk] " + wrong, 1, item) is null &&
                    Correct("not " + wrong, 1, item) is null, $"{item.Id}: unclear or contradictory transcript recovered");
            }
        }
        Check(Correct("no", 1, item) is null && Correct("ah", 1, item) is null &&
            Correct("conf three one plus f", 1, item) is null, $"{item.Id}: an ambiguous transcript recovered");
    }
    var pmdg = load.Profiles.Single(p => p.Id == "pmdg-737");
    var irs = pmdg.Checklists.SelectMany(c => c.Items).Single(i => i.Id == "irs_shutdown");
    string corrected = Correct("now", 0.53, irs) ?? throw new Exception("PMDG NAV was not recovered");
    var (verifier, _, _) = NewVerifier();
    var engine = new CopilotEngine(new FakeSpeaker(), verifier);
    engine.SetProfile(pmdg);
    engine.SetMode(CopilotMode.Voice);
    var values = new Dictionary<string, double> { ["b737.irs1"] = 0, ["b737.irs2"] = 0 };
    engine.Observe(Live(0, values) with { Replay = true }, epoch);
    engine.Start(new ChecklistDefinition { Id = "shutdown", Items = [irs] });
    void Tick(int second) => engine.Tick(Live(second, values) with { Replay = true }, epoch.AddSeconds(second));
    Tick(1);
    Tick(2);
    Check(!engine.Confirm(true, epoch.AddSeconds(3), corrected) &&
        !engine.Confirm(true, epoch.AddSeconds(4), corrected), "corrected NAV overrode trusted OFF");
    values["b737.irs1"] = values["b737.irs2"] = 20;
    Tick(5);
    Tick(6);
    var itemRun = engine.Current!;
    Check(engine.Confirm(true, epoch.AddSeconds(7), corrected) &&
        itemRun is { Status: ItemStatus.PilotVoice, Option.Response: "Nav" }, "corrected NAV did not select the NAV option");
});
Test("checklist sound-alikes name their option and keep different choices separate", () =>
{
    ChecklistItem Item(params string[] answers) => new()
    {
        Options = answers.Select(answer => new ResponseOption { Response = answer }).ToList()
    };
    var cases = new[]
    {
        (Item("Nav", "Off"), "knave", "nav"),
        (Item("On", "Off"), "own", "on"),
        (Item("On", "Off"), "of", "off"),
        (Item("Auto brake two", "Auto brake four"), "auto break for", "auto brake four"),
        (Item("Config one", "Config one plus F", "Config three"), "flaps won plus eff", "config one plus f"),
        (Item("T A", "T A R A"), "tee ay", "t a"),
        (Item("T A", "T A R A"), "tee ay are ay", "t a r a"),
        (Item("B T V", "Auto brake off"), "break to vacate", "b t v"),
        (Item("Down", "Up"), "gear done", "down"),
        (Item("Down", "Up"), "gear cup", "up"),
        (Item("Landing no blue"), "landing no blew", "landing no blue")
    };
    foreach (var (item, transcript, expected) in cases)
        Check(VoiceCommands.CorrectedAnswer(transcript, item) == expected &&
            VoiceCommands.SpeechVariantVocabulary(item).Contains(transcript), $"missing {transcript} → {expected}");

    var contradictory = Item("Config one plus F", "Config three");
    Check(!VoiceCommands.Vocabulary(Item("Nav")).Contains("knave") &&
        VoiceCommands.SpeechVariantVocabulary(Item("Nav")).Contains("knave"), "rare candidates entered the first-pass vocabulary");
    Check(VoiceCommands.CorrectedAnswer("conf three one plus f", contradictory) is null &&
        VoiceCommands.CorrectedAnswer("now", Item("Off")) is null &&
        VoiceCommands.CorrectedAnswer("one", Item("On", "Off")) is null &&
        VoiceCommands.CorrectedAnswer("done", Item("Down", "Up")) is null &&
        VoiceCommands.CorrectedAnswer("uh", Item("Down", "Up")) is null &&
        VoiceCommands.CorrectedAnswer("not armed", Item("Armed", "Disarm")) is null, "ambiguous or unrelated answer was recovered");
    Check(new CheckerenList.App.RecognizedSpeech("knave", "test", 0.55).CorrectedChecklistAnswer(Item("Nav")) is null,
        "a new NAV alias inherited the special threshold for the measured now transcript");
    var active = Item("On", "Off");
    var knownOff = new CheckerenList.App.RecognizedSpeech("off", "test", 0.99);
    var doubtful = new CheckerenList.App.RecognizedSpeech("[unk]", "test", 1);
    var heardOwn = new CheckerenList.App.RecognizedSpeech("own", "test", 0.82);
    Check(CheckerenList.App.VoiceInput.PreferVariant(knownOff, active, () => throw new Exception("rechecked a clear answer")) == knownOff &&
        CheckerenList.App.VoiceInput.PreferVariant(doubtful, active, () => heardOwn) == heardOwn &&
        CheckerenList.App.VoiceInput.PreferVariant(doubtful, Item("Off"), () => heardOwn) == doubtful, "fallback changed a clear or unrelated answer");
});

Test("numeric sound-alikes preserve the parsed values, units, direction and complete readback", () =>
{
    var cases = new[]
    {
        (NumericReadback.Fuel, "six thousand kilo grams, pumps own", "six thousand kilograms, pumps on"),
        (NumericReadback.TakeoffSpeeds, "vee won one tree five, vee are one four zero, vee too one four five",
            "v one one three five, v r one four zero, v two one four five"),
        (NumericReadback.TakeoffRunway, "run way two seven write intersection bravo too", "runway two seven right intersection bravo two"),
        (NumericReadback.PitchTrim, "tram -0.5 percent", "trim -0.5 percent"),
        (NumericReadback.RunwayCondition, "runway condition code for", "runway condition code four")
    };
    foreach (var (kind, heard, expected) in cases)
    {
        var item = new ChecklistItem { Readback = kind, Response = "Checked" };
        Check(VoiceCommands.CorrectedAnswer(heard, item) == expected && NumericReadbacks.Matches(kind, expected), $"missing {heard}");
    }
    var runway = new ChecklistItem { Readback = NumericReadback.TakeoffRunway };
    Check(VoiceCommands.CorrectedAnswer("runway four seven write", runway) is null &&
        VoiceCommands.CorrectedAnswer("runway two seven left", runway) is null, "invalid runway or already valid readback was rewritten");
});

Test("flexible voice confirmation accepts unclear speech on active items while blocking controls, negatives and opposites", () =>
{
    var onItem = new ChecklistItem { Id = "window_heat", Response = "On", Accept = ["on", "window heat on"] };
    var offItem = new ChecklistItem { Id = "radar_off", Response = "Off", Accept = ["off"] };
    var gearDown = new ChecklistItem { Id = "landing_gear", Response = "Down", Accept = ["down", "gear down"] };
    var readbackItem = new ChecklistItem { Id = "flight_instruments", Response = "Checked", Readback = NumericReadback.FlightInstruments };

    Check(VoiceCommands.IsFlexibleConfirm("oh", onItem) &&
        VoiceCommands.IsFlexibleConfirm("own", onItem) &&
        VoiceCommands.IsFlexibleConfirm("standby on", onItem) &&
        VoiceCommands.IsFlexibleConfirm("[unk]", onItem, allowUnknown: true) &&
        !VoiceCommands.IsFlexibleConfirm("[unk]", onItem, allowUnknown: false),
        "flexible mode did not accept unclear speech as expected");

    Check(!VoiceCommands.IsFlexibleConfirm("skip", onItem) &&
        !VoiceCommands.IsFlexibleConfirm("hold", onItem) &&
        !VoiceCommands.IsFlexibleConfirm("undo", onItem) &&
        !VoiceCommands.IsFlexibleConfirm("repeat", onItem),
        "control commands must never become flexible confirmations");

    Check(!VoiceCommands.IsFlexibleConfirm("no", onItem) &&
        !VoiceCommands.IsFlexibleConfirm("negative", onItem) &&
        !VoiceCommands.IsFlexibleConfirm("not set", onItem) &&
        !VoiceCommands.IsFlexibleConfirm("off", onItem) &&
        !VoiceCommands.IsFlexibleConfirm("on", offItem) &&
        !VoiceCommands.IsFlexibleConfirm("up", gearDown),
        "negatives or opposite switch positions were accepted");

    Check(VoiceCommands.IsFlexibleConfirm("heading two seven zero altimeter one zero one three", readbackItem) &&
        VoiceCommands.IsFlexibleConfirm("heading something else", readbackItem) &&
        NumericReadbacks.Vocabulary(NumericReadback.FlightInstruments).Contains("degrees") &&
        NumericReadbacks.Vocabulary(NumericReadback.FlightInstruments).Contains("inches") &&
        NumericReadbacks.Vocabulary(NumericReadback.Mcp).Contains("knots"),
        "readback vocabulary or flexible readback confirmation failed");

    var defaults = new CheckerenList.App.AppSettings();
    Check(defaults.VoiceStrictness == VoiceStrictness.Relaxed, "relaxed voice confirmation should be the default");
});

Test("the no of 'landing no blue' is part of the answer, a lone no is still a refusal", () =>
{
    var ldg = new ChecklistItem { Id = "ecam_ldg", Response = "Landing no blue", Accept = ["no blue", "landing no blue"] };
    foreach (var said in new[] { "okay landing no blue", "undo landing no blue", "[unk] landing no blue", "landing no blue [unk]" })
        Check(VoiceCommands.IsFlexibleConfirm(said, ldg), "not confirmed: " + said);
    foreach (var said in new[] { "no", "negative landing no blue", "not no blue", "no no blue", "landing no blue wait" })
        Check(!VoiceCommands.IsFlexibleConfirm(said, ldg), "refusal confirmed: " + said);
});

Test("relaxed mode confirms anything said to an open item except commands, refusals and short noise", () =>
{
    var on = new ChecklistItem { Id = "seat_belts", Response = "On", Accept = ["on"] };
    var takeoff = new ChecklistItem { Id = "ecam_to", Response = "Takeoff no blue", Accept = ["no blue"] };
    var flaps = new ChecklistItem { Id = "flaps", Response = "Checked", Options =
        [new() { Response = "Config two", Accept = ["two"] }, new() { Response = "Config three", Accept = ["three"] }] };
    string? Say(string said, ChecklistItem item, bool agrees = false, double seconds = 1) =>
        VoiceCommands.RelaxedAnswer(said, item, agrees, seconds);

    Check(Say("off", on) == "checked" && Say("set after go", on) == "checked" && Say("[unk]", on) == "checked",
        "an unclear or wrong word did not confirm");
    Check(Say("takeoff no [unk]", takeoff) == "checked", "a cut-off answer with 'no' was taken for a refusal");
    foreach (var said in new[] { "no", "wait", "negative", "hold", "skip", "repeat", "undo", "say again",
        "skip [unk]", "uh skip", "after go checklist" })
        Check(Say(said, on) is null, "confirmed: " + said);
    Check(Say("[unk]", on, seconds: 0.3) is null && Say("uh", on, seconds: 0.3) is null && Say("on", on, seconds: 0.3) == "on",
        "short noise rule failed");
    Check(Say("two config two", flaps) == "config two", "the option named inside the sentence was lost");
    Check(Say("two config two", flaps, agrees: true) == "checked", "the cockpit reading did not settle the words");
});

Test("relaxed mode opens a checklist from part of its name, but never takes an answer for a call", () =>
{
    var (session, _, _, _) = NewSession();
    session.Choose(CustomTiming.CopyForPreview(fenix));
    string? Title(string said) => VoiceCommands.TitleInside(said, session.Profile)?.Id;
    Check(Title("set after start") == "after_start" && Title("start after start") == "after_start" &&
        Title("before start") == "before_start" && Title("the landing checklist please") == "landing", "title not found");
    Check(Title("parking brake set") is null && Title("landing no blue") is null && Title("after go checklist") is null,
        "ordinary words opened a list");
    Check(VoiceCommands.AsksForChecklist("start") && VoiceCommands.AsksForChecklist("after go checklist [unk]") &&
        !VoiceCommands.AsksForChecklist("ignition start"), "wrong call detection");
    Check(session.StartLoosely("start") is null, "nothing was waiting");
    Check(session.StartLoosely("set after start")?.Id == "after_start" && session.Engine.Checklist?.Id == "after_start",
        "after start not opened");
    Check(session.StartLoosely("approach") is null && session.Engine.Checklist?.Id == "after_start",
        "an answer replaced the open list");
});

Test("strict voice confirmation chosen before 0.6.26 stays strict", () =>
{
    string previous = CheckerenList.App.AppPaths.Data;
    try
    {
        CheckerenList.App.AppPaths.Data = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(CheckerenList.App.AppPaths.Data);
        foreach (var (json, expected) in new[] { ("{\"StrictVoiceConfirm\":true}", VoiceStrictness.Strict),
            ("{\"StrictVoiceConfirm\":false}", VoiceStrictness.Relaxed), ("{\"VoiceStrictness\":1}", VoiceStrictness.Normal) })
        {
            File.WriteAllText(CheckerenList.App.AppPaths.SettingsFile, json);
            var store = new CheckerenList.App.SettingsStore();
            Check(store.Current.VoiceStrictness == expected && !store.Current.StrictVoiceConfirm, json);
        }
    }
    finally { CheckerenList.App.AppPaths.Data = previous; }
});

Test("relaxed thresholds apply only to speech marked relaxed", () =>
{
    var said = new CheckerenList.App.RecognizedSpeech("checked", "a/b", 0.5);
    Check(!said.IsClear && (said with { Relaxed = true }).IsClear, "answer threshold");
    var name = said with { Confidence = 0.7 };
    Check(!name.ClearForFlow && (name with { Relaxed = true }).ClearForFlow, "flow threshold");
    var decoded = CheckerenList.App.VoiceInput.Decode("""
        {"text":"[unk]","result":[{"conf":1,"start":0.10,"end":0.90}]}
        """, "a/b");
    Check(Math.Abs(decoded.Seconds - 0.8) < 0.001, "speech length lost");
});

Test("push-to-talk keeps listening after release, so a key let go early loses no word", () =>
{
    string model = Path.Combine(root, "models", "vosk-model-en-us-0.22-lgraph");
    if (!Directory.Exists(model)) { Console.WriteLine("      (no speech model here: not exercised)"); return; }
    byte[] pcm;
    using (var reader = new NAudio.Wave.AudioFileReader(Path.Combine(root, "recordings", "a_landing_no_blue.wav")))
    {
        NAudio.Wave.ISampleProvider mono = reader.WaveFormat.Channels == 2
            ? new NAudio.Wave.SampleProviders.StereoToMonoSampleProvider(reader) : reader;
        var wave = new NAudio.Wave.SampleProviders.SampleToWaveProvider16(
            new NAudio.Wave.SampleProviders.WdlResamplingSampleProvider(mono, 16000));
        using var all = new MemoryStream();
        var block = new byte[3200];
        for (int got; (got = wave.Read(block, 0, block.Length)) > 0;) all.Write(block, 0, got);
        pcm = all.ToArray();
    }
    int end = pcm.Length - 2;
    while (end > 0 && Math.Abs((int)BitConverter.ToInt16(pcm, end)) < 800) end -= 2;
    // The key comes up a quarter of a second before the last word is over.
    int release = end - 8000;
    bool open = true;
    var settings = new CheckerenList.App.AppSettings { VoiceModelFolder = model };
    using var input = new CheckerenList.App.VoiceInput(() => settings, () => open);
    input.LoadModel();
    var item = fenix.Checklists.First(c => c.Id == "landing").Items.First(i => i.Id == "ecam_ldg");
    input.SetVocabulary(VoiceCommands.Vocabulary(item, fenix, contextualDecoys: false), item);
    var results = new List<CheckerenList.App.RecognizedSpeech>();
    input.Heard += results.Add;
    input.Unsure += results.Add;
    for (int at = 0; at < pcm.Length + 32000; at += 1920)
    {
        var chunk = new byte[1920];
        if (at < pcm.Length) Array.Copy(pcm, at, chunk, 0, Math.Min(1920, pcm.Length - at));
        open = at < release;
        input.Feed(chunk, chunk.Length);
    }
    Check(results.Count == 1 && results[0].Text.EndsWith("blue", StringComparison.Ordinal),
        "heard: " + string.Join(" | ", results.Select(r => r.Text)));
});

Test("speech dictionary filters complete utterances and retains supported safety decoys and Checked", () =>
{
    var words = new HashSet<string>(["two", "flaps", "checked", "own", "off", "engines", "started"]);
    var phrases = new[] { "config two", "Flaps Two", "flaps two", "checked", "own", "off", "engines are started", "engines started" };
    Check(CheckerenList.App.VoiceInput.SayablePhrases(phrases, words.Contains).SequenceEqual(
        ["flaps two", "checked", "own", "off", "engines started"]), "unsupported phrases were shortened or safety phrases lost");
    Check(CheckerenList.App.VoiceInput.MissingWords("Config two config", words.Contains).SequenceEqual(["config"]),
        "editor did not name the missing word exactly once");
});

Test("custom timing rejects circular dependencies, foreign signals and reserved voice phrases", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var preset = new TimingPreset { Name = "Broken", Rules =
    {
        ["taxi"] = new() { Start = ChecklistStart.Voice, VoicePhrase = "repeat", AfterChecklist = "line_up" },
        ["line_up"] = new() { Start = ChecklistStart.Automatic, Phases = [FlightPhase.Taxi],
            When = Condition.Of("unknown.signal", "eq", 1), AfterChecklist = "taxi" }
    } };
    var errors = CustomTiming.Validate(profile, preset);
    Check(errors.Any(e => e.Contains("circular")) && errors.Any(e => e.Contains("signal")) && errors.Any(e => e.Contains("unique command")),
        "validation failed to reject an unsafe preset: " + string.Join(", ", errors));
});

Test("an untested mapping never closes an item; after the cockpit confirmation it does", () =>
{
    var (session, speaker, trust, history) = NewSession();
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    session.Start(fenix.Checklists.First(c => c.Id == "parking"));
    Run(session, ref t, 12, parkedValues);
    Check(session.Engine.Index == 0 && history.Count == 0, "untrusted item closed itself");
    Check(speaker.Said.Contains("Please confirm."), "did not ask the pilot");
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.parkBrake"), true);
    Run(session, ref t, 6, parkedValues);
    Check(history.FirstOrDefault() is { Item: "park_brk_chocks", Status: "Verified" }, "trusted item not verified");
    Check(speaker.Said.Contains("Set"), "response not spoken");
});

Test("released parking brake keeps the item open and a single confirm is challenged", () =>
{
    var (session, speaker, trust, history) = NewSession();
    var trace = new List<string>();
    session.Trace += trace.Add;
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.parkBrake"), true);
    var released = new Dictionary<string, double>(parkedValues);   // Parking: "set or chocks" is a fixed answer
    int t = 0;
    Run(session, ref t, 2, released);             // brake set once: the variable exists
    released["a32x.parkBrake"] = 0;
    Run(session, ref t, 1, released);
    session.Start(fenix.Checklists.First(c => c.Id == "parking"));
    Run(session, ref t, 10, released);
    Check(session.Engine.Index == 0 && history.Count == 0, "released brake accepted");
    session.Command(VoiceCommandKind.Confirm, true, epoch.AddSeconds(t));
    Check(session.Engine.Index == 0 && history.Count == 0, "first confirm accepted against telemetry");
    Check(speaker.Said.Contains("Negative. Please check."), "no warning");
    Check(!session.Engine.Confirm(true, epoch.AddSeconds(t)), "voice overrode trusted telemetry");
    session.Command(VoiceCommandKind.Confirm, false, epoch.AddSeconds(t));
    Check(history.Last() is { Status: "PilotManual", Mismatch: true }, "override not flagged");
    Check(trace.Any(line => line.StartsWith("Negative parking/park_brk_chocks") && line.Contains("a32x.parkBrake=0 raw=0"))
        && trace.Contains("answer rejected (voice) parking/park_brk_chocks")
        && trace.Contains("answer accepted (manual) parking/park_brk_chocks"), "answer diagnostics are incomplete");
});

Test("one repeated packet is not a stable reading", () =>
{
    var gate = new StabilityGate();
    Check(!gate.Observe(CheckState.Met, epoch), "first sample");
    for (int i = 0; i < 20; i++) Check(!gate.Observe(CheckState.Met, epoch), "same packet counted twice");
    Check(!gate.Observe(CheckState.Met, epoch.AddSeconds(1)), "too early");
    Check(gate.Observe(CheckState.Met, epoch.AddSeconds(2)), "not stable after 2 s");
});

Test("changing mode keeps position; undo is not ticked straight back", () =>
{
    var (session, _, trust, history) = NewSession();
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.parkBrake"), true);
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    session.Start(fenix.Checklists.First(c => c.Id == "parking"));
    Run(session, ref t, 6, parkedValues);
    Check(session.Engine.Index == 1, "park brake not done");
    session.Engine.SetMode(CopilotMode.Manual);
    Check(session.Engine.Index == 1 && session.Engine.Items[0].Status == ItemStatus.Verified, "mode change lost progress");
    session.Engine.SetMode(CopilotMode.Auto);
    session.Engine.Undo(epoch.AddSeconds(t));
    Run(session, ref t, 12, parkedValues);
    Check(session.Engine.Index == 0 && !session.Engine.Items[0].Done, "undone item ticked again");
});

Test("read-only mode records 'read', never 'verified'", () =>
{
    var (session, speaker, _, history) = NewSession();
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    session.Engine.SetMode(CopilotMode.ReadOnly);
    session.Start(fenix.Checklists.First(c => c.Id == "before_start"));
    Run(session, ref t, 30, parkedValues);
    Check(session.Engine.State == RunState.Completed, "not finished");
    Check(history.All(h => h.Status == "ReadAloud"), "wrong status");
    Check(speaker.Said.Contains("End of checklist. Read only, not verified."), "wrong closing phrase");
});

Test("a verified item that changes before the end is re-opened", () =>
{
    var (session, _, trust, history) = NewSession();
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.parkBrake"), true);
    var values = new Dictionary<string, double>(parkedValues);
    int t = 0;
    Run(session, ref t, 2, values);
    session.Start(fenix.Checklists.First(c => c.Id == "parking"));
    Run(session, ref t, 6, values);
    values["a32x.parkBrake"] = 0;
    for (int i = 0; i < 8 && !history.Any(h => h.Status == "Reopened"); i++) { Run(session, ref t, 2, values); session.Engine.Confirm(false, epoch.AddSeconds(t)); }
    Check(history.Any(h => h is { Item: "park_brk_chocks", Status: "Reopened" }), "not re-opened");
    Check(session.Engine.Active && session.Engine.Index == 0, "checklist declared complete");
});

Test("a stalled signal cannot become stable on the back of newer core packets", () =>
{
    var (session, _, trust, history) = NewSession();
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.parkBrake"), true);
    int t = 0;
    var unset = new Dictionary<string, double>(parkedValues);
    unset.Remove("a32x.parkBrake");
    Run(session, ref t, 2, unset);
    session.Start(fenix.Checklists.First(c => c.Id == "parking"));
    Run(session, ref t, 3, unset);
    var once = epoch.AddSeconds(t);
    for (int i = 0; i < 8; i++, t++)
    {
        var s = Live(t, unset);
        var signals = new Dictionary<string, SignalSample>(s.Signals) { ["a32x.parkBrake"] = new(1, once) };
        session.Tick(s with { Signals = signals }, s.Time);
    }
    Check(history.Count == 0, "one reading closed the item");
});

Test("loading a flight resets progress even at the same gate", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>();
    for (int t = 0; t < 6; t++) log.AddRange(engine.Update(Live(t, Flight(true, 12)) with { Flight = "a" }, epoch.AddSeconds(t)));
    log.AddRange(engine.Update(Live(7, Flight(true, 12), "s2") with { Flight = "b" }, epoch.AddSeconds(7)));
    Check(log.Any(e => e.Kind == PhaseEventKind.Reset), "reload treated as reconnect");
});

Test("confirmation does not survive a changed unit or scale", () =>
{
    var copy = AircraftProfile.ParseFile(Path.Combine(root, "profiles", "fenix-a320.json"));
    string before = Verifier.TrustKey(copy, SimKind.Msfs2024, "std.gearExtended");
    copy.Signals["std.gearExtended"].Msfs!.Unit = "percent over 100";
    Check(before != Verifier.TrustKey(copy, SimKind.Msfs2024, "std.gearExtended"), "same key");
});

Test("a profile answer that equals a voice command is rejected", () =>
{
    try { AircraftProfile.Parse("""{"id":"x","name":"x","checklists":[{"id":"a","items":[{"id":"i","challenge":"c","response":"Repeat"}]}]}"""); }
    catch (InvalidDataException) { return; }
    throw new Exception("collision accepted");
});

Test("recording list has unique ids and numbered import refuses gaps", () =>
{
    var lines = RecordingList.Build(load.Profiles);
    Check(lines.Select(l => l.AudioId).Distinct().Count() == lines.Count, "duplicate id");
    var some = lines.Take(3).ToList();
    var plan = RecordingList.PlanImport(["x-3.wav", "x-1.wav", "x-2.wav"], some);
    Check(plan[0].Source == "x-1.wav" && plan[0].TargetName == some[0].FileName, "order");
    try { RecordingList.PlanImport(["1.wav", "2.wav", "4.wav"], some); } catch (InvalidDataException) { return; }
    throw new Exception("gap accepted");
});

Test("a second 'on' cannot close the next item before it has been read", () =>
{
    var (session, _, _, history) = NewSession();
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    session.Start(fenix.Checklists.First(c => c.Id == "before_start"));
    Run(session, ref t, 4, parkedValues);
    var now = epoch.AddSeconds(t);
    Check(session.Engine.Confirm(true, now, "set"), "first answer refused");
    Check(!session.Engine.Confirm(true, now.AddSeconds(0.1), "checked"), "echo closed the next item");
    Check(!session.Engine.Confirm(false, now.AddSeconds(0.2)), "double press closed the next item");
    Check(history.Count == 1, "entries " + history.Count);
});

Test("no start phase until the engine state has been read", () =>
{
    var engine = new PhaseEngine();
    var noEngines = Flight(true, 0);
    noEngines.Remove(Sig.Engine1);
    noEngines.Remove(Sig.Engine2);
    for (int t = 0; t < 4; t++) engine.Update(Live(t, noEngines), epoch.AddSeconds(t));
    Check(engine.Phase == FlightPhase.Unknown, "guessed " + engine.Phase);
});

Test("after landing, a beacon left on does not offer Before Start; off then on does", () =>
{
    var (verifier, _, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(fenix);
    var seen = new List<string>();
    int t = 0;
    void Step(int count, double beacon, params PhaseEvent[] events)
    {
        for (int i = 0; i < count; i++, t++)
        {
            var s = Live(t, new() { ["a32x.beacon"] = beacon, [Sig.GroundSpeed] = 0 });
            seen.AddRange(scheduler.Process(s, FlightPhase.Parked, i == 0 ? events : [], s.Time).Ready.Select(l => l.Id));
        }
    }
    Step(15, 1, new PhaseEvent(PhaseEventKind.NewLeg, FlightPhase.AfterLanding, FlightPhase.Parked));
    Check(!seen.Contains("before_start"), "offered right after parking");
    var memory = new SignalMemory();
    var proven = new Verifier(new MemoryTrustStore(), memory);
    scheduler = new ChecklistScheduler(proven);
    scheduler.SetProfile(fenix);
    memory.Observe(Live(0, new() { ["a32x.beacon"] = 1 }));
    seen.Clear();
    Step(15, 1, new PhaseEvent(PhaseEventKind.NewLeg, FlightPhase.AfterLanding, FlightPhase.Parked));
    Step(3, 0);
    Check(!seen.Contains("before_start"), "offered with beacon off");
    Step(8, 1);
    Check(seen.Contains("before_start"), "turnaround never offered");
});

Test("a finished checklist is not offered again after a rejected take-off", () =>
{
    var (verifier, _, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(fenix);
    var s = Live(0, new() { [Sig.Engine1] = 1, [Sig.Engine2] = 1, [Sig.GroundSpeed] = 0 });
    scheduler.Process(s, FlightPhase.Taxi, [], s.Time);
    scheduler.MarkFired("after_start");
    scheduler.MarkCompleted("after_start");
    scheduler.MarkFired("taxi");
    scheduler.Process(s, FlightPhase.Takeoff, [], s.Time);
    scheduler.Process(s, FlightPhase.Taxi, [new(PhaseEventKind.RejectedTakeoff, FlightPhase.Takeoff, FlightPhase.Taxi)], s.Time);
    Check(scheduler.State("after_start") != OfferState.Waiting, "after start re-armed");
    Check(scheduler.State("taxi") == OfferState.Waiting, "taxi not re-armed");
});

// ---------------- replay, end to end ----------------
Test("example cold and dark flow: verify, wait for the pilot, say the answer the cockpit shows", () =>
{
    var script = ReplayScript.Load(Path.Combine(root, "samples", "fenix-yer-akisi.json"));
    var time = epoch;
    var source = new ReplaySource(script, () => time);
    var (session, speaker, _, history) = NewSession();
    var offers = new List<string>();
    ChecklistDefinition? running = null;
    for (int second = 0; second <= 300; second++, time = time.AddSeconds(1))
    {
        session.Tick(source.PollAsync(default).Result, time);
        if (session.Engine.Active && !ReferenceEquals(session.Engine.Checklist, running)) { running = session.Engine.Checklist; offers.Add(running!.Id); }
        if (second % 5 == 0 && second >= 10 && !offers.Contains("cockpit_preparation")) session.FlowByVoice("departure briefing completed");
        if (second % 5 == 0 && session.Phase.Phase == FlightPhase.Taxi) session.FlowByVoice("cabin report received");
        // The pilot answers what telemetry cannot and every question with several right positions, naming what is set.
        if (session.Engine.Current is { } waiting && (!waiting.Readable || waiting.Item.Options.Count > 0) && second % 4 == 0)
            session.Command(VoiceCommandKind.Confirm, true, time, (waiting.Item.Options.FirstOrDefault(o => o.When is not null &&
                session.Verifier.EvaluateReading(session.Profile!, o.When, session.Snapshot, time) == CheckState.Met) ??
                waiting.Item.Options.FirstOrDefault())?.Response ?? "checked");
    }
    Check(session.Profile?.Id == "fenix-a320", "profile not recognised");
    Check(offers.SequenceEqual(["cockpit_preparation", "before_start", "after_start", "taxi", "line_up"]), "offers: " + string.Join(",", offers));
    Check(history.Any(h => h is { Item: "seat_belts", Status: "Verified" }), "seat belts not verified");
    Check(history.Any(h => h is { Item: "adirs", Status: "Verified" }), "adirs not verified");
    Check(history.Any(h => h is { Item: "park_brake", Status: "PilotVoice", Mismatch: false }), "park brake not answered by the pilot");
    Check(history.Any(h => h is { Item: "fuel_quantity", Status: "PilotVoice" }), "fuel quantity not pilot-confirmed");
    Check(history.Any(h => h is { Item: "flaps_setting", Status: "PilotVoice", Mismatch: false }), "flaps not answered by the pilot");
    Check(!history.Any(h => h.Status == "Verified" && h.Item is "park_brake" or "flaps_setting"), "an item with several right positions closed itself");
    Check(history.All(h => h.Replay), "replay entries must be marked");
});

Test("cold and dark to secured: every checklist starts on the pilot's own trigger, in order", () =>
{
    var script = ReplayScript.Load(Path.Combine(root, "samples", "fenix-tam-ucus.json"));
    var time = epoch;
    var source = new ReplaySource(script, () => time);
    var (session, _, _, history) = NewSession();
    var phases = new List<FlightPhase>();
    var started = new List<(string Id, int At)>();
    ChecklistDefinition? running = null;
    int openSince = 0, index = -1, touchdown = 0;
    for (int second = 0; second <= 1340; second++, time = time.AddSeconds(1))
    {
        session.Tick(source.PollAsync(default).Result, time);
        if (phases.Count == 0 || phases[^1] != session.Phase.Phase) phases.Add(session.Phase.Phase);
        if (touchdown == 0 && session.Phase.TouchdownAt is { } down) touchdown = (int)(down - epoch).TotalSeconds;
        var engine = session.Engine;
        if (second % 5 == 0)
        {
            bool Opened(string id) => started.Any(x => x.Id == id);
            if (second >= 10 && !Opened("cockpit_preparation")) session.FlowByVoice("departure briefing completed");
            if (session.Phase.Phase == FlightPhase.Taxi && !Opened("taxi")) session.FlowByVoice("cabin report received");
            if (session.Phase.Phase is FlightPhase.Descent or FlightPhase.Approach && !Opened("approach")) session.FlowByVoice("below ten thousand");
            if (history.Any(h => h.Item == "fuel_pumps") && !Opened("securing")) session.FlowByVoice("last passenger left");
        }
        if (engine.Active && !ReferenceEquals(engine.Checklist, running)) { running = engine.Checklist; started.Add((running!.Id, second)); }
        if (engine.Index != index) { index = engine.Index; openSince = second; }
        // The pilot answers what telemetry cannot; a reading that stays different is skipped.
        if (engine.Current is { } current && second % 2 == 0)
        {
            if (!current.Readable) session.Command(VoiceCommandKind.Confirm, true, time, current.Item.Options.FirstOrDefault()?.Response ?? "checked");
            else if (second - openSince > 12) session.Command(VoiceCommandKind.Skip, false, time);
        }
    }
    var expected = new[] { FlightPhase.Parked, FlightPhase.EngineStart, FlightPhase.Taxi, FlightPhase.Takeoff, FlightPhase.Climb,
        FlightPhase.Cruise, FlightPhase.Descent, FlightPhase.Approach, FlightPhase.Landing, FlightPhase.AfterLanding, FlightPhase.Parked };
    Check(phases.Where(p => p != FlightPhase.Unknown).SequenceEqual(expected), "phases: " + string.Join(">", phases));
    var wanted = new[] { "cockpit_preparation", "before_start", "after_start", "taxi", "line_up", "approach", "landing", "after_landing", "parking", "securing" };
    string timeline = string.Join(", ", started.Select(x => x.Id + "@" + x.At));
    Check(started.Select(x => x.Id).SequenceEqual(wanted), "started: " + timeline);
    int At(string id) => started.First(x => x.Id == id).At;
    Check(At("cockpit_preparation") is >= 5 and < 20, "cockpit prep not at seat belts: " + timeline);
    Check(At("before_start") >= 26, "before start before the beacon: " + timeline);
    Check(At("after_start") >= 48, "after start before APU bleed off: " + timeline);
    Check(At("line_up") >= 135, "line up before the landing lights: " + timeline);
    Check(At("landing") >= 940, "landing before gear down: " + timeline);
    Check(At("after_landing") >= touchdown + 90, "after landing " + (At("after_landing") - touchdown) + " s after touchdown");
    Check(At("parking") >= 1232, "parking before the brake was set: " + timeline);
    Check(At("securing") > At("parking"), "securing before parking: " + timeline);
    Console.WriteLine("      " + timeline + $" (touchdown@{touchdown})");
});

Test("switches that are already in position when joining start nothing", () =>
{
    var (session, _, _, _) = NewSession();
    var offered = new List<string>();
    session.Offered += l => offered.Add(l.Id);
    var already = new Dictionary<string, double>(parkedValues) { ["a32x.seatBelts"] = 1, ["a32x.beacon"] = 1, ["a32x.apuBleed"] = 0 };
    int t = 0;
    Run(session, ref t, 60, already);
    Check(offered.Count == 0 && !session.Engine.Active, "started " + string.Join(",", offered));
});

Test("APU bleed that was never on does not start After start when the engines run", () =>
{
    var (session, _, _, _) = NewSession();
    var offered = new List<string>();
    session.Offered += l => offered.Add(l.Id);
    var values = new Dictionary<string, double>(parkedValues) { ["a32x.apuBleed"] = 0, ["a32x.parkBrake"] = 1 };
    int t = 0;
    Run(session, ref t, 5, values);
    values[Sig.Engine1] = 1; values[Sig.Engine2] = 1;
    Run(session, ref t, 60, values);
    Check(!offered.Contains("after_start") && !session.Engine.Active, "started without any bleed change");
    values["a32x.apuBleed"] = 1; Run(session, ref t, 4, values);
    values["a32x.apuBleed"] = 0; Run(session, ref t, 8, values);
    Check(session.Engine.Active && session.Engine.Checklist!.Id == "after_start", "bleed off did not start it");
});

Test("the A32X checklist matches the paper: 11 lists, 40 lines", () =>
{
    Check(string.Join(",", fenix.Checklists.Select(c => c.Id + ":" + c.Items.Count)) ==
        "cockpit_preparation:5,before_start:4,after_start:4,taxi:5,departure_change:4,line_up:3,approach:5,landing:1,after_landing:1,parking:4,securing:4",
        string.Join(",", fenix.Checklists.Select(c => c.Id + ":" + c.Items.Count)));
    foreach (var id in new[] { "a32x-inibuilds", "a32x-generic", "toliss-a321-xp12" })
    {
        var other = load.Profiles.First(p => p.Id == id);
        Check(other.Checklists.SelectMany(c => c.Items).Select(i => i.Id + i.Challenge).SequenceEqual(
              fenix.Checklists.SelectMany(c => c.Items).Select(i => i.Id + i.Challenge)), id + " differs");
    }
    var flyByWire = load.Profiles.Single(p => p.Id == "a32x-flybywire");
    foreach (var (listId, itemId) in new[] { ("taxi", "cabin_ready"), ("landing", "cabin_ready"), ("parking", "yellow_electric_pump") })
        Check(flyByWire.Checklists.Single(list => list.Id == listId).Items.Last().Id == itemId, $"{listId}/{itemId}");
    Check(flyByWire.Checklists.Sum(list => list.Items.Count) == 43, "unexpected FlyByWire checklist changes");
});

Test("what an aircraft cannot read stays with the pilot, and its hand-only lists never fire by phase", () =>
{
    var generic = load.Profiles.First(p => p.Id == "a32x-generic");
    var adirs = generic.Checklists.SelectMany(c => c.Items).First(i => i.Id == "adirs");
    Check(adirs.Verify is null, "adirs verified without a source");
    var securing = generic.Checklists.Single(c => c.Id == "securing");
    Check(securing.Trigger is { When: null, AfterChecklist: "parking", AfterCompleted: true },
        "securing without a battery reading must still wait for completed Parking");
    Check(load.Profiles.SelectMany(p => p.Checklists).Where(c => c.Id == "securing")
        .All(c => c.Trigger is { HoldSeconds: 999 }), "Airbus securing wait must be 999 seconds");

    var (verifier, _, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(generic);
    bool SecuringReady(int second)
    {
        var sample = Live(second, parkedValues);
        return scheduler.Process(sample, FlightPhase.Parked, [], sample.Time).Ready.Contains(securing);
    }
    Check(!SecuringReady(0), "securing ready before Parking");
    scheduler.MarkCompleted("parking");
    for (int second = 1; second < 1000; second++)
        Check(!SecuringReady(second), $"securing ready early at {second - 1} seconds");
    Check(SecuringReady(1000), "securing not ready at 999 seconds");
    var toliss = load.Profiles.First(p => p.Id == "toliss-a321-xp12");
    Check(toliss.Checklists.First(c => c.Id == "line_up").Trigger!.Phases.Count == 0, "line up would fire on any taxi");
    var afterStart = toliss.Checklists.First(c => c.Id == "after_start").Trigger!;
    Check(afterStart is { When: null, Requires: not null, HoldSeconds: >= 25 }, "no safe fallback without an APU bleed reading");
    Check(fenix.Checklists.First(c => c.Id == "departure_change").Trigger!.Phases.Count == 0, "departure change is by hand");
});

Test("an answer naming the wrong position is challenged; landing memo warns when the gear is not down", () =>
{
    var (session, speaker, trust, history) = NewSession();
    foreach (var name in new[] { "a32x.parkBrake", "a32x.gearLever", "std.gearExtended" })
        trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, name), true);
    var values = new Dictionary<string, double>(parkedValues) { ["a32x.gearLever"] = 1, [Sig.GearExtended] = 0.3 };
    int t = 0;
    Run(session, ref t, 2, values);
    session.Engine.SetMode(CopilotMode.Voice);
    session.Start(fenix.Checklists.First(c => c.Id == "before_start"));
    Run(session, ref t, 4, values);
    Check(!session.Engine.Confirm(true, epoch.AddSeconds(t), "released"), "'released' accepted while the brake is set");
    Check(speaker.Said.Contains("Negative. Please check."), "no warning");
    Run(session, ref t, 2, values);
    Check(session.Engine.Confirm(true, epoch.AddSeconds(t), "set"), "correct answer refused");
    session.Start(fenix.Checklists.First(c => c.Id == "landing"));
    session.Engine.SetMode(CopilotMode.Auto);
    Run(session, ref t, 10, values);
    Check(session.Engine.Index == 0, "the memo closed itself");
    Check(!session.Engine.Confirm(false, epoch.AddSeconds(t)), "gear in transit not challenged");
    values[Sig.GearExtended] = 1;
    Run(session, ref t, 3, values);
    Check(session.Engine.Confirm(false, epoch.AddSeconds(t)) && !history.Last().Mismatch, "memo with gear down");
});

// ---------------- phase edge cases ----------------
Dictionary<string, double> Flight(bool ground, double gs, double agl = 0, double vs = 0, double alt = 300) => new()
{
    [Sig.OnGround] = ground ? 1 : 0, [Sig.GroundSpeed] = gs, [Sig.Agl] = agl, [Sig.VerticalSpeed] = vs, [Sig.Altitude] = alt,
    [Sig.Latitude] = 40, [Sig.Longitude] = 29, [Sig.Engine1] = 1, [Sig.Engine2] = 1, [Sig.PushbackState] = 3
};

void Feed(PhaseEngine engine, List<PhaseEvent> log, ref int t, int count, Func<int, Dictionary<string, double>> values, string session = "s1", bool paused = false)
{
    for (int i = 0; i < count; i++, t++)
        log.AddRange(engine.Update(Live(t, values(i), session, paused), epoch.AddSeconds(t)));
}

Test("session that starts in the air does not offer past checklists", () =>
{
    var (session, _, _, _) = NewSession();
    var offers = new HashSet<string>();
    for (int t = 0; t < 400; t++)
    {
        session.Tick(Live(t, Flight(false, 420, 30000, 0, 33000)), epoch.AddSeconds(t));
        if (session.Offer is { } o) offers.Add(o.Id);
    }
    Check(session.Phase.Phase == FlightPhase.Cruise, "phase " + session.Phase.Phase);
    Check(offers.Count == 0, "offered " + string.Join(",", offers));
});

Test("runway start: nothing is offered by itself, a hand-started checklist survives the take-off", () =>
{
    var (session, _, _, _) = NewSession();
    var offered = new List<string>();
    session.Offered += l => offered.Add(l.Id);
    var lined = Flight(true, 0);
    lined["a32x.beacon"] = 1; lined["a32x.flaps"] = 2; lined["a32x.parkBrake"] = 0;
    int t = 0;
    Run(session, ref t, 90, lined);
    Check(offered.Count == 0 && !session.Engine.Active, "offered " + string.Join(",", offered) + " in " + session.Phase.Phase);
    Check(session.StartedWithEnginesRunning, "not flagged");
    var beforeTakeoff = fenix.Checklists.First(c => c.Id == "taxi");
    session.Start(beforeTakeoff);
    Run(session, ref t, 4, lined);
    for (int i = 0; i < 14; i++) { var roll = new Dictionary<string, double>(lined) { [Sig.GroundSpeed] = 20 + i * 10 }; Run(session, ref t, 1, roll); }
    Check(session.Phase.Phase == FlightPhase.Takeoff, "phase " + session.Phase.Phase);
    Check(session.Engine.Active && session.Engine.Checklist == beforeTakeoff, "hand-started checklist was stopped");
});

Test("runway start with engines coming up later (Fenix): nothing before take-off, even after a rejected take-off", () =>
{
    foreach (var runwaySignalLate in new[] { false, true })
    {
        var (session, _, _, _) = NewSession();
        var read = new List<string>();
        session.Offered += l => read.Add(l.Id);
        var v = Flight(true, 0);
        v[Sig.Engine1] = 0; v[Sig.Engine2] = 0; v["a32x.parkBrake"] = 1; v["a32x.beacon"] = 0; v["a32x.seatBelts"] = 0;
        if (!runwaySignalLate) v[Sig.OnRunway] = 1;
        int t = 0;
        void Go(int seconds)
        {
            for (int i = 0; i < seconds; i++)
            {
                Run(session, ref t, 1, v);
                if (session.Engine.Active && !read.Contains(session.Engine.Checklist!.Id)) read.Add(session.Engine.Checklist.Id);
            }
        }
        Go(3);
        v[Sig.OnRunway] = 1;
        Go(5);
        v["a32x.seatBelts"] = 1; v["a32x.beacon"] = 1; v[Sig.Engine2] = 1; Go(40);
        v[Sig.Engine1] = 1; v["a32x.apuBleed"] = 1; Go(8); v["a32x.apuBleed"] = 0; Go(200);
        v["a32x.parkBrake"] = 0; v["a32x.flaps"] = 1; v["a32x.landingL"] = 1; v["a32x.landingR"] = 1; Go(10);
        Check(session.StartedWithEnginesRunning, "not flagged");
        // Rolls, gives up, stands, lines up again.
        foreach (var speed in new[] { 15, 30, 45, 60, 75 }) { v[Sig.GroundSpeed] = speed; Go(1); }
        foreach (var speed in new[] { 60, 40, 20, 10, 0 }) { v[Sig.GroundSpeed] = speed; Go(2); }
        Go(90);
        Check(read.Count == 0, (runwaySignalLate ? "late signal: " : "") + "came by itself: " + string.Join(",", read) + " in " + session.Phase.Phase);
    }
});

Test("737 runway start: the first checklist by itself is After takeoff, once airborne", () =>
{
    var pmdg = load.Profiles.First(p => p.Id == "pmdg-737");
    var (verifier, memory, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    var phase = new PhaseEngine();
    scheduler.SetProfile(pmdg);
    var came = new List<(string Id, FlightPhase Phase)>();
    var v = new Dictionary<string, double>
    {
        [Sig.OnGround] = 1, [Sig.GroundSpeed] = 0, [Sig.Agl] = 8, [Sig.Altitude] = 300, [Sig.VerticalSpeed] = 0,
        [Sig.Engine1] = 0, [Sig.Engine2] = 0, [Sig.ParkBrake] = 1, [Sig.OnRunway] = 1,
        ["b737.signs"] = 1, ["b737.flaps"] = 0, ["b737.parkBrake"] = 1, ["b737.beacon"] = 0, ["b737.gearLever"] = 1,
        ["b737.apuSwitch"] = 0, ["b737.apuRpm"] = 0, ["b737.irs1"] = 20, ["b737.irs2"] = 20,
        ["b737.windowHeat1"] = 10, ["b737.windowHeat2"] = 10, ["b737.windowHeat3"] = 10, ["b737.windowHeat4"] = 10,
    };
    int t = 0;
    void Go(int seconds)
    {
        for (int i = 0; i < seconds; i++, t++)
        {
            var now = epoch.AddSeconds(t);
            var s = Live(t, v);
            memory.Observe(s);
            var events = phase.Update(s, now);
            foreach (var list in scheduler.Process(s, phase.Phase, events, now, phase.TouchdownAt).Ready) came.Add((list.Id, phase.Phase));
        }
    }
    Go(20);
    v[Sig.Engine1] = 1; v[Sig.Engine2] = 1; v["b737.beacon"] = 1; v["b737.apuSwitch"] = 10; Go(60);
    v[Sig.ParkBrake] = 0; v["b737.parkBrake"] = 0; v["b737.flaps"] = 5; Go(30);
    Check(came.Count == 0, "before take-off: " + string.Join(",", came));
    foreach (var speed in new[] { 20, 40, 60, 80, 100, 120, 140, 150 }) { v[Sig.GroundSpeed] = speed; Go(1); }
    v[Sig.OnGround] = 0; v[Sig.OnRunway] = 0; v[Sig.GroundSpeed] = 180; v[Sig.Agl] = 600; v[Sig.Altitude] = 900; v[Sig.VerticalSpeed] = 2000; Go(10);
    v["b737.gearLever"] = 0; v[Sig.Agl] = 2500; v[Sig.Altitude] = 2800; Go(10);
    v["b737.flaps"] = 0; Go(30);
    Check(came.Count == 1 && came[0].Id == "after_takeoff" && came[0].Phase == FlightPhase.Climb, "after take-off: " + string.Join(",", came) + " in " + phase.Phase);
});

Test("runway start: a shallow sink just after take-off with flaps/gear out is not an Approach", () =>
{
    var (session, _, _, _) = NewSession();
    var offered = new List<string>();
    var active = new List<string>();
    session.Offered += l => offered.Add(l.Id);
    var v = Flight(true, 0);
    v[Sig.OnRunway] = 1; v["a32x.parkBrake"] = 0; v["a32x.flaps"] = 2; v["a32x.gearLever"] = 1;
    v[Sig.GearHandle] = 1; v[Sig.FlapsHandle] = 2;
    int t = 0;
    Run(session, ref t, 20, v);
    Check(session.StartedWithEnginesRunning, "runway start not flagged");
    foreach (var speed in new[] { 20, 40, 60, 80, 100, 120, 140, 150 }) { v[Sig.GroundSpeed] = speed; Run(session, ref t, 1, v); }
    v[Sig.OnGround] = 0; v[Sig.OnRunway] = 0; v[Sig.GroundSpeed] = 170; v[Sig.Agl] = 600; v[Sig.Altitude] = 900; v[Sig.VerticalSpeed] = 1800;
    Run(session, ref t, 4, v);
    v[Sig.Agl] = 1600; v[Sig.Altitude] = 1900; v[Sig.VerticalSpeed] = 1500;
    Run(session, ref t, 6, v);
    Check(session.Phase.Phase == FlightPhase.Climb, "phase after lift-off: " + session.Phase.Phase);
    // Level-off / shallow sink still in the initial climb, flaps and gear out, below 3000 ft AGL.
    for (int i = 0; i < 20; i++)
    {
        v[Sig.Agl] = 1600 - i * 5; v[Sig.Altitude] = 1900 - i * 5; v[Sig.VerticalSpeed] = -400; v[Sig.GroundSpeed] = 175;
        Run(session, ref t, 1, v);
        if (session.Engine.Active) active.Add(session.Engine.Checklist!.Id);
    }
    Check(session.Phase.Phase == FlightPhase.Climb, "early sink changed the phase: " + session.Phase.Phase);
    Check(active.Count == 0 && offered.Count == 0, "early chatter: " + string.Join(",", active.Concat(offered)));
    // A real descent after climbing above 3000 ft AGL still becomes Approach.
    for (int i = 0; i < 6; i++)
    {
        v[Sig.Agl] = 3500 + i * 50; v[Sig.Altitude] = 3800 + i * 50; v[Sig.VerticalSpeed] = 1200;
        Run(session, ref t, 1, v);
    }
    Check(session.Phase.Phase == FlightPhase.Climb, "climb above 3000 ft AGL: " + session.Phase.Phase);
    for (int i = 0; i < 16; i++)
    {
        v[Sig.Agl] = 2500 - i * 5; v[Sig.Altitude] = 2800 - i * 5; v[Sig.VerticalSpeed] = -400; v[Sig.GroundSpeed] = 180;
        Run(session, ref t, 1, v);
    }
    Check(session.Phase.Phase == FlightPhase.Approach, "descent after a real climb must become Approach: " + session.Phase.Phase);
});

Test("Fenix runway start with a late runway signal: Before start is not read while still stationary", () =>
{
    var (session, _, _, _) = NewSession();
    var read = new List<string>();
    session.Offered += l => read.Add(l.Id);
    var v = Flight(true, 0);
    v[Sig.Engine1] = 0; v[Sig.Engine2] = 0; v["a32x.parkBrake"] = 1; v["a32x.beacon"] = 0; v["a32x.seatBelts"] = 0;
    int t = 0;
    void Go(int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            Run(session, ref t, 1, v);
            if (session.Engine.Active && !read.Contains(session.Engine.Checklist!.Id)) read.Add(session.Engine.Checklist.Id);
        }
    }
    Go(22);
    Check(session.Phase.Phase == FlightPhase.Parked, "phase before late runway signal: " + session.Phase.Phase);
    v[Sig.OnRunway] = 1; v["a32x.beacon"] = 1; v["a32x.seatBelts"] = 1; v[Sig.Engine1] = 1; v[Sig.Engine2] = 1;
    Go(40);
    Check(session.StartedWithEnginesRunning, "late runway start not flagged");
    Check(read.Count == 0, "came by itself while stationary on the runway: " + string.Join(",", read));
});

Test("corner notification: item while open, gone after a short 'complete', offer while one waits", () =>
{
    var (session, _, _, _) = NewSession();
    var board = new NoticeBoard();
    var dark = new Dictionary<string, double>(parkedValues) { ["a32x.parkBrake"] = 1 };
    int t = 0;
    Notice? Look() => board.Next(session.Engine, session.Offer, epoch.AddSeconds(t));
    Run(session, ref t, 10, dark);
    Check(Look() is null, "shown with nothing to do");
    var list = fenix.Checklists.First(c => c.Id == "before_start");
    session.Start(list);
    Run(session, ref t, 2, dark);
    var open = Look();
    Check(open is { Kind: NoticeKind.Item, Number: 1 } && open.Total == list.Items.Count, "no item: " + open);
    Check(open!.Challenge == list.Items[0].Challenge && open.Response.Length > 0, "words missing: " + open);
    for (int i = 0; i < list.Items.Count + 2 && session.Engine.Active; i++)
    {
        Run(session, ref t, 2, dark);
        if (!session.Engine.Confirm(false, epoch.AddSeconds(t))) session.Engine.Skip(epoch.AddSeconds(t));
        Look();
    }
    Check(session.Engine.State == RunState.Completed, "did not finish: " + session.Engine.State);
    Check(Look() is { Kind: NoticeKind.Complete }, "no 'complete': " + Look());
    t += (int)NoticeBoard.LingerSeconds + 1;
    Check(Look() is null, "still there: " + Look());
    // A waiting checklist is shown as long as it waits.
    var waiting = fenix.Checklists.First(c => c.Id == "taxi");
    Check(board.Next(session.Engine, waiting, epoch.AddSeconds(t + 100)) is { Kind: NoticeKind.Offer, ListId: "taxi" }, "offer not shown");
    Check(board.Next(session.Engine, null, epoch.AddSeconds(t + 101)) is null, "offer stayed");
});

Test("corner notification placement uses the selected screen work area and scaled window width", () =>
{
    var left = new System.Drawing.Rectangle(-1920, -240, 1920, 1040);
    var right = new System.Drawing.Rectangle(1920, 40, 2560, 1400);
    var narrow = new System.Drawing.Rectangle(800, 0, 360, 1024);
    Check(CheckerenList.App.NoticeWindow.CornerPosition(left, 440, 18) == (-458, -222), "negative monitor origin was lost");
    Check(CheckerenList.App.NoticeWindow.CornerPosition(right, 660, 27) == (3793, 67), "scaled window or taskbar offset was lost");
    Check(CheckerenList.App.NoticeWindow.CornerPosition(narrow, 440, 18) == (800, 18), "notification overlapped the monitor on the left");
});

Test("corner notification: one that was already finished when first looked at is not news", () =>
{
    var (session, _, _, _) = NewSession();
    var dark = new Dictionary<string, double>(parkedValues) { ["a32x.parkBrake"] = 1 };
    int t = 0;
    Run(session, ref t, 5, dark);
    var list = fenix.Checklists.First(c => c.Id == "before_start");
    session.Start(list);
    for (int i = 0; i < list.Items.Count + 3 && session.Engine.State != RunState.Completed; i++) { Run(session, ref t, 2, dark); session.Engine.Skip(epoch.AddSeconds(t)); }
    Check(new NoticeBoard().Next(session.Engine, null, epoch.AddSeconds(t)) is null, "old news shown");
});

Test("Tandir timing: swaps only Airbus MSFS triggers, drops what an aircraft cannot read, and goes back", () =>
{
    var fresh = ProfileLibrary.Load(Path.Combine(root, "profiles"), Path.Combine(root, "no-such-folder")).Profiles;
    AircraftProfile P(string id) => fresh.First(p => p.Id == id);
    ChecklistDefinition L(string profile, string id) => P(profile).Checklists.First(c => c.Id == id);
    var normal = L("fenix-a320", "taxi").Trigger;
    foreach (var p in fresh) p.UseTiming("tandir");
    Check(L("fenix-a320", "taxi").Trigger!.When?.Signal == "a32x.toConfig", "fenix taxi does not wait for T.O CONFIG");
    var blind = L("a32x-generic", "taxi").Trigger!;
    Check(blind.When is null && blind.HoldSeconds == 600 && blind.Phases.Count > 0, "unreadable taxi: " + blind.HoldSeconds);
    Check(!L("a32x-generic", "approach").Trigger!.When!.Any!.SelectMany(c => c.SignalNames()).Contains("a32x.baroStd"), "unreadable QNH kept");
    Check(L("fenix-a320", "approach").Trigger!.When!.SignalNames().Contains("a32x.baroStd"), "fenix QNH missing");
    Check(P("pmdg-737").Timing == "" && P("toliss-a321-xp12").Timing == "", "applied outside Airbus MSFS");
    foreach (var p in fresh) p.UseTiming("");
    Check(ReferenceEquals(L("fenix-a320", "taxi").Trigger, normal) && P("fenix-a320").Timing == "", "did not go back");
});

Test("Tandir timing on Fenix: Taxi waits for T.O CONFIG, Parking comes by the beacon when the brake reads off", () =>
{
    var fresh = ProfileLibrary.Load(Path.Combine(root, "profiles"), Path.Combine(root, "no-such-folder")).Profiles;
    foreach (var p in fresh) p.UseTiming("tandir");
    var air = fresh.First(p => p.Id == "fenix-a320");
    var (verifier, memory, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(air);
    var came = new List<string>();
    var v = new Dictionary<string, double>(parkedValues) { ["a32x.toConfig"] = 0, ["a32x.beacon"] = 1, ["a32x.parkBrake"] = 0, [Sig.GroundSpeed] = 12, [Sig.Engine1] = 1, [Sig.Engine2] = 1 };
    int t = 0;
    void Go(int seconds, FlightPhase phase, DateTimeOffset? down = null)
    {
        for (int i = 0; i < seconds; i++, t++)
        {
            var s = Live(t, v);
            memory.Observe(s);
            came.AddRange(scheduler.Process(s, phase, [], epoch.AddSeconds(t), down).Ready.Select(l => l.Id));
        }
    }
    Go(200, FlightPhase.Taxi);
    Check(!came.Contains("taxi"), "taxi by time although the button can be read");
    v["a32x.toConfig"] = 1; Go(6, FlightPhase.Taxi);
    Check(came.Contains("taxi"), "no taxi after T.O CONFIG: " + string.Join(",", came));
    came.Clear();
    scheduler.MarkFired("after_landing"); scheduler.MarkCompleted("after_landing");
    v[Sig.GroundSpeed] = 0; v[Sig.Engine1] = 0; v[Sig.Engine2] = 0; v["a32x.parkBrake"] = 0;
    Go(10, FlightPhase.AfterLanding);
    Check(!came.Contains("parking"), "parking with the beacon still on and no brake");
    v["a32x.beacon"] = 0; Go(10, FlightPhase.AfterLanding);
    Check(came.Contains("parking"), "no parking after the beacon went off: " + string.Join(",", came));
});

Test("Tandir offers Taxi without auto-reading it and holds Line up for Taxi completion", () =>
{
    foreach (var id in new[] { "fenix-a320", "a32x-generic" })
    foreach (var mode in new[] { CopilotMode.ReadOnly, CopilotMode.Manual, CopilotMode.Auto })
    foreach (var pilotStarts in new[] { false, true })
    {
        var profile = AircraftProfile.ParseFile(Path.Combine(root, "profiles", id + ".json"));
        profile.UseTiming("tandir");
        var (session, _, _, _) = NewSession();
        var trace = new List<string>();
        session.Trace += trace.Add;
        session.Profiles = [profile];
        session.Engine.SetMode(mode);
        int t = 0;
        Run(session, ref t, 12, parkedValues);
        session.Choose(profile);
        Check(session.SetPhase(FlightPhase.Taxi), "could not set Taxi phase");
        var moving = new Dictionary<string, double>(parkedValues)
        {
            [Sig.Engine1] = 1, [Sig.Engine2] = 1, [Sig.GroundSpeed] = 12, [Sig.ParkBrake] = 0,
            [Sig.Strobe] = 0, ["a32x.toConfig"] = 0, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0
        };
        Run(session, ref t, 5, moving);
        moving[Sig.Strobe] = 1;
        Run(session, ref t, 10, moving);
        Check(trace.Count(line => line.StartsWith("trigger line_up/when: Met") && line.Contains("std.strobe=1 raw=1")) == 1,
            "trigger transition missing or repeated on unchanged input");
        Check(!session.Engine.Active && session.Offer?.Id == "taxi",
            $"{id}/{mode}: offer={session.Offer?.Id}, active={session.Engine.Checklist?.Id}, phase={session.Phase.Phase}, timing={session.Profile?.Timing}, taxi={session.Scheduler.State("taxi")}");
        Check(new NoticeBoard().Next(session.Engine, session.Offer, epoch.AddSeconds(t)) is { Kind: NoticeKind.Offer, ListId: "taxi" },
            "corner notice did not show a waiting Taxi");
        Check(!session.Scheduler.Done("line_up"), "Line up overtook Taxi");
        if (pilotStarts) session.AcceptOffer();
        else if (id == "fenix-a320")
        {
            moving["a32x.toConfig"] = 1;
            Run(session, ref t, 4, moving);
        }
        else Run(session, ref t, 600, moving);
        Check(session.Engine.Checklist?.Id == "taxi" && session.Scheduler.Done("taxi"), "Taxi did not start");
        if (mode == CopilotMode.ReadOnly) Run(session, ref t, 35, moving);
        else
        {
            Check(!session.Scheduler.Done("line_up"), "Line up opened before Taxi completed");
            while (session.Engine.Active && session.Engine.Checklist?.Id == "taxi")
            {
                Run(session, ref t, 2, moving);
                if (!session.Engine.Confirm(false, epoch.AddSeconds(t))) session.Engine.Skip(epoch.AddSeconds(t));
            }
        }
        Run(session, ref t, 12, moving);
        Check(session.Scheduler.Done("line_up"), "Line up did not follow completed Taxi");
    }
});

Test("Tandir Taxi reminders expire and can return after a rejected takeoff", () =>
{
    var profile = AircraftProfile.ParseFile(Path.Combine(root, "profiles", "fenix-a320.json"));
    profile.UseTiming("tandir");
    var (verifier, memory, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(profile);
    var moving = new Dictionary<string, double>(parkedValues)
    {
        [Sig.Strobe] = 0, ["a32x.toConfig"] = 0, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0
    };
    ChecklistScheduler.Update At(int t, FlightPhase phase, params PhaseEvent[] events)
    {
        var snapshot = Live(t, moving);
        memory.Observe(snapshot);
        return scheduler.Process(snapshot, phase, events, snapshot.Time);
    }
    At(0, FlightPhase.Taxi);
    moving[Sig.Strobe] = 1;
    At(1, FlightPhase.Taxi);
    Check(At(3, FlightPhase.Taxi).Reminders.Any(l => l.Id == "taxi"), "no first reminder");
    Check(At(4, FlightPhase.Takeoff).Expired.Any(l => l.Id == "taxi"), "takeoff did not expire Taxi");
    moving[Sig.Strobe] = 0;
    At(5, FlightPhase.Taxi, new PhaseEvent(PhaseEventKind.RejectedTakeoff, FlightPhase.Takeoff, FlightPhase.Taxi));
    moving[Sig.Strobe] = 1;
    At(6, FlightPhase.Taxi);
    Check(At(8, FlightPhase.Taxi).Reminders.Any(l => l.Id == "taxi"), "no reminder after rejected takeoff");
    moving[Sig.Strobe] = 0;
    scheduler.MarkOpened("taxi");
    scheduler.MarkCompleted("taxi");
    Check(!At(9, FlightPhase.Taxi).Ready.Any(l => l.Id == "line_up"), "no longer valid Line up opened");
});

Test("changing Airbus timing drops unstarted reminders and preserves the open checklist and previous completions", () =>
{
    var profile = AircraftProfile.ParseFile(Path.Combine(root, "profiles", "fenix-a320.json"));
    profile.UseTiming("tandir");
    var (session, _, _, _) = NewSession();
    session.Profiles = [profile];
    int t = 0;
    Run(session, ref t, 12, parkedValues);
    Check(session.SetPhase(FlightPhase.Taxi), "could not set Taxi phase");
    var taxi = new Dictionary<string, double>(parkedValues)
    {
        [Sig.Engine1] = 1, [Sig.Engine2] = 1, [Sig.GroundSpeed] = 12, [Sig.ParkBrake] = 0,
        [Sig.Strobe] = 0, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0, ["a32x.toConfig"] = 0
    };
    session.Scheduler.MarkOpened("before_start");
    session.Scheduler.MarkCompleted("before_start");
    Run(session, ref t, 3, taxi);
    taxi[Sig.Strobe] = 1;
    Run(session, ref t, 5, taxi);
    Check(session.Offer?.Id == "taxi", "Taxi reminder missing");
    session.SetTiming("tandir");
    Check(session.Offer?.Id == "taxi", "reselecting timing dropped a reminder");
    var current = profile.Checklists.Single(l => l.Id == "departure_change");
    session.Start(current);
    session.SetTiming("");
    Check(session.Offer is null && session.Engine.Active && ReferenceEquals(session.Engine.Checklist, current),
        "changing timing did not preserve only the open list");
    Check(session.Scheduler.CompletedIds.Contains("before_start") && session.Phase.Phase == FlightPhase.Taxi,
        "lost completion or phase while changing timing");
});

Test("iFly switches: own positions are translated, the belts' AUTO says nothing", () =>
{
    var ifly = load.Profiles.First(p => p.Id == "ifly-737max");
    MsfsSignal S(string name) => ifly.Signals[name].Msfs!;
    Check(S("b737.beacon").Var.StartsWith("L:VC_") && S("b737.beacon").Translate(10) == 1 && S("b737.beacon").Translate(0) == 0, "beacon");
    Check(S("b737.signs").Translate(20) == 1 && S("b737.signs").Translate(0) == 0 && S("b737.signs").Translate(10) is null, "belts");
    Check(S("b737.landingLight").Translate(10) == 1 && S("b737.landingLight").Translate(0) == 0, "landing light");
    Check(new MsfsSignal { Offset = -1 }.Translate(2) == 1, "offset without a map");
});

Test("MSFS profiles read the gear in the unit that runs 0..1", () =>
{
    var wrong = load.Profiles.Where(p => p.Signals.TryGetValue(Sig.GearExtended, out var g) && g.Msfs is { } m &&
        m.Var == "GEAR TOTAL PCT EXTENDED" && m.Unit != "percent").Select(p => p.Id).ToList();
    Check(wrong.Count == 0, "wrong unit: " + string.Join(",", wrong));
});

Test("loading and Ready-to-fly screens do not count as flying; cockpit and outside views do", () =>
{
    foreach (var screen in new[] { 11, 12, 15, 16, 31 }) Check(CheckerenList.Sim.MsfsSource.IsLoadingScreen(screen), "not held: " + screen);
    foreach (var view in new[] { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 17, 24, 25, 26, 27 }) Check(!CheckerenList.Sim.MsfsSource.IsLoadingScreen(view), "held: " + view);
});

Test("a stand that is not a runway changes nothing", () =>
{
    var (session, _, _, _) = NewSession();
    var dark = new Dictionary<string, double>(parkedValues) { ["a32x.parkBrake"] = 1, [Sig.OnRunway] = 0 };
    int t = 0;
    Run(session, ref t, 20, dark);
    dark["a32x.seatBelts"] = 1;
    Run(session, ref t, 435, dark);
    Check(session.Engine.Active && session.Engine.Checklist!.Id == "cockpit_preparation", "cockpit preparation did not come");
    Check(!session.StartedWithEnginesRunning, "flagged");
});

Test("cold and dark at the gate: the briefing sentence starts Cockpit preparation, beacon queues Before start", () =>
{
    var (session, _, _, _) = NewSession();
    var dark = new Dictionary<string, double>(parkedValues) { ["a32x.parkBrake"] = 1 };
    int t = 0;
    Run(session, ref t, 30, dark);
    Check(!session.Engine.Active && session.Offer is null && session.Phase.Phase == FlightPhase.Parked, "early " + session.Phase.Phase);
    dark["a32x.seatBelts"] = 1;
    Run(session, ref t, 15, dark);
    Check(!session.Engine.Active && session.Offer is null, "seat belts alone must not read or offer yet");
    Check(session.FlowByVoice("departure briefing completed") == FlowResult.Started, "sentence did not start it");
    Run(session, ref t, 3, dark);
    dark["a32x.beacon"] = 1;
    Run(session, ref t, 8, dark);
    Check(session.Engine.Checklist!.Id == "cockpit_preparation" && session.Offer?.Id == "before_start", "interrupted or not queued");
    session.Engine.Stop();
    Run(session, ref t, 2, dark);
    Check(session.Engine.Active && session.Engine.Checklist!.Id == "before_start", "queued checklist did not follow");
});

Test("every list with a moment is ticked to start by itself until the pilot unticks it", () =>
{
    foreach (var profile in load.Profiles.Where(p => p.Id != "generic-manual"))
    {
        var unticked = profile.Checklists.Where(c => c.Trigger is { Phases.Count: > 0, AutoStart: false }).Select(c => c.Id).ToList();
        Check(unticked.Count == 0, profile.Id + " unticked: " + string.Join(",", unticked));
    }
    var (session, _, _, _) = NewSession();
    var dark = new Dictionary<string, double>(parkedValues) { ["a32x.parkBrake"] = 1 };
    int t = 0;
    Run(session, ref t, 20, dark);
    dark["a32x.seatBelts"] = 1;
    Run(session, ref t, 435, dark);
    Check(session.Engine.Active && session.Engine.Checklist!.Id == "cockpit_preparation", "ticked list did not start at its moment");
});

Test("reminder: with the box unticked it only says ready seven minutes after seat belts, and not once opened", () =>
{
    foreach (var openedFirst in new[] { false, true })
    {
        var unticked = new SessionChoices();
        unticked.AutoStart["fenix-a320|cockpit_preparation"] = false;
        var (session, speaker, _, _) = NewSession(unticked);
        var offered = new List<string>();
        session.Offered += l => offered.Add(l.Id);
        var dark = new Dictionary<string, double>(parkedValues) { ["a32x.parkBrake"] = 1 };
        int t = 0;
        Run(session, ref t, 20, dark);
        dark["a32x.seatBelts"] = 1;
        Run(session, ref t, 5, dark);
        if (openedFirst) { session.FlowByVoice("departure briefing completed"); Run(session, ref t, 2, dark); session.Engine.Stop(); }
        Run(session, ref t, 400, dark);
        Check(!offered.Contains("cockpit_preparation"), "reminded before seven minutes");
        Run(session, ref t, 30, dark);
        Check(offered.Contains("cockpit_preparation") != openedFirst, "reminder after opening=" + openedFirst + ": " + string.Join(",", offered));
        if (!openedFirst)
        {
            Check(!session.Engine.Active && speaker.Said.Contains("Cockpit preparation checklist ready."), "it read instead of reminding");
            Check(session.FlowByVoice("departure briefing completed") == FlowResult.Started && session.Offer is null, "sentence after the reminder");
        }
    }
});

Test("flow sentences never reread, never interrupt, and only count in their phase", () =>
{
    var (session, _, _, _) = NewSession();
    var v = new Dictionary<string, double>(parkedValues) { ["a32x.parkBrake"] = 1 };
    int t = 0;
    Run(session, ref t, 20, v);
    Check(session.FlowByVoice("parking flow completed") == FlowResult.NotNow, "parking before any flight");
    Check(session.FlowByVoice("last passenger left") == FlowResult.NotNow, "securing before any flight");
    Check(session.FlowByVoice("cabin report received") == FlowResult.NotNow, "cabin report at the cold gate");
    Check(session.FlowByVoice("checked") == FlowResult.NotAFlow, "an answer taken for a flow");
    // never rereads
    Check(session.FlowByVoice("departure briefing completed") == FlowResult.Started, "start");
    Run(session, ref t, 2, v);
    Check(session.FlowByVoice("departure briefing completed") == FlowResult.NotNow, "restarted the running list");
    session.Engine.Stop(); Run(session, ref t, 2, v);
    Check(session.FlowByVoice("departure briefing completed") == FlowResult.NotNow && !session.Engine.Active, "reread a list already opened");
    // never interrupts
    v[Sig.Engine1] = 1; v[Sig.Engine2] = 1; v["a32x.parkBrake"] = 0; v[Sig.GroundSpeed] = 12;
    Run(session, ref t, 20, v);
    Check(session.Phase.Phase == FlightPhase.Taxi, "phase " + session.Phase.Phase);
    session.ClearOffers();
    Check(session.FlowByVoice("cabin report received") == FlowResult.Started && session.Engine.Checklist!.Id == "taxi", "taxi by cabin report");
    Run(session, ref t, 2, v);
    Check(session.FlowByVoice("line up flow completed") == FlowResult.Queued && session.Engine.Checklist!.Id == "taxi", "interrupted Taxi");
    session.Engine.Stop(); Run(session, ref t, 2, v);
    Check(session.Engine.Active && session.Engine.Checklist!.Id == "line_up", "queued list did not follow");
});

Test("'cabin report received' means Landing in the air, and a list opened by it still expires", () =>
{
    var (session, _, _, _) = NewSession();
    var v = new Dictionary<string, double>(parkedValues)
    { [Sig.OnGround] = 0, [Sig.GroundSpeed] = 250, [Sig.Agl] = 6000, [Sig.Altitude] = 6300, [Sig.VerticalSpeed] = -1500, [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0 };
    int t = 0;
    Run(session, ref t, 20, v);
    session.Engine.Stop(); session.ClearOffers();
    Check(session.FlowByVoice("cabin report received") == FlowResult.Started && session.Engine.Checklist!.Id == "landing",
        "in the air: " + session.Phase.Phase + " " + session.Engine.Checklist?.Id);

    var (ground, _, _, _) = NewSession();
    var g = new Dictionary<string, double>(parkedValues) { [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0, [Sig.GroundSpeed] = 12 };
    int s = 0;
    Run(ground, ref s, 20, g);
    ground.Engine.Stop(); ground.ClearOffers();
    Check(ground.FlowNext() == FlowResult.Started && ground.Engine.Checklist!.Id is "after_start" or "taxi", "flow key");
    if (ground.Engine.Checklist!.Id == "after_start") { Run(ground, ref s, 2, g); ground.Engine.Stop(); Check(ground.FlowNext() == FlowResult.Started && ground.Engine.Checklist!.Id == "taxi", "flow key second press"); }
    foreach (var speed in new double[] { 45, 65, 85, 105, 125 }) { g[Sig.GroundSpeed] = speed; Run(ground, ref s, 2, g); }
    Check(ground.Phase.Phase == FlightPhase.Takeoff && !(ground.Engine.Active && ground.Engine.Checklist!.Id == "taxi"),
        "Taxi still open on the take-off roll: " + ground.Phase.Phase);
});

Test("long spoken responses match the intended checklist position only", () =>
{
    ChecklistItem Of(AircraftProfile profile, string id) => profile.Checklists.SelectMany(c => c.Items).First(i => i.Id == id);
    var boeing = load.Profiles.First(p => p.Id == "pmdg-737");
    foreach (var (profile, id, shortAnswer, longAnswer, wrong) in new[]
    {
        (fenix, "seat_belts", "on", "seat belts on", "seat belts off"),
        (fenix, "beacon", "on", "switch on", "switch off"),
        (boeing, "window_heat", "on", "window heat on", "window heat off"),
        (boeing, "window_heat_off", "off", "window heat off", "window heat on"),
        (boeing, "speedbrake", "armed", "speed brake armed", "arm"),
    })
    {
        var item = Of(profile, id);
        Check(VoiceCommands.Parse(longAnswer, item) == VoiceCommandKind.Confirm, longAnswer);
        Check(VoiceCommands.Parse(shortAnswer, item) == VoiceCommandKind.Confirm, shortAnswer);
        Check(VoiceCommands.Parse(wrong, item) != VoiceCommandKind.Confirm && VoiceCommands.Parse("ah", item) != VoiceCommandKind.Confirm, wrong);
        Check(VoiceCommands.Parse("repeat", item) == VoiceCommandKind.Repeat, "repeat command was shadowed");
        Check(!VoiceCommands.ParseFlow(longAnswer, profile).Any(), "answer collides with a flow command");
    }
});

Test("Fenix radar requires PWS for On and advises only for Off", () =>
{
    ChecklistItem Item(AircraftProfile profile, string id) => profile.Checklists.SelectMany(c => c.Items).Single(i => i.Id == id);
    const string pws = "a32x.pws";
    var on = Item(fenix, "radar_on");
    var off = Item(fenix, "radar_off");
    Check(on.Verify!.SignalNames().Contains(pws) && !off.Verify!.SignalNames().Contains(pws), "wrong radar verification inputs");
    var generic = load.Profiles.First(p => p.Id == "a32x-generic");
    Check(Item(generic, "radar_on").Verify?.SignalNames().Contains(pws) != true, "generic A32X now requires Fenix PWS");
    var memory = new SignalMemory();
    var verifier = new Verifier(new MemoryTrustStore(), memory);
    Snapshot Sample(double radar, double windshear) => new()
    {
        Connected = true, Sim = SimKind.Msfs2024, Session = "fenix-pws", Time = epoch,
        Signals = new Dictionary<string, SignalSample> { ["a32x.radar"] = new(radar, epoch), [pws] = new(windshear, epoch) }
    };
    var zero = Sample(2, 0);
    memory.Observe(zero, epoch);
    Check(verifier.Evaluate(fenix, on.Verify!, zero, epoch).State == CheckState.Unknown &&
          verifier.EvaluateReading(fenix, on.Verify!, zero, epoch) == CheckState.Unknown, "unseen PWS zero was treated as Off");
    var running = Sample(2, 1);
    memory.Observe(running, epoch);
    Check(verifier.Evaluate(fenix, on.Verify!, running, epoch).State == CheckState.Met &&
          verifier.Evaluate(fenix, on.Verify!, zero, epoch).State == CheckState.NotMet, "PWS did not affect On after live observation");
    var parking = Sample(1, 1);
    Check(verifier.Evaluate(fenix, off.Verify!, parking, epoch).State == CheckState.Met, "PWS prevented radar Off");
    var engine = new CopilotEngine(new FakeSpeaker(), verifier);
    engine.SetMode(CopilotMode.Manual);
    engine.SetProfile(fenix);
    engine.Start(new ChecklistDefinition { Id = "radar_test", Items = [off] });
    for (int second = 0; second < 4; second++) engine.Tick(parking with { Replay = true }, epoch.AddSeconds(second));
    Check(engine.Advisory == "a32x.pws=1", "PWS AUTO advisory was missing");
    Check(engine.Confirm(false, epoch.AddSeconds(4)) && engine.State == RunState.Completed, "advisory blocked confirmation");
});

Test("the two answers Tandir added are accepted", () =>
{
    ChecklistItem Of(string id) => fenix.Checklists.SelectMany(c => c.Items).First(i => i.Id == id);
    Check(VoiceCommands.Parse("checked balanced", Of("fuel_quantity")) == VoiceCommandKind.Confirm, "fuel");
    Check(VoiceCommands.Parse("on and auto", Of("radar_on")) == VoiceCommandKind.Confirm, "radar");
    Check(VoiceCommands.Parse("on and auto", Of("radar_off")) != VoiceCommandKind.Confirm, "radar off took 'on and auto'");
});

Test("rejected take-off returns to taxi", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Feed(engine, log, ref t, 5, _ => Flight(true, 12));
    Feed(engine, log, ref t, 10, i => Flight(true, 20 + i * 12));
    Check(engine.Phase == FlightPhase.Takeoff, "no take-off roll: " + engine.Phase);
    Feed(engine, log, ref t, 15, i => Flight(true, Math.Max(5, 110 - i * 15)));
    Check(engine.Phase == FlightPhase.Taxi && log.Any(e => e.Kind == PhaseEventKind.RejectedTakeoff), "phase " + engine.Phase);
});

Test("short bounce does not count as flight", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Feed(engine, log, ref t, 5, _ => Flight(true, 12));
    Feed(engine, log, ref t, 2, _ => Flight(false, 80, 5, 100));
    Feed(engine, log, ref t, 3, _ => Flight(true, 20));
    Check(!engine.HasFlown, "bounce counted as flight");
});

void ToFinal(PhaseEngine engine, List<PhaseEvent> log, ref int t)
{
    Feed(engine, log, ref t, 5, _ => Flight(false, 160, 2000, -700, 2300));
    var withGear = Flight(false, 140, 300, -700, 600); withGear[Sig.GearHandle] = 1;
    Feed(engine, log, ref t, 10, _ => withGear);
}

Test("touch-and-go goes back to take-off without ending the leg", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    ToFinal(engine, log, ref t);
    Check(engine.Phase == FlightPhase.Landing, "not landing: " + engine.Phase);
    Feed(engine, log, ref t, 4, i => Flight(true, 120 - i * 2));
    Feed(engine, log, ref t, 10, i => Flight(true, 112 + i * 4));
    Feed(engine, log, ref t, 8, _ => Flight(false, 160, 300, 1800, 600));
    Check(log.Any(e => e.Kind == PhaseEventKind.TouchAndGo), "no touch-and-go");
    Check(!log.Any(e => e.Kind == PhaseEventKind.NewLeg) && !log.Any(e => e.To == FlightPhase.AfterLanding), "treated as full landing");
});

Test("touch-and-go starts a fresh climb profile: a shallow sink with gear/flaps out is not an Approach", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Feed(engine, log, ref t, 5, _ => Flight(true, 12));
    Feed(engine, log, ref t, 10, i => Flight(true, 20 + i * 12));
    // Climb above 3000 ft AGL so the first leg has a tall climb profile.
    Feed(engine, log, ref t, 10, i => Flight(false, 160, 3400 + i * 20, 1000, 3700 + i * 20));
    Check(engine.Phase == FlightPhase.Climb, "no climb: " + engine.Phase);
    ToFinal(engine, log, ref t);
    var shortFinal = Flight(false, 140, 300, -700, 600); shortFinal[Sig.GearHandle] = 1;
    Feed(engine, log, ref t, 8, _ => shortFinal);
    Check(engine.Phase == FlightPhase.Landing, "not landing: " + engine.Phase);
    Feed(engine, log, ref t, 4, i => Flight(true, 120 - i * 2));
    Feed(engine, log, ref t, 10, i => Flight(true, 112 + i * 4));
    Feed(engine, log, ref t, 8, _ => Flight(false, 160, 300, 1800, 600));
    Check(log.Any(e => e.Kind == PhaseEventKind.TouchAndGo), "no touch-and-go");
    Feed(engine, log, ref t, 8, _ => Flight(false, 160, 1700, 1500, 2000));
    Check(engine.Phase == FlightPhase.Climb, "no climb after touch-and-go: " + engine.Phase);
    int after = log.Count;
    for (int i = 0; i < 20; i++)
    {
        var f = Flight(false, 175, 1600 - i * 5, -400, 1900 - i * 5);
        f[Sig.GearHandle] = 1; f[Sig.FlapsHandle] = 2;
        Feed(engine, log, ref t, 1, _ => f);
    }
    Check(engine.Phase == FlightPhase.Climb, "early sink after touch-and-go changed the phase: " + engine.Phase);
    Check(!log.Skip(after).Any(e => e.To == FlightPhase.Approach), "Approach read after touch-and-go");
});

Test("go-around is detected", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    ToFinal(engine, log, ref t);
    Feed(engine, log, ref t, 8, i => Flight(false, 160, 400 + i * 40, 2000, 700 + i * 40));
    Check(engine.Phase == FlightPhase.Climb && log.Any(e => e.Kind == PhaseEventKind.GoAround), "phase " + engine.Phase);
});

// ---------------- pushback and waiting checklists (v0.3.3) ----------------
Snapshot Fsl(int second, Dictionary<string, double> values)
{
    var time = epoch.AddSeconds(second);
    return new Snapshot
    {
        Time = time, Connected = true, Sim = SimKind.Msfs2020, Session = "s1",
        Aircraft = new("Aerosoft A321", @"SimObjects\Airplanes\Aerosoft_A321\aircraft.cfg"),
        Signals = values.ToDictionary(x => x.Key, x => new SignalSample(x.Value, time))
    };
}

// An add-on pushback that never sets PUSHBACK STATE, engines started while rolling.
(List<FlightPhase> Phases, List<string> Read, CopilotSession Session, Dictionary<string, double> V, Action<int> Go) AddOnPush(double speed, double? ahead)
{
    var (session, _, _, _) = NewSession();
    var v = new Dictionary<string, double>(parkedValues)
    {
        [Sig.ParkBrake] = 1, ["eng1Running"] = 0, ["eng2Running"] = 0, ["a32x.apuBleed"] = 0, ["a32x.gearLever"] = 1,
        ["a32x.flaps"] = 0, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0
    };
    var phases = new List<FlightPhase>(); var read = new List<string>(); ChecklistDefinition? open = null; int t = 0;
    void Go(int seconds)
    {
        for (int i = 0; i < seconds; i++, t++)
        {
            session.Tick(Fsl(t, v), epoch.AddSeconds(t));
            if (phases.Count == 0 || phases[^1] != session.Phase.Phase) phases.Add(session.Phase.Phase);
            if (session.Engine.Active && !ReferenceEquals(open, session.Engine.Checklist)) { open = session.Engine.Checklist; read.Add(open!.Id); }
            if (session.Engine.Active && t % 4 == 0 && session.Engine.Current is { } c)
                session.Command(VoiceCommandKind.Confirm, false, epoch.AddSeconds(t), c.Item.Options.FirstOrDefault()?.Response ?? "checked");
        }
    }
    Go(15);
    v["a32x.beacon"] = 1; v["a32x.apuBleed"] = 1; Go(40);
    v[Sig.ParkBrake] = v["a32x.parkBrake"] = 0; v[Sig.GroundSpeed] = speed; if (ahead is { } a) v[Sig.ForwardSpeed] = a; Go(10);
    v[Sig.Engine1] = v[Sig.Engine2] = v["eng1Running"] = v["eng2Running"] = 1; Go(50);
    return (phases, read, session, v, Go);
}

foreach (var (label, ahead) in new (string, double?)[] { ("with direction", -6d), ("without direction", null) })
    Test("add-on pushback at 6 kt with engines starting is not taxi, " + label, () =>
    {
        var run = AddOnPush(6, ahead);
        Check(run.Session.Profile?.Id == "a32x-generic", "profile " + run.Session.Profile?.Id);
        Check(run.Session.Phase.Phase == FlightPhase.Pushback, "phases: " + string.Join(">", run.Phases));
        run.V[Sig.GroundSpeed] = 0; if (ahead is not null) run.V[Sig.ForwardSpeed] = 0;
        run.V[Sig.ParkBrake] = run.V["a32x.parkBrake"] = 1; run.Go(10);
        run.V["a32x.apuBleed"] = 0; run.Go(100);
        Check(!run.Phases.Contains(FlightPhase.Taxi) && !run.Read.Contains("taxi"), "taxi before moving off: " + string.Join(">", run.Phases));
        Check(run.Read.Contains("after_start"), "after start missing: " + string.Join(",", run.Read));
        run.V[Sig.ParkBrake] = run.V["a32x.parkBrake"] = 0; run.V[Sig.GroundSpeed] = 12;
        if (ahead is not null) run.V[Sig.ForwardSpeed] = 12;
        run.Go(80);
        Check(run.Session.Phase.Phase == FlightPhase.Taxi && run.Read.Contains("taxi"), "the real taxi was lost: " + string.Join(">", run.Phases) + " / " + string.Join(",", run.Read));
    });

Test("rolling backwards takes a wrong taxi back to pushback, and a push that resumes after a stop stays a push", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Dictionary<string, double> Ground(double gs, double ahead) { var v = Flight(true, gs); v[Sig.ForwardSpeed] = ahead; return v; }
    Feed(engine, log, ref t, 12, _ => Ground(0, 0));
    Feed(engine, log, ref t, 12, _ => Ground(5, 5));
    Check(engine.Phase == FlightPhase.Taxi, "forward roll is taxi: " + engine.Phase);
    Feed(engine, log, ref t, 5, _ => Ground(4, -4));
    Check(engine.Phase == FlightPhase.Pushback, "backwards: " + engine.Phase);
    Feed(engine, log, ref t, 8, _ => Ground(0, 0));
    Feed(engine, log, ref t, 10, _ => Ground(5, -5));
    Check(engine.Phase == FlightPhase.Pushback, "second half of the push: " + engine.Phase);
});

Test("one unreadable engine is not a stopped engine", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Feed(engine, log, ref t, 12, _ => Flight(true, 12));
    Feed(engine, log, ref t, 40, _ => { var v = Flight(true, 0); v[Sig.Engine1] = 0; v.Remove(Sig.Engine2); return v; });
    Check(engine.Phase == FlightPhase.Taxi, "left taxi on half the engine data: " + engine.Phase);
});

Test("a time-based checklist that waited its turn leaves quiet time first; a reported flow does not wait", () =>
{
    foreach (bool reported in new[] { false, true })
    {
        var (session, _, _, _) = NewSession();
        var v = new Dictionary<string, double>(parkedValues) { [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0, [Sig.GroundSpeed] = 12 };
        int t = 0;
        Run(session, ref t, 12, parkedValues);   // cold at the gate: departure lists stay armed
        Run(session, ref t, 12, v);
        session.Engine.Stop(); session.ClearOffers();
        session.Start(fenix.Checklists.First(c => c.Id == "departure_change"));
        if (reported) Check(session.FlowByVoice("cabin report received") == FlowResult.Queued, "not queued");
        Run(session, ref t, 70, v);
        Check(session.Engine.Checklist!.Id == "departure_change", "interrupted");
        session.Engine.Stop(); Run(session, ref t, 3, v);
        if (reported) { Check(session.Engine.Active && session.Engine.Checklist!.Id == "taxi", "reported flow waited"); continue; }
        Check(!session.Engine.Active, "read straight after the previous list");
        Run(session, ref t, 40, v);
        Check(!session.Engine.Active, "read too soon");
        Run(session, ref t, 25, v);
        Check(session.Engine.Active && session.Engine.Checklist!.Id == "taxi", "never read: " + session.Engine.Checklist?.Id);
    }
});

Test("two flows reported during one checklist are read in the order given; dismissing one frees it again", () =>
{
    var (session, _, _, _) = NewSession();
    var v = new Dictionary<string, double>(parkedValues) { [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0, [Sig.GroundSpeed] = 12 };
    int t = 0;
    Run(session, ref t, 20, v);
    session.Engine.Stop(); session.ClearOffers();
    session.Start(fenix.Checklists.First(c => c.Id == "departure_change"));
    Check(session.FlowByVoice("hand signal received") == FlowResult.Queued, "first");
    Check(session.FlowByVoice("cabin report received") == FlowResult.Queued, "second");
    Check(session.Offer!.Id == "after_start", "order reversed: " + session.Offer.Id);
    session.DismissOffer();
    Check(session.FlowByVoice("hand signal received") == FlowResult.Queued, "stuck after dismissing");
});

Test("the flow key cannot report After start while the engines are off", () =>
{
    var run = AddOnPush(3.5, -3.5);
    run.V[Sig.Engine1] = run.V[Sig.Engine2] = run.V["eng1Running"] = run.V["eng2Running"] = 0; run.Go(5);
    Check(run.Session.Phase.Phase == FlightPhase.Pushback && !run.Session.FlowsNow.Any(l => l.Id == "after_start"), "offered with engines off");
});

Test("after landing cannot be reported before touchdown", () =>
{
    var (session, _, _, _) = NewSession();
    var v = new Dictionary<string, double>(parkedValues)
    { [Sig.OnGround] = 0, [Sig.GroundSpeed] = 140, [Sig.Agl] = 300, [Sig.Altitude] = 600, [Sig.VerticalSpeed] = -700, [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.gearLever"] = 1, [Sig.GearHandle] = 1, ["a32x.parkBrake"] = 0 };
    int t = 0;
    Run(session, ref t, 40, v);
    Check(session.Phase.Phase == FlightPhase.Landing, "phase " + session.Phase.Phase);
    Check(!session.FlowsNow.Any(l => l.Id == "after_landing"), "after landing offered in the air");
});

Test("second leg staying below ten thousand feet still gets its Approach checklist", () =>
{
    var (verifier, _, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(fenix);
    var ready = new List<string>();
    int t = 0;
    void At(FlightPhase phase, double agl, int seconds, params PhaseEvent[] events)
    {
        for (int i = 0; i < seconds; i++, t++)
            ready.AddRange(scheduler.Process(Live(t, new() { [Sig.Agl] = agl }), phase, i == 0 ? events : [], epoch.AddSeconds(t)).Ready.Select(l => l.Id));
    }
    At(FlightPhase.Parked, 0, 3, new PhaseEvent(PhaseEventKind.NewLeg, FlightPhase.AfterLanding, FlightPhase.Parked));
    At(FlightPhase.Takeoff, 100, 3, new PhaseEvent(PhaseEventKind.Changed, FlightPhase.Taxi, FlightPhase.Takeoff));
    At(FlightPhase.Climb, 3000, 10);
    At(FlightPhase.Approach, 2500, 10);
    Check(ready.Contains("approach"), "approach never came: " + string.Join(",", ready));
});

Test("a forward speed stuck at zero is ignored: taxi is still recognised", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Dictionary<string, double> Ground(double gs) { var v = Flight(true, gs); v[Sig.ForwardSpeed] = 0; return v; }
    Feed(engine, log, ref t, 12, _ => Ground(0));
    Feed(engine, log, ref t, 15, _ => Ground(12));
    Check(engine.Phase == FlightPhase.Taxi, "stuck zero blocked taxi: " + engine.Phase);
});

Test("after a push without a full stop, a lasting roll forwards becomes taxi but a short pull does not", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Dictionary<string, double> Ground(double gs, double ahead) { var v = Flight(true, gs); v[Sig.ForwardSpeed] = ahead; return v; }
    Feed(engine, log, ref t, 12, _ => Ground(0, 0));
    Feed(engine, log, ref t, 10, _ => Ground(4, -4));
    Check(engine.Phase == FlightPhase.Pushback, "push: " + engine.Phase);
    Feed(engine, log, ref t, 12, _ => Ground(4, 4));
    Check(engine.Phase == FlightPhase.Pushback, "short pull forward taken for taxi: " + engine.Phase);
    Feed(engine, log, ref t, 14, _ => Ground(7, 7));
    Check(engine.Phase == FlightPhase.Taxi, "lasting roll not taken for taxi: " + engine.Phase);
});

Test("dropping a waiting After landing keeps Parking and Securing alive", () =>
{
    var (verifier, _, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(fenix);
    scheduler.MarkFired("after_landing");
    scheduler.Withdraw("after_landing");
    Check(scheduler.State("after_landing") == OfferState.Fired, "the chain's first link was removed");
    scheduler.MarkFired("approach");
    scheduler.Withdraw("approach");
    Check(scheduler.State("approach") == OfferState.Waiting, "an ordinary list was not armed again");
});

// v0.3.3 deleted a waiting Taxi checklist, without a word, as soon as the landing lights opened Line up.
foreach (var (label, lightsWhileReading, lightsAfter) in new[]
{
    ("15 s after the list in front ends", false, 15), ("45 s after the list in front ends", false, 45), ("while the list in front is still open", true, 0)
})
    Test("Taxi waiting its turn is read before Line up, never dropped: landing lights " + label, () =>
    {
        var (session, _, _, _) = NewSession();
        var v = new Dictionary<string, double>(parkedValues)
        { [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0, [Sig.GroundSpeed] = 12, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0 };
        var read = new List<string>(); ChecklistDefinition? open = null; int t = 0;
        void Go(int seconds)
        {
            for (int i = 0; i < seconds; i++)
            {
                Run(session, ref t, 1, v);
                if (session.Engine.Active && !ReferenceEquals(open, session.Engine.Checklist)) { open = session.Engine.Checklist; read.Add(open!.Id); }
            }
        }
        Run(session, ref t, 12, parkedValues);
        Go(12);
        session.Engine.Stop(); session.ClearOffers(); read.Clear(); open = null;
        session.Start(fenix.Checklists.First(c => c.Id == "departure_change"));
        Go(75);                                                   // Taxi becomes ready and waits behind it
        Check(session.Offer?.Id == "taxi", "taxi is not waiting: " + session.Offer?.Id);
        void Lights() { v["a32x.landingL"] = 1; v["a32x.landingR"] = 1; }
        if (lightsWhileReading) { Lights(); Go(5); }
        session.Engine.Stop();
        if (!lightsWhileReading) { Go(lightsAfter); Lights(); }
        Go(8);
        Check(session.Engine.Active && session.Engine.Checklist!.Id == "taxi", "taxi not read first: " + string.Join(",", read));
        session.Engine.Stop(); Go(8);
        Check(session.Engine.Active && session.Engine.Checklist!.Id == "line_up", "line up did not follow: " + string.Join(",", read));
    });

// ---------------- Landing after a go-around or a restart (v0.3.5) ----------------
// An airborne A320 flown through the real session. Every list that opens is noted and then closed by the "pilot".
(CopilotSession Session, List<string> Read, Action<bool> Gear, Action<double, double, int> Fly, Func<bool, bool> Answering) Airliner(double agl, double vs, bool gearDown)
{
    var (session, _, _, _) = NewSession();
    var v = new Dictionary<string, double>(parkedValues)
    {
        [Sig.OnGround] = 0, [Sig.GroundSpeed] = 160, [Sig.Agl] = agl, [Sig.Altitude] = agl + 300, [Sig.VerticalSpeed] = vs,
        [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0, ["a32x.seatBelts"] = 1, [Sig.GearHandle] = 0, ["a32x.gearLever"] = 0, ["std.gearExtended"] = 0
    };
    var read = new List<string>(); ChecklistDefinition? open = null; int t = 0; bool answering = true;
    void Gear(bool down) { v[Sig.GearHandle] = v["a32x.gearLever"] = v["std.gearExtended"] = down ? 1 : 0; }
    Gear(gearDown);
    // Flies to a height at the given vertical speed, then holds it for the extra seconds.
    void Fly(double toAgl, double rate, int hold)
    {
        int moving = rate == 0 ? 0 : (int)Math.Ceiling(Math.Abs(toAgl - v[Sig.Agl]) / Math.Abs(rate) * 60);
        for (int i = 0; i < moving + hold; i++)
        {
            double step = i < moving ? rate : 0;
            v[Sig.VerticalSpeed] = step;
            v[Sig.Agl] += step / 60; v[Sig.Altitude] = v[Sig.Agl] + 300;
            Run(session, ref t, 1, v);
            if (session.Engine.Active && !ReferenceEquals(open, session.Engine.Checklist)) { open = session.Engine.Checklist; read.Add(open!.Id); }
            else if (session.Engine.Active && answering && t % 3 == 0) { session.Engine.Stop(); open = null; }
            if (!session.Engine.Active) open = null;
        }
    }
    return (session, read, Gear, Fly, on => answering = on);
}

foreach (bool leftOpen in new[] { false, true })
{
    Test("go-around with the gear left down: Approach and Landing come again, in that order" + (leftOpen ? ", also when Landing was left open" : ""), () =>
    {
        var a = Airliner(6000, -1500, false);
        a.Fly(2200, -900, 10); a.Gear(true);
        if (leftOpen) a.Answering(false);
        a.Fly(800, -700, 5);
        Check(a.Read.SequenceEqual(["approach", "landing"]), "first approach: " + string.Join(",", a.Read));
        a.Read.Clear();
        a.Fly(3000, 2000, 0);
        Check(a.Session.Phase.Phase == FlightPhase.Climb, "no go-around: " + a.Session.Phase.Phase);
        Check(!(a.Session.Engine.Active && a.Session.Engine.Checklist!.Id == "landing") && !a.Read.Contains("landing"),
            "the first approach's Landing is still open, or opened while climbing away");
        a.Answering(true);
        a.Fly(3000, 0, 40); a.Fly(900, -700, 20);
        Check(a.Read.SequenceEqual(["approach", "landing"]), "second approach: " + string.Join(",", a.Read));
    });
}

Test("go-around with the gear raised: Landing waits for the gear, also if it was left open", () =>
{
    var a = Airliner(6000, -1500, false);
    a.Fly(2200, -900, 10); a.Answering(false); a.Gear(true); a.Fly(800, -700, 5); a.Read.Clear();
    a.Fly(1000, 2000, 0); a.Gear(false); a.Fly(3000, 2000, 40);
    Check(!a.Session.Engine.Active || a.Session.Engine.Checklist!.Id != "landing", "stale Landing still open");
    a.Answering(true); a.Fly(2200, -700, 20);
    Check(!a.Read.Contains("landing"), "Landing before the gear: " + string.Join(",", a.Read));
    a.Gear(true); a.Fly(900, -700, 15);
    Check(a.Read.SequenceEqual(["approach", "landing"]), "second approach: " + string.Join(",", a.Read));
});

Test("a gentle go-around (650 fpm) is a go-around: both lists come again", () =>
{
    var a = Airliner(6000, -1500, false);
    a.Fly(2200, -900, 10); a.Gear(true); a.Fly(800, -700, 5); a.Read.Clear();
    a.Fly(1000, 650, 0); a.Gear(false); a.Fly(2500, 650, 40);
    Check(a.Session.Phase.Phase == FlightPhase.Climb, "not noticed: " + a.Session.Phase.Phase);
    a.Fly(2100, -700, 5); a.Gear(true); a.Fly(900, -700, 20);
    Check(a.Read.SequenceEqual(["approach", "landing"]), "second approach: " + string.Join(",", a.Read));
});

Test("a short level-off or small climb on approach is not a go-around", () =>
{
    var a = Airliner(6000, -1500, false);
    a.Fly(2200, -900, 10); a.Gear(true); a.Fly(1500, -700, 30); a.Read.Clear();
    a.Fly(1750, 600, 20); a.Fly(900, -700, 10);
    Check(a.Session.Phase.Phase != FlightPhase.Climb && a.Read.Count == 0, "taken for a go-around: " + a.Session.Phase.Phase + " " + string.Join(",", a.Read));
});

Test("app started again on approach with the gear already down: Approach, then Landing", () =>
{
    var a = Airliner(2400, -700, true);
    a.Fly(900, -700, 15);
    Check(a.Read.SequenceEqual(["approach", "landing"]), "read: " + string.Join(",", a.Read));
});

Test("app started just after take-off with the gear still down does not read Landing", () =>
{
    var a = Airliner(700, 2200, true);
    a.Fly(1600, 2200, 0); a.Gear(false); a.Fly(6000, 2200, 40);
    Check(!a.Read.Contains("landing"), "read: " + string.Join(",", a.Read));
});

// ---------------- picking the arrival back up after a restart (v0.3.6) ----------------
// The app flies the example flight, dies at one moment, and a new session is started 20 seconds later.
(List<string> Read, CopilotSession Session, FlightState? Saved) Restarted(int diedAt, Func<FlightState, FlightState>? tamper = null,
    int gap = 20, int until = 1290, Action<int, Dictionary<string, double>>? cockpit = null, int diedKeepsOpenFrom = 4, int nameless = 0)
{
    var script = ReplayScript.Load(Path.Combine(root, "samples", "fenix-tam-ucus.json"));
    Snapshot At(int second)
    {
        var time = epoch.AddSeconds(second);
        var values = script.At(second);
        cockpit?.Invoke(second, values);
        return new Snapshot
        {
            Time = time, Connected = true, Replay = true, Sim = SimKind.Msfs2024, Session = "run",
            Aircraft = new(script.Aircraft.Title, script.Aircraft.Path),
            Signals = values.ToDictionary(x => x.Key, x => new SignalSample(x.Value, time))
        };
    }
    void Pilot(CopilotSession s, int second)
    {
        if (second % 2 == 0 && s.Engine.Current is { } c)
        {
            if (!c.Readable) s.Command(VoiceCommandKind.Confirm, false, epoch.AddSeconds(second));
            else if (second % 12 == 0) s.Command(VoiceCommandKind.Skip, false, epoch.AddSeconds(second));
        }
    }
    var (first, _, _, _) = NewSession();
    FlightState? saved = null;
    for (int second = 0; second <= diedAt; second++)
    {
        first.Tick(At(second), epoch.AddSeconds(second));
        if (second < diedAt - diedKeepsOpenFrom) Pilot(first, second);
        saved = first.Capture() ?? saved;
    }
    var (again, _, _, _) = NewSession();
    if (saved is not null) again.Remember(tamper is null ? saved : tamper(saved));
    var read = new List<string>(); ChecklistDefinition? open = null;
    for (int second = diedAt + gap; second <= until + gap; second++)
    {
        var snapshot = At(second) with { Session = "second" };
        // The simulator tells who the aircraft is a little after the first readings.
        if (second < diedAt + gap + nameless) snapshot = snapshot with { Aircraft = AircraftIdentity.None };
        again.Tick(snapshot, epoch.AddSeconds(second));
        if (again.Engine.Active && !ReferenceEquals(open, again.Engine.Checklist)) { open = again.Engine.Checklist; read.Add(open!.Id); }
        Pilot(again, second);
    }
    return (read, again, saved);
}

Test("restarted just before touchdown: After landing and Parking still come", () =>
{
    var r = Restarted(1093);
    Check(r.Saved is { HasFlown: true }, "nothing saved in flight");
    Check(r.Read.SequenceEqual(["after_landing", "parking"]), "read: " + string.Join(",", r.Read));
});

Test("restarted while taxiing in: the arrival lists come, and departure flows are not offered", () =>
{
    var r = Restarted(1170);
    Check(r.Read.Contains("parking") && !r.Read.Contains("approach") && !r.Read.Contains("landing"), "read: " + string.Join(",", r.Read));
    var (early, _, _) = Restarted(1170, until: 1180);
    Check(!early.Contains("after_start") && !early.Contains("taxi"), "departure list after landing: " + string.Join(",", early));
});

Test("restarted at the stand with Parking half done: Parking is read again, nothing finished is repeated", () =>
{
    var r = Restarted(1240, diedKeepsOpenFrom: 12);
    Check(r.Saved is { Open: "parking" }, "open list not saved: " + r.Saved?.Open + " " + string.Join(",", r.Saved?.Completed ?? []));
    Check(r.Read.SequenceEqual(["parking"]), "read: " + string.Join(",", r.Read));
});

Test("restarted at the stand after shutdown during taxi-in: After landing, then Parking", () =>
{
    var r = Restarted(1140, gap: 110);          // gone from the roll-out until the engines are off at the stand
    Check(r.Read.SequenceEqual(["after_landing", "parking"]), "read: " + string.Join(",", r.Read));
});

Test("restarted after Parking was finished: only Securing is left", () =>
{
    var r = Restarted(1285, until: 2300, cockpit: (second, v) => { v["a32x.bat1"] = 1; v["a32x.bat2"] = 1; }, diedKeepsOpenFrom: 0);
    Check(r.Saved is not null && r.Saved.Completed.Contains("parking"), "parking not saved as done: " + string.Join(",", r.Saved?.Completed ?? []));
    Check(r.Read.SequenceEqual(["securing"]), "read: " + string.Join(",", r.Read));
});

Test("a saved flight is ignored when it is old, elsewhere, another aircraft or example data", () =>
{
    foreach (var (label, tamper) in new (string, Func<FlightState, FlightState>)[]
    {
        ("old", s => s with { Saved = s.Saved.AddMinutes(-25) }), ("far away", s => s with { Latitude = s.Latitude + 1 }),
        ("another aircraft", s => s with { Aircraft = "msfs2024|other" }), ("another profile", s => s with { Profile = "a32x-generic" }),
        ("saved from example data", s => s with { Replay = false })
    })
    {
        var r = Restarted(1093, tamper);
        Check(r.Read.Count == 0 && !r.Session.Scheduler.Arrived, label + " was used: " + string.Join(",", r.Read));
    }
});

Test("nothing is saved before the first take-off, and an airborne restart is unchanged", () =>
{
    Check(Restarted(150, until: 150).Saved is null, "saved during the departure");
});

Test("restarted in the air: finished lists are not read again, a half-read one is", () =>
{
    var done = Restarted(960, diedKeepsOpenFrom: 0);
    Check(done.Saved!.Completed.Contains("approach"), "approach not saved: " + string.Join(",", done.Saved.Completed));
    Check(!done.Read.Contains("approach"), "read the finished Approach again: " + string.Join(",", done.Read));
    Check(done.Read.Contains("after_landing") && done.Read.Contains("parking"), "arrival lost: " + string.Join(",", done.Read));
    var half = Restarted(715, diedKeepsOpenFrom: 8);
    Check(half.Saved!.Open == "approach" && half.Read.Take(1).SequenceEqual(["approach"]), $"half-read Approach: open={half.Saved.Open} read={string.Join(",", half.Read)}");
});

Test("undoing finished Before start removes completion and restores its open checklist after restart", () =>
{
    var (session, _, _, _) = NewSession();
    session.Engine.SetMode(CopilotMode.Manual);
    var airborne = new Dictionary<string, double>(parkedValues)
    {
        [Sig.OnGround] = 0, [Sig.Agl] = 13000, [Sig.Altitude] = 13300,
        [Sig.GroundSpeed] = 240, [Sig.Engine1] = 1, [Sig.Engine2] = 1
    };
    int t = 0;
    Run(session, ref t, 3, airborne);
    var before = fenix.Checklists.Single(l => l.Id == "before_start");
    var other = fenix.Checklists.Single(l => l.Id == "cockpit_preparation");
    void Finish(ChecklistDefinition list)
    {
        session.Start(list);
        foreach (var _ in list.Items)
        {
            Run(session, ref t, 2, airborne);
            if (!session.Engine.Confirm(false, epoch.AddSeconds(t))) session.Engine.Skip(epoch.AddSeconds(t));
        }
        Check(session.Engine.State == RunState.Completed, "did not finish " + list.Id);
        Run(session, ref t, 1, airborne);
    }
    Finish(other);
    Finish(before);
    session.Command(VoiceCommandKind.Undo, false, epoch.AddSeconds(t));
    var saved = session.Capture()!;
    Check(saved.Open.EndsWith(before.Id, StringComparison.Ordinal) && !saved.Completed.Contains(before.Id),
        "open checklist is still completed");
    Check(saved.Completed.Contains(other.Id), "unrelated completion lost");

    var (again, speaker, _, _) = NewSession();
    again.Engine.SetMode(CopilotMode.Manual);
    again.Remember(System.Text.Json.JsonSerializer.Deserialize<FlightState>(System.Text.Json.JsonSerializer.Serialize(saved)));
    Run(again, ref t, 14, airborne);
    Check(again.Engine.Checklist?.Id == before.Id && again.Engine.Active, "open Before start did not resume");
    Check(again.Scheduler.CompletedIds.Contains(other.Id), "unrelated completion was not restored");
    Check(again.Capture()!.Open == saved.Open, "another restart would lose the reopened checklist");
    for (int i = 0; i < before.Items.Count; i++)
    {
        Run(again, ref t, 2, airborne);
        if (!again.Engine.Confirm(false, epoch.AddSeconds(t))) again.Engine.Skip(epoch.AddSeconds(t));
    }
    Run(again, ref t, 1, airborne);
    Check(speaker.Lines.Any(line => line.Text == before.Items[^1].Challenge), "undone item was not read");
    Check(again.Capture()!.Completed.Contains(before.Id), "completion did not return");

    var (atStand, _, _, _) = NewSession();
    atStand.Remember(saved with { Arrived = true, HasFlown = false, Altitude = 300 });
    Run(atStand, ref t, 14, parkedValues);
    Check(atStand.Engine.Checklist?.Id == before.Id && atStand.Engine.Active, "open Before start did not resume at the stand");

    var after = fenix.Checklists.Single(l => l.Id == "after_landing");
    Finish(after);
    session.Command(VoiceCommandKind.Undo, false, epoch.AddSeconds(t));
    var (arrival, _, _, _) = NewSession();
    arrival.Remember(session.Capture()! with { Arrived = true, HasFlown = false, Altitude = 300, Completed = [] });
    Run(arrival, ref t, 14, parkedValues);
    Check(arrival.Engine.Checklist?.Id == after.Id && arrival.Offer?.Id != after.Id,
        "reopened After landing was also queued at the stand");
});

Test("undoing completion withdraws an unstarted AfterCompleted offer and preserves a previously opened dependent", () =>
{
    var profile = AircraftProfile.Parse("""
        {"id":"undo-test","name":"Undo test","match":[{"titleContains":["Fenix"]}],"checklists":[
        {"id":"first","title":"First","items":[{"id":"one","challenge":"One?","response":"Checked"}]},
        {"id":"second","title":"Second","trigger":{"phases":["Parked"],"holdSeconds":0,"afterChecklist":"first","afterCompleted":true},
         "items":[{"id":"two","challenge":"Two?","response":"Checked"}]}]}
        """);
    var (session, _, _, _) = NewSession();
    session.Profiles = [profile];
    session.Engine.SetMode(CopilotMode.Manual);
    int t = 0;
    Run(session, ref t, 12, parkedValues);
    void Finish()
    {
        Run(session, ref t, 2, parkedValues);
        session.Command(VoiceCommandKind.Confirm, false, epoch.AddSeconds(t));
        Check(session.Engine.State == RunState.Completed, "first did not complete");
        Run(session, ref t, 2, parkedValues);
    }
    session.Start(profile.Checklists[0]);
    Finish();
    Check(session.Offer?.Id == "second", "setup did not queue second");
    session.Command(VoiceCommandKind.Undo, false, epoch.AddSeconds(t));
    session.AcceptOffer();
    Run(session, ref t, 2, parkedValues);
    Check(session.Offer is null && session.Engine.Checklist?.Id == "first", "dependent started before fresh completion");
    Finish();
    session.AcceptOffer();
    Check(session.Engine.Active && session.Engine.Checklist?.Id == "second", "dependent did not start after fresh completion");
    session.Start(profile.Checklists[0]);
    Finish();
    session.Command(VoiceCommandKind.Undo, false, epoch.AddSeconds(t));
    Check(session.Scheduler.Done("second"), "previously opened dependent was rearmed or forgotten");
});

Test("read-only freezes during live disconnect and rereads the same item on reconnect", () =>
{
    var speaker = new FakeSpeaker();
    var engine = new CopilotEngine(speaker, NewVerifier().Item1);
    engine.SetProfile(fenix);
    engine.SetMode(CopilotMode.ReadOnly);
    var list = fenix.Checklists.First(l => l.Id == "before_start");
    engine.Start(list);
    for (int t = 0; t <= 6; t++)
    {
        var s = Live(t, parkedValues) with { Connected = t == 0 };
        engine.Tick(s, s.Time);
    }
    Check(engine.Index == 0 && engine.Items[0].Status == ItemStatus.Pending, "item advanced without live connection");
    for (int t = 7; t <= 11; t++)
    {
        var s = Live(t, parkedValues);
        engine.Tick(s, s.Time);
    }
    Check(speaker.Said.Count(l => l == list.Items[0].Challenge) == 2, "same item was not reread after reconnect");
    Check(engine.Items[0].Status == ItemStatus.ReadAloud, "item did not advance after reconnect");
});

Test("read-only requires both lines to play and distinguishes failure from interruption", () =>
{
    foreach (var outcome in new[] { SpeechPlayback.Failed, SpeechPlayback.Interrupted })
    {
        var speaker = new FakeSpeaker();
        var engine = new CopilotEngine(speaker, NewVerifier().Item1);
        engine.SetProfile(fenix);
        engine.SetMode(CopilotMode.ReadOnly);
        var list = fenix.Checklists.First(l => l.Id == "before_start");
        speaker.Playback = line => line.Text == list.Items[0].Challenge ? outcome : SpeechPlayback.Played;
        engine.Start(list);
        for (int t = 0; t < 5; t++)
        {
            var s = new Snapshot { Time = epoch.AddSeconds(t) };
            engine.Tick(s, s.Time);
        }
        Check(engine.Index == 0 && engine.Items[0].Status == ItemStatus.Pending, "unplayed question was marked as read");
        Check((engine.Message == "speech-error") == (outcome == SpeechPlayback.Failed), "wrong interruption outcome");
        if (outcome == SpeechPlayback.Interrupted)
            Check(engine.Message == "speech-interrupted", "interruption gave no retry message");
        speaker.Playback = _ => SpeechPlayback.Played;
        engine.Repeat();
        for (int t = 5; t <= 9; t++)
        {
            var s = new Snapshot { Time = epoch.AddSeconds(t) };
            engine.Tick(s, s.Time);
        }
        Check(engine.Items[0].Status == ItemStatus.ReadAloud, "repeat did not recover");
    }
});

Test("read-only stays frozen when a live manual run switches mode after disconnect", () =>
{
    var engine = new CopilotEngine(new FakeSpeaker(), NewVerifier().Item1);
    engine.SetProfile(fenix);
    engine.SetMode(CopilotMode.Manual);
    engine.Start(fenix.Checklists.First(l => l.Id == "before_start"));
    var live = Live(0, parkedValues);
    engine.Tick(live, live.Time);
    var offline = new Snapshot { Time = epoch.AddSeconds(1) };
    engine.Tick(offline, offline.Time);
    engine.SetMode(CopilotMode.ReadOnly);
    for (int t = 2; t <= 6; t++) engine.Tick(offline, epoch.AddSeconds(t));
    Check(engine.Items[0].Status == ItemStatus.Pending, "switching mode advanced a disconnected live run");
});

Test("manual confirmation rejects a paused live simulator but works offline and after resume", () =>
{
    var engine = new CopilotEngine(new FakeSpeaker(), NewVerifier().Item1);
    engine.SetProfile(fenix);
    engine.SetMode(CopilotMode.Manual);
    var list = fenix.Checklists.First(l => l.Id == "before_start");
    engine.Start(list);
    var offline = new Snapshot { Time = epoch };
    engine.Tick(offline, offline.Time);
    Check(engine.Confirm(false, epoch.AddSeconds(1)), "offline manual confirmation rejected");
    engine.Start(list);
    var live = Live(3, parkedValues);
    engine.Tick(live, live.Time);
    var paused = Live(4, parkedValues, paused: true);
    engine.Tick(paused, paused.Time);
    Check(!engine.Confirm(false, paused.Time) && engine.Index == 0 && engine.Message == "confirm-paused",
        "paused live confirmation was accepted or gave no explanation");
    live = Live(5, parkedValues);
    engine.Tick(live, live.Time);
    Check(engine.Confirm(false, live.Time) && engine.Index == 1, "manual confirmation failed after resume");
});

Test("a flight loaded again higher up is not a restart: its approach checklists are read", () =>
{
    var again = Restarted(960, s => s with { Altitude = s.Altitude - 1500 }, diedKeepsOpenFrom: 0);
    Check(again.Read.Take(2).SequenceEqual(["approach", "landing"]), "read: " + string.Join(",", again.Read));
    var late = Restarted(960, s => s with { Saved = s.Saved.AddMinutes(-12) }, diedKeepsOpenFrom: 0);
    Check(late.Read.Contains("approach"), "a 12 minute old airborne save was used");
});

Test("the pilot can report a go-around the app has not noticed, and correct a wrong phase", () =>
{
    var a = Airliner(6000, -1500, false);
    a.Fly(2200, -900, 10); a.Gear(true); a.Fly(900, -700, 5); a.Read.Clear();
    Check(a.Session.Phase.Phase is FlightPhase.Approach or FlightPhase.Landing, "phase " + a.Session.Phase.Phase);
    Check(a.Session.GoAround(), "refused");
    a.Fly(1500, 1500, 0);
    Check(a.Session.Phase.Phase == FlightPhase.Climb, "not climbing: " + a.Session.Phase.Phase);
    Check(!a.Session.GoAround(), "a second go-around while already climbing");
    a.Fly(2200, 0, 20); a.Fly(900, -700, 20);
    Check(a.Read.SequenceEqual(["approach", "landing"]), "second approach: " + string.Join(",", a.Read));

    var (ground, _, _, _) = NewSession();
    Check(!ground.SetPhase(FlightPhase.Taxi), "set before anything was known");
    var v = new Dictionary<string, double>(parkedValues) { [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0, [Sig.GroundSpeed] = 12 };
    int t = 0;
    Run(ground, ref t, 20, v);
    Check(ground.Phase.Phase == FlightPhase.Taxi && ground.SetPhase(FlightPhase.AfterLanding), "could not correct");
    Run(ground, ref t, 100, v);
    Check(ground.Phase.Phase == FlightPhase.AfterLanding && ground.Scheduler.Done("after_landing"), "arrival did not follow: " + ground.Phase.Phase);
});

Test("the saved flight survives an aircraft name that arrives a few seconds late", () =>
{
    var r = Restarted(1170, nameless: 4);
    Check(r.Session.Scheduler.Arrived && r.Read.Contains("parking"), "lost: " + r.Session.Phase.Phase + " " + string.Join(",", r.Read));
    var (early, _, _) = Restarted(1170, until: 1180, nameless: 4);
    Check(!early.Contains("after_start") && !early.Contains("taxi"), "departure list after landing: " + string.Join(",", early));
});

Test("hold is silent: speech stops and nothing is said; resume announces itself and asks the item again", () =>
{
    var (session, speaker, _, _) = NewSession();
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    session.Start(fenix.Checklists.First(c => c.Id == "before_start"));
    Run(session, ref t, 5, parkedValues);
    string asked = speaker.Said.Last(x => x.EndsWith('?'));
    int before = speaker.Said.Count;
    session.Command(VoiceCommandKind.Hold, false, epoch.AddSeconds(t));
    Run(session, ref t, 30, parkedValues);
    Check(session.Engine.State == RunState.Holding && speaker.Said.Count == before, "spoke while holding: " + string.Join(" / ", speaker.Said.Skip(before)));
    session.Command(VoiceCommandKind.Resume, false, epoch.AddSeconds(t));
    Run(session, ref t, 3, parkedValues);
    Check(speaker.Said.Skip(before).Take(2).SequenceEqual(["Resuming.", asked]), "after resume: " + string.Join(" / ", speaker.Said.Skip(before)));
});

// ---------------- honest approvals, Line up after Taxi, Parking with engines off (v0.3.8) ----------------
(CopilotSession Session, FakeSpeaker Speaker, List<HistoryEntry> History, Dictionary<string, double> V, Action<int> Go, Func<double> Seconds) AtItem(
    string listId, string itemId, string signal, double position)
{
    var (session, speaker, trust, history) = NewSession();
    var v = new Dictionary<string, double>(parkedValues) { [signal] = 2 };
    int t = 0;
    Run(session, ref t, 2, v);
    trust.Set(Verifier.TrustKey(session.Profile!, SimKind.Msfs2024, signal), true);
    v[signal] = position;
    Run(session, ref t, 1, v);
    session.Start(session.Profile!.Checklists.First(c => c.Id == listId));
    for (int guard = 0; guard < 20 && session.Engine.Current?.Item.Id != itemId; guard++) { Run(session, ref t, 2, v); session.Engine.Skip(epoch.AddSeconds(t)); }
    history.Clear();
    return (session, speaker, history, v, n => Run(session, ref t, n, v), () => t);
}

Test("several right positions: the app asks and waits, whatever the lever shows", () =>
{
    var a = AtItem("taxi", "flaps_setting", "a32x.flaps", 1);       // planned 2, lever left at 1+F
    int before = a.Speaker.Said.Count;
    a.Go(30);
    Check(a.Session.Engine.Current?.Item.Id == "flaps_setting" && a.History.Count == 0, "closed by itself");
    Check(!a.Speaker.Said.Skip(before).Any(x => x.StartsWith("Config")), "read the lever out: " + string.Join(" / ", a.Speaker.Said.Skip(before)));
    Check(!a.Session.Engine.Confirm(true, epoch.AddSeconds(a.Seconds()), "config two"), "planned answer accepted against the lever");
    Check(a.Speaker.Said.Last() == "Negative. Please check.", "no warning");
    a.V["a32x.flaps"] = 2; a.Go(5);
    Check(a.History.Count == 0, "closed without the pilot after the lever moved");
    Check(a.Session.Engine.Confirm(true, epoch.AddSeconds(a.Seconds()), "config two"), "matching answer refused");
    Check(a.History.Last() is { Status: "PilotVoice", Mismatch: false, NoData: false }, "history " + a.History.Last());
});

Test("checked gives pilot-only confirmation on an unresolved option and preserves a trusted contradiction", () =>
{
    var options = AtItem("taxi", "flaps_setting", "a32x.flaps", 1);
    options.V.Remove("a32x.flaps");
    options.Go(6);
    var item = options.Session.Engine.Current!;
    Check(options.Session.Engine.Confirm(true, epoch.AddSeconds(options.Seconds()), "checked"), "fallback did not advance");
    Check(item is { Option: null, Status: ItemStatus.PilotVoice, NoData: true }, "fallback claimed a verified position");

    var beacon = AtItem("before_start", "beacon", "a32x.beacon", 1);
    beacon.Session.Engine.SetMode(CopilotMode.Voice);
    beacon.V["a32x.beacon"] = 0;
    beacon.Go(5);
    Check(!beacon.Session.Engine.Confirm(true, epoch.AddSeconds(beacon.Seconds()), "checked"), "missing contradiction warning");
    beacon.Go(4);
    Check(!beacon.Session.Engine.Confirm(true, epoch.AddSeconds(beacon.Seconds()), "checked"), "trusted contradiction overridden by voice");
});

Test("an answer that matched the cockpit is re-opened if the lever moves before the list ends", () =>
{
    var a = AtItem("taxi", "flaps_setting", "a32x.flaps", 2);
    a.Go(4);
    Check(a.Session.Engine.Confirm(true, epoch.AddSeconds(a.Seconds()), "config two"), "refused");
    a.V["a32x.flaps"] = 1;
    for (int i = 0; i < 12 && !a.History.Any(h => h.Status == "Reopened"); i++) { a.Go(2); a.Session.Engine.Confirm(false, epoch.AddSeconds(a.Seconds())); }
    Check(a.History.Any(h => h is { Item: "flaps_setting", Status: "Reopened" }), "not re-opened");
});

Test("a confirmation given with no data is accepted and marked; a normal pilot item is not marked", () =>
{
    var a = AtItem("before_start", "beacon", "a32x.beacon", 0);
    a.Go(4);
    a.V.Remove("a32x.beacon"); a.Go(6);
    Check(a.Session.Engine.Confirm(false, epoch.AddSeconds(a.Seconds())), "refused");
    Check(a.History.Last() is { Item: "beacon", NoData: true }, "not marked: " + a.History.Last());

    var (session, _, _, history) = NewSession();
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    session.Start(fenix.Checklists.First(c => c.Id == "cockpit_preparation"));
    Run(session, ref t, 4, parkedValues);
    Check(session.Engine.Confirm(false, epoch.AddSeconds(t)), "refused");
    Check(history.Last() is { Item: "gear_pins", NoData: false }, "a hand-only item was marked");
});

foreach (var (label, lights, offAfter) in new[] { ("lights before Taxi's own moment", 20, 45), ("lights after it", 90, 120) })
    Test("Line up never comes before Taxi: " + label, () =>
    {
        var (session, _, _, _) = NewSession();
        var v = new Dictionary<string, double>(parkedValues)
        { [Sig.Engine1] = 1, [Sig.Engine2] = 1, ["a32x.parkBrake"] = 0, [Sig.GroundSpeed] = 12, ["a32x.landingL"] = 0, ["a32x.landingR"] = 0 };
        var read = new List<string>(); ChecklistDefinition? open = null; int t = 0;
        Run(session, ref t, 12, parkedValues);
        for (int i = 0; i < offAfter + 60; i++)
        {
            if (i == lights) v["a32x.landingL"] = v["a32x.landingR"] = 1;
            Run(session, ref t, 1, v);
            if (session.Engine.Active && !ReferenceEquals(open, session.Engine.Checklist)) { open = session.Engine.Checklist; read.Add(open!.Id); }
            if (session.Engine.Active && session.Engine.Checklist!.Id is "taxi" or "line_up" && i % 6 == 0) { session.Engine.Stop(); open = null; }
        }
        var order = read.Where(x => x is "taxi" or "line_up").ToList();
        Check(order.SequenceEqual(["taxi", "line_up"]), "order: " + string.Join(",", read));
    });

Test("A32X Parking waits for both engines to be off: the brake alone on a taxiway starts nothing", () =>
{
    var (verifier, _, _) = NewVerifier();
    var scheduler = new ChecklistScheduler(verifier);
    scheduler.SetProfile(fenix);
    scheduler.MarkFired("after_landing");
    var ready = new List<string>(); int t = 0;
    void At(double brake, double engines, int seconds)
    {
        for (int i = 0; i < seconds; i++, t++)
            ready.AddRange(scheduler.Process(Live(t, new() { [Sig.GroundSpeed] = 0, ["a32x.parkBrake"] = brake, [Sig.Engine1] = engines, [Sig.Engine2] = engines }),
                FlightPhase.AfterLanding, [], epoch.AddSeconds(t), epoch).Ready.Select(l => l.Id).Where(x => x == "parking"));
    }
    At(1, 1, 3); At(0, 1, 5); At(1, 1, 30);
    Check(ready.Count == 0, "parking with the engines running");
    At(1, 0, 10);
    Check(ready.Count == 1, "parking missing after shutdown: " + ready.Count);
});

Test("flap answers can be said as 'flaps two' or 'flap two' on both aircraft families", () =>
{
    foreach (var (profile, list, item, said, answer) in new[]
    {
        ("fenix-a320", "taxi", "flaps_setting", "flap one", "Config one plus F"), ("fenix-a320", "taxi", "flaps_setting", "flaps one", "Config one plus F"),
        ("fenix-a320", "taxi", "flaps_setting", "flap two", "Config two"), ("fenix-a320", "departure_change", "flaps_setting_change", "flap three", "Config three"),
        ("pmdg-737", "before_takeoff", "takeoff_flaps", "flap five", "Flaps five"), ("pmdg-737", "landing", "landing_flaps", "flap thirty", "Flaps thirty")
    })
    {
        var line = load.Profiles.First(p => p.Id == profile).Checklists.First(l => l.Id == list).Items.First(i => i.Id == item);
        var meant = line.Options.Where(o => o.Accept.Prepend(o.Response).Any(p => VoiceCommands.Normalize(p) == said)).ToList();
        Check(meant.Count == 1 && meant[0].Response == answer && VoiceCommands.Parse(said, line) == VoiceCommandKind.Confirm, $"{profile} '{said}' -> {string.Join("/", meant.Select(m => m.Response))}");
    }
});

Test("pause freezes the phase; reconnect nearby keeps it; a relocation resets it", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Feed(engine, log, ref t, 6, _ => Flight(true, 12));
    Check(engine.Phase == FlightPhase.Taxi, "not taxi");
    Feed(engine, log, ref t, 20, _ => Flight(true, 150), paused: true);
    Check(engine.Phase == FlightPhase.Taxi, "moved while paused");
    t += 40;
    Feed(engine, log, ref t, 5, _ => Flight(true, 0), "s2");
    Check(engine.Phase == FlightPhase.Taxi && !log.Any(e => e.Kind == PhaseEventKind.Reset), "reconnect lost the phase");
    Feed(engine, log, ref t, 2, _ => { var v = Flight(true, 0); v[Sig.Latitude] = 45; return v; }, "s3");
    Check(log.Any(e => e.Kind == PhaseEventKind.Reset), "relocation kept the phase");
});

Test("holding short stays in taxi", () =>
{
    var engine = new PhaseEngine(); var log = new List<PhaseEvent>(); int t = 0;
    Feed(engine, log, ref t, 6, _ => Flight(true, 12));
    Feed(engine, log, ref t, 600, _ => Flight(true, 0));
    Check(engine.Phase == FlightPhase.Taxi, "phase " + engine.Phase);
});

// ---------------- voice and matching ----------------
Test("voice: only whole phrases count, and 'off' cannot confirm an 'On' item", () =>
{
    var beacon = fenix.Checklists.First(c => c.Id == "before_start").Items.First(i => i.Id == "beacon");
    Check(VoiceCommands.Parse("on", beacon) == VoiceCommandKind.Confirm, "on");
    Check(VoiceCommands.Parse("On.", beacon) == VoiceCommandKind.Confirm, "punctuation");
    Check(VoiceCommands.Parse("checked", beacon) == VoiceCommandKind.Confirm, "checked");
    Check(VoiceCommands.Parse("off", beacon) == VoiceCommandKind.None, "off confirmed an On item");
    Check(VoiceCommands.Parse("set", beacon) == VoiceCommandKind.None, "set confirmed an On item");
    Check(VoiceCommands.Parse("cleared to land runway on the left", beacon) == VoiceCommandKind.None, "radio phrase");
    Check(VoiceCommands.Parse("say again", beacon) == VoiceCommandKind.Repeat, "say again");
    Check(VoiceCommands.Parse("geri al", beacon) == VoiceCommandKind.Undo, "geri al");
    Check(VoiceCommands.Parse("Bekle", null) == VoiceCommandKind.Hold, "bekle");
    Check(VoiceCommands.Parse("on", null) == VoiceCommandKind.None, "confirm without item");
});

Test("the recogniser is given opposite words to choose from, and they confirm nothing", () =>
{
    var beacon = fenix.Checklists.First(c => c.Id == "before_start").Items.First(i => i.Id == "beacon");
    var words = VoiceCommands.Vocabulary(beacon).ToList();
    Check(words.Contains("off") && words.Contains("on") && words.Distinct().Count() == words.Count, "decoys missing");
    foreach (var word in new[] { "off", "of", "own", "um", "no" })
        Check(VoiceCommands.Parse(word, beacon) == VoiceCommandKind.None, word + " confirmed");
});

Test("saying a checklist's name starts it at any moment, whole phrase only", () =>
{
    var (session, _, _, _) = NewSession();
    int t = 0;
    Run(session, ref t, 8, parkedValues);
    Check(session.StartByName("Before start checklist") && session.Engine.Checklist!.Id == "before_start", "by name");
    Run(session, ref t, 4, parkedValues);
    session.Engine.Confirm(false, epoch.AddSeconds(t));
    int at = session.Engine.Index;
    Check(session.StartByName("before start checklist") && session.Engine.Index == at, "naming the open one lost progress");
    Check(session.StartByName("after landing checklist") && session.Engine.Checklist!.Id == "after_landing", "switch");
    Check(VoiceCommands.Vocabulary(null, fenix).Contains("securing the aircraft"), "bare Securing title missing from grammar");
    Check(session.StartByName("securing the aircraft") && session.Engine.Checklist!.Id == "securing", "bare Securing title");
    Check(session.StartByName("securing checklist") && session.Engine.Checklist!.Id == "securing", "short name");
    Check(session.StartByName("landing checklist") && session.Engine.Checklist!.Id == "landing", "landing");
    Check(session.StartByName("start line up checklist") && session.Engine.Checklist!.Id == "line_up", "start prefix");
    Check(session.StartByName("request approach checklist") && session.Engine.Checklist!.Id == "approach", "request prefix");
    Check(session.StartByName("run before start checklist") && session.Engine.Checklist!.Id == "before_start", "run prefix");
    Check(session.StartByName("read after start checklist") && session.Engine.Checklist!.Id == "after_start", "read prefix");
    Check(VoiceCommands.Parse("start the checklist", session.Engine.Current?.Item) == VoiceCommandKind.Start, "start the checklist");
    Check(VoiceCommands.Parse("request checklist", session.Engine.Current?.Item) == VoiceCommandKind.Start, "request checklist");
    Check(VoiceCommands.Parse("begin checklist", session.Engine.Current?.Item) == VoiceCommandKind.Start, "begin checklist");
    foreach (var other in new[] { "before start", "request before start checklist now", "checklist", "set", "cleared to land" })
        Check(!session.StartByName(other), "started by '" + other + "'");
    foreach (var list in fenix.Checklists)
        Check(VoiceCommands.ParseChecklist(list.Title + " checklist", fenix) == list, "ambiguous " + list.Id);
});

Test("a line with several answers takes a named position or an explicit general confirmation", () =>
{
    foreach (var item in fenix.Checklists.SelectMany(c => c.Items).Where(i => i.Options.Count > 0))
    {
        Check(VoiceCommands.Parse("set please", item) != VoiceCommandKind.Confirm, item.Id + " took a partial phrase");
        foreach (var general in new[] { "checked", "confirmed" })
            Check(VoiceCommands.Parse(general, item) == VoiceCommandKind.Confirm, item.Id + " refused '" + general + "'");
        foreach (var option in item.Options)
            foreach (var word in option.Accept.Prepend(option.Response))
                Check(VoiceCommands.Parse(word, item) == VoiceCommandKind.Confirm, item.Id + " refused " + word);
    }
    ChecklistItem Of(string id) => fenix.Checklists.SelectMany(c => c.Items).First(i => i.Id == id);
    Check(Of("park_brake").Options.First(o => o.Accept.Contains("on")).Response == "Set", "on means set");
    Check(Of("park_brake").Options.First(o => o.Accept.Contains("off")).Response == "Released", "off means released");
    Check(VoiceCommands.Parse("set", Of("auto_brake")) == VoiceCommandKind.None, "'set' names no auto brake position");
    Check(VoiceCommands.Parse("manual braking", Of("auto_brake")) == VoiceCommandKind.Confirm, "manual braking");
    Check(VoiceCommands.Parse("checked", Of("fuel_quantity")) == VoiceCommandKind.Confirm, "single-answer line lost 'checked'");
    Check(VoiceCommands.Parse("cross checked", Of("baro_ref")) == VoiceCommandKind.Confirm, "baro");
    Check(VoiceCommands.Parse("resume checklist", null) == VoiceCommandKind.Resume, "resume checklist");
});

Test("flight log carries app, simulator and aircraft context across rotation and records pilot confirmation", () =>
{
    string oldData = CheckerenList.App.AppPaths.Data;
    var folder = Directory.CreateTempSubdirectory("CheckerenList-flight-log-");
    try
    {
        CheckerenList.App.AppPaths.Data = folder.FullName;
        var snapshot = new Snapshot
        {
            Connected = true, Sim = SimKind.Msfs2024, SimVersion = "1.9.24.0",
            Aircraft = new("PMDG 737-800", @"C:\TestFixtures\private\SimObjects\Airplanes\pmdg-aircraft-738\aircraft.cfg", Model: "737-800")
        };
        string context = CheckerenList.App.MainWindow.FlightLogContext("0.6.11", snapshot, fenix);
        Check(context.Contains("app=0.6.11 source=live sim=msfs2024 simVersion=\"1.9.24.0\"") &&
              context.Contains("aircraft=\"PMDG 737-800\"") && context.Contains("variant=\"pmdg-aircraft-738\"") &&
              !context.Contains("private"), "tester context is incomplete or contains the install path");
        CheckerenList.App.Log.FlightContext(context);
        string path = CheckerenList.App.AppPaths.FlightLog;
        CheckerenList.App.Log.FlightContext(context);
        Check(File.ReadAllLines(path).Length == 1, "unchanged context repeated");
        File.AppendAllText(path, new string(' ', 512 * 1024));
        var entry = new HistoryEntry(epoch, "pmdg-737", "before_taxi", "packs", "Packs?", "PilotVoice",
            "", false, "msfs2024", false) { Answer = "Auto" };
        CheckerenList.App.Log.Flight(CheckerenList.App.MainWindow.FlightLogItem(entry));
        var rows = File.ReadAllLines(path);
        Check(rows.Length == 2 && rows[0].Contains(context) &&
              rows[1].Contains("before_taxi/packs \"Packs?\" result=PilotVoice answer=\"Auto\" telemetry=\"\""),
              "rotated log lost diagnostic context or item result");
    }
    finally { CheckerenList.App.AppPaths.Data = oldData; folder.Delete(true); }
});

Test("ten thousand flow defaults on and plays the bundled recording even with a custom voice", () =>
{
    string previous = CheckerenList.App.AppPaths.Data;
    var folder = Directory.CreateTempSubdirectory("CheckerenList-TenThousand-");
    try
    {
        CheckerenList.App.AppPaths.Data = folder.FullName;
        File.WriteAllText(CheckerenList.App.AppPaths.SettingsFile, """{"AnnounceTenThousandFlow":false}""");
        var store = new CheckerenList.App.SettingsStore();
        Check(store.Current.TenThousandFlowEnabled, "old default should start the recorded feature on");
        store.Current.TenThousandFlowEnabled = false;
        store.Save();
        Check(!new CheckerenList.App.SettingsStore().Current.TenThousandFlowEnabled, "user opt-out did not persist");
        var announcement = TenThousandFlow.Announcement;
        var settings = new CheckerenList.App.AppSettings { RecordingsFolder = folder.FullName };
        var imitation = Path.Combine(folder.FullName, announcement.AudioId + ".wav");
        var official = Path.Combine(root, "recordings", announcement.AudioId + ".wav");
        File.Copy(official, imitation);
        using var speech = new CheckerenList.App.SpeechService(() => settings) { Muted = true };
        Check(announcement is { BuiltInRecordingOnly: true, Text: "Ten thousand flow." } &&
              speech.ResolveRecording(announcement) == official, "announcement was not restricted to the supplied recording");
        Check(speech.SayTracked(announcement).GetAwaiter().GetResult() == SpeechPlayback.Simulated, "could not queue bundled audio");
    }
    finally { CheckerenList.App.AppPaths.Data = previous; folder.Delete(true); }
});

Test("ten thousand flow uses indicated altitude, fresh directional crossings and one prompt per direction", () =>
{
    var flow = new TenThousandFlow();
    Snapshot Sample(int seconds, double indicated, double vs, bool paused = false, bool ground = false) =>
        Live(seconds, new() { [Sig.IndicatedAltitude] = indicated, [Sig.Altitude] = 12000,
            [Sig.OnGround] = ground ? 1 : 0, [Sig.VerticalSpeed] = vs }) with { Paused = paused };
    TenThousandCrossing At(int sec, double alt, double vs, bool paused = false, bool ground = false) =>
        flow.Observe(Sample(sec, alt, vs, paused, ground), epoch.AddSeconds(sec));
    Check(At(1, 9450, 800) == TenThousandCrossing.None, "below climb gate");
    Check(At(2, 9500, 800) == TenThousandCrossing.Climb, "climb threshold");
    Check(At(3, 9450, 800) == TenThousandCrossing.None && At(4, 9505, 800) == TenThousandCrossing.None, "duplicate climb");
    Check(At(5, 10600, -800) == TenThousandCrossing.None && At(6, 10500, -800) == TenThousandCrossing.Descent, "descent threshold");
    Check(At(7, 0, 0, ground: true) == TenThousandCrossing.None, "on ground");
    Check(At(8, 9400, 800) == TenThousandCrossing.None && At(9, 9700, 800, paused: true) == TenThousandCrossing.None, "paused crossing");
    Check(At(10, 9700, 800) == TenThousandCrossing.None, "inferred crossing across pause");
    Check(At(11, 9400, 800) == TenThousandCrossing.None && At(18, 9600, 800) == TenThousandCrossing.None, "inferred crossing across telemetry gap");
});

Test("ten thousand advisory waits for an open checklist, and the reply window is not ATC talking", () =>
{
    var gate = new AtcAudioGate(threshold: 0.02f, hangoverSeconds: 2.0);
    var advisory = new PendingAdvisory();
    var quiet = TimeSpan.FromSeconds(5);
    gate.Observe(0.5f, "Altitude", epoch, waitForReply: true);
    gate.Observe(0f, null, epoch.AddSeconds(10), waitForReply: true);
    Check(gate.Active && !gate.HeardWithin(quiet, epoch.AddSeconds(10)), "reply window counted as ATC talking");
    advisory.Arm(epoch);
    Check(advisory.Tick(epoch.AddSeconds(1), "checklist open") == AdvisoryStep.Wait, "spoke into a checklist");
    Check(advisory.Tick(epoch.AddSeconds(60), "checklist open") == AdvisoryStep.Wait, "dropped after 35 seconds");
    Check(advisory.Tick(epoch.AddSeconds(90), null) == AdvisoryStep.Say && advisory.LastBlocker == "checklist open", "not spoken when free");
    Check(advisory.Tick(epoch.AddSeconds(91), null) == AdvisoryStep.Wait, "spoken twice");
    advisory.Arm(epoch);
    advisory.Tick(epoch.AddSeconds(1), "checklist open");
    Check(advisory.Tick(epoch + PendingAdvisory.Lifetime, null) == AdvisoryStep.Expired && !advisory.Pending, "stale advisory spoken");
});

Test("with auto brake in medium, saying 'off' is challenged; the finished list is announced by name", () =>
{
    var copy = AircraftProfile.ParseFile(Path.Combine(root, "profiles", "a32x-inibuilds.json"));
    var (session, speaker, trust, history) = NewSession();
    session.Profiles = [copy];
    var values = new Dictionary<string, double>(parkedValues) { ["a32x.autoBrake"] = 2 };
    trust.Set(Verifier.TrustKey(copy, SimKind.Msfs2024, "a32x.autoBrake"), true);
    var approach = copy.Checklists.First(c => c.Id == "approach");
    var only = new ChecklistDefinition { Id = "approach", Title = "Approach", Items = [approach.Items.First(i => i.Id == "auto_brake")] };
    int t = 0;
    for (int i = 0; i < 12; i++, t++) session.Tick(Live(t, values) with { Aircraft = new("x", @"SimObjects\Airplanes\microsoft-a320neo\aircraft.cfg") }, epoch.AddSeconds(t));
    session.Engine.SetMode(CopilotMode.Voice);
    session.Engine.Start(only);
    for (int i = 0; i < 5; i++, t++) session.Engine.Tick(Live(t, values), epoch.AddSeconds(t));
    Check(!session.Engine.Confirm(true, epoch.AddSeconds(t), "off"), "'off' accepted while medium");
    for (int i = 0; i < 3; i++, t++) session.Engine.Tick(Live(t, values), epoch.AddSeconds(t));
    Check(session.Engine.Confirm(true, epoch.AddSeconds(t), "brake medium"), "right answer refused");
    Check(history.Last().Status == "PilotVoice" && !history.Last().Mismatch, "history");
    Check(speaker.Said.Contains("Approach checklist complete."), "said: " + speaker.Said.LastOrDefault());
});

Test("a profile whose word fits two answers is rejected", () =>
{
    try { AircraftProfile.Parse("""{"id":"x","name":"x","checklists":[{"id":"a","items":[{"id":"i","challenge":"c","response":"r","options":[{"response":"One","accept":["same"]},{"response":"Two","accept":["same"]}]}]}]}"""); }
    catch (InvalidDataException) { return; }
    throw new Exception("ambiguous word accepted");
});

Test("without a microphone: a key confirmation can speak the answer, in the chosen voice", () =>
{
    List<SpeechLine> Press(KeyAnswerVoice voice, bool byVoice, string said = "")
    {
        var (session, speaker, _, _) = NewSession();
        session.Engine.KeyAnswer = voice;
        session.Engine.SetMode(CopilotMode.Manual);
        int t = 0;
        Run(session, ref t, 2, parkedValues);
        var windows = fenix.Checklists.First(c => c.Id == "before_start").Items.First(i => i.Id == "windows");
        session.Engine.Start(new ChecklistDefinition { Id = "one", Title = "One", Items = [windows] });
        Run(session, ref t, 4, parkedValues);
        speaker.Lines.Clear();
        Check(session.Engine.Confirm(byVoice, epoch.AddSeconds(t), said), "not confirmed");
        return speaker.Lines;
    }
    Check(!Press(KeyAnswerVoice.Off, false).Any(l => l.Text == "Closed"), "spoke although off");
    var own = Press(KeyAnswerVoice.Recording, false);
    Check(own[0] is { Text: "Closed", AudioId: "a_closed", SystemVoice: false }, "own voice: " + own[0]);
    Check(own[1].Text == "One checklist complete.", "answer must come before the completion call");
    Check(Press(KeyAnswerVoice.Computer, false)[0] is { Text: "Closed", SystemVoice: true }, "computer voice");
    Check(!Press(KeyAnswerVoice.Recording, true, "closed").Any(l => l.Text == "Closed"), "echoed a spoken answer");
});

Test("a key confirmation never claims a switch position from an unconfirmed reading", () =>
{
    var (session, speaker, trust, history) = NewSession();
    session.Engine.KeyAnswer = KeyAnswerVoice.Computer;
    session.Engine.SetMode(CopilotMode.Manual);
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    session.Start(fenix.Checklists.First(c => c.Id == "before_start"));
    Run(session, ref t, 4, parkedValues);
    speaker.Lines.Clear();
    session.Engine.Confirm(false, epoch.AddSeconds(t));
    Check(speaker.Lines[0].Text == "Checked" && session.Engine.Items[0].Answer == "Checked", "claimed " + speaker.Lines[0].Text);
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.parkBrake"), true);
    session.Start(fenix.Checklists.First(c => c.Id == "before_start"));
    Run(session, ref t, 4, parkedValues);
    speaker.Lines.Clear();
    session.Engine.Confirm(false, epoch.AddSeconds(t));
    Check(speaker.Lines[0].Text == "Set", "confirmed reading not spoken: " + speaker.Lines[0].Text);
});

Test("every answer that can be spoken is on the recording list", () =>
{
    var ids = RecordingList.Build(load.Profiles, "fenix-a320").Select(l => l.AudioId).ToHashSet();
    foreach (var item in fenix.Checklists.SelectMany(c => c.Items))
    {
        Check(ids.Contains(CopilotEngine.ResponseLine(item).AudioId), item.Id);
        foreach (var option in item.Options) Check(ids.Contains(CopilotEngine.ResponseLine(option).AudioId), option.Response);
    }
});

Test("the 737 checklist matches the paper for the whole PMDG 737 series and the iFly MAX", () =>
{
    var pmdg = load.Profiles.First(p => p.Id == "pmdg-737");
    var ifly = load.Profiles.First(p => p.Id == "ifly-737max");
    var shape = string.Join(",", pmdg.Checklists.Select(c => c.Id + ":" + c.Items.Count));
    Check(shape == "preflight:9,before_start:10,before_taxi:12,before_takeoff:3,after_takeoff:5,descent:5,approach:1,landing:4,after_landing:2,shutdown:13,secure:4,electrical_power_down:4", shape);
    Check(ifly.Checklists.SelectMany(c => c.Items).Select(i => i.Challenge).SequenceEqual(pmdg.Checklists.SelectMany(c => c.Items).Select(i => i.Challenge)), "ifly differs");
    foreach (var profile in new[] { pmdg, ifly })
    {
        var self = string.Join(",", profile.Checklists.Where(c => c.Trigger!.AutoStart && c.Trigger.Phases.Count > 0).Select(c => c.Id));
        Check(self == string.Join(",", profile.Checklists.Select(c => c.Id)), profile.Id + " starts by itself: " + self);
    }
    ChecklistItem Of(AircraftProfile p, string id) => p.Checklists.SelectMany(c => c.Items).First(i => i.Id == id);
    Check(Of(pmdg, "autobrake_rto").Verify is not null && Of(ifly, "autobrake_rto").Verify is not null, "autobrake reading");
    var none = new Dictionary<string, string>();
    foreach (var folder in new[] { "PMDG 737-600", "PMDG 737-700", "PMDG 737-800", "PMDG 737-900" })
        Check(ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024, new("x", $@"SimObjects\Airplanes\{folder}\aircraft.cfg"), none).Profile == pmdg, folder);
    foreach (var folder in new[] { "iFly 737-MAX8", "iFly 737-MAX8200", "iFly 737-MAX8-189Seats" })
        Check(ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024, new("x", $@"SimObjects\Airplanes\{folder}\aircraft.cfg"), none).Profile == ifly, folder);
});

// A 737 flight driven by hand-made telemetry: the pilot "skips" through whatever opens.
(Action<int> Fly, Dictionary<string, double> V, CopilotSession S, List<string> Offered, Action Finish) New737(string folder = "iFly 737-MAX8")
{
    var (session, _, _, _) = NewSession();
    var offered = new List<string>();
    session.Offered += l => offered.Add(l.Id);
    var values = new Dictionary<string, double>(parkedValues)
        { ["b737.signs"] = 0, ["b737.flaps"] = 0, ["b737.parkBrake"] = 1, ["b737.beacon"] = 0, ["b737.gearLever"] = 1,
          ["b737.irs1"] = 0, ["b737.irs2"] = 0, ["b737.apuSwitch"] = 0, ["b737.apuRpm"] = 0,
          ["b737.windowHeat1"] = 0, ["b737.windowHeat2"] = 0, ["b737.windowHeat3"] = 0, ["b737.windowHeat4"] = 0 };
    int t = 0;
    var plane = new AircraftIdentity(folder, $@"SimObjects\Airplanes\{folder}\aircraft.cfg");
    void Fly(int seconds)
    {
        for (int i = 0; i < seconds; i++, t++)
        {
            var time = epoch.AddSeconds(t);
            session.Tick(new Snapshot
            {
                Time = time, Connected = true, Sim = SimKind.Msfs2024, Session = "s1", SimRate = 1, Aircraft = plane,
                Signals = values.ToDictionary(v => v.Key, v => new SignalSample(v.Value, time))
            }, time);
        }
    }
    void Finish()
    {
        var open = session.Engine.Checklist;
        for (int i = 0; i < 40 && session.Engine.Active && ReferenceEquals(session.Engine.Checklist, open); i++)
        {
            Fly(2);
            var at = epoch.AddSeconds(t);
            if (!session.Engine.Confirm(false, at) && !session.Engine.Confirm(false, at)) session.Engine.Skip(at);
        }
    }
    return (Fly, values, session, offered, Finish);
}
string Open(CopilotSession s) => s.Engine.Active ? s.Engine.Checklist!.Id : "";

// Taxi, take-off and arrival up to the approach with the gear still up.
void Fly737To(Action<int> fly, Dictionary<string, double> v, CopilotSession s, List<string> offered, Action finish)
{
    v["b737.parkBrake"] = 0; v[Sig.GroundSpeed] = 15; fly(15);
    Check(Open(s) == "before_takeoff", "taxi: " + s.Phase.Phase + " " + Open(s));
    finish();
    foreach (var speed in new double[] { 45, 65, 85, 105, 125 }) { v[Sig.GroundSpeed] = speed; fly(2); }
    v[Sig.OnGround] = 0; v[Sig.GroundSpeed] = 180; v[Sig.Agl] = 2500; v[Sig.Altitude] = 3000; v[Sig.VerticalSpeed] = 2000; fly(8);
    v["b737.gearLever"] = 0; fly(12);
    Check(Open(s) == "", "airborne with flaps out started " + Open(s));
    v["b737.flaps"] = 0; fly(10);
    Check(Open(s) == "after_takeoff", "flaps up: " + s.Phase.Phase + " " + Open(s));
    finish();
    v[Sig.Altitude] = 35000; v[Sig.Agl] = 34000; v[Sig.VerticalSpeed] = 0; fly(150);
    offered.Clear();
    v[Sig.Altitude] = 25000; v[Sig.Agl] = 24000; v[Sig.VerticalSpeed] = -1800; fly(60);
    Check(Open(s) == "descent", "descent at the top of descent: " + s.Phase.Phase + " " + Open(s));
    finish();
    v[Sig.Altitude] = 9500; v[Sig.Agl] = 8800; fly(10);
    Check(Open(s) == "approach", "below 10000: " + Open(s));
    finish();
    v[Sig.Altitude] = 2500; v[Sig.Agl] = 1900; v[Sig.VerticalSpeed] = -700; v["b737.flaps"] = 7; fly(20);
    Check(Open(s) == "", "landing before the gear: " + Open(s));
}

void WindowHeat(Dictionary<string, double> v, double position)
{
    for (int n = 1; n <= 4; n++) v["b737.windowHeat" + n] = position;
}

void StartUp737(Action<int> fly, Dictionary<string, double> v, CopilotSession s, Action finish)
{
    fly(30);
    Check(Open(s) == "", "cold and dark alone started " + Open(s));
    v["b737.windowHeat1"] = 10; fly(8);
    Check(Open(s) == "", "one window heat switch started " + Open(s));
    WindowHeat(v, 10); fly(8);
    Check(Open(s) == "", "preflight right after window heat: " + Open(s));
    fly(415);
    Check(Open(s) == "preflight", "seven minutes after window heat: " + Open(s));
    finish(); fly(8);
    Check(Open(s) == "", "before start without the APU: " + Open(s));
    v["b737.apuSwitch"] = 10; fly(8);
    Check(Open(s) == "before_start", "APU on after preflight: " + Open(s));
    finish();
    v[Sig.Engine1] = 1; v[Sig.Engine2] = 1; v["b737.irs1"] = 20; v["b737.irs2"] = 20; fly(20);
    Check(Open(s) == "", "engines alone started " + Open(s));
    v["b737.flaps"] = 5; fly(8);
    Check(Open(s) == "before_taxi", "flaps set while stopped: " + Open(s));
    finish();
}

void LandAndShutDown737(Action<int> fly, Dictionary<string, double> v, CopilotSession s, Action finish)
{
    v["b737.gearLever"] = 1; fly(6);
    Check(Open(s) == "landing", "gear down: " + s.Phase.Phase + " " + Open(s));
    finish();
    v[Sig.OnGround] = 1; v[Sig.Agl] = 0; v[Sig.VerticalSpeed] = 0; v[Sig.GroundSpeed] = 120; fly(3);
    v[Sig.GroundSpeed] = 20; fly(40);
    Check(Open(s) == "", "after landing too early: " + Open(s));
    fly(52);
    Check(Open(s) == "after_landing", "90-second fallback: " + s.Phase.Phase + " " + Open(s));
    finish();
    v["b737.flaps"] = 0; v["b737.signs"] = 0; v[Sig.GroundSpeed] = 0; v["b737.parkBrake"] = 1;
    v[Sig.Engine1] = 0; v[Sig.Engine2] = 0; fly(55);
    Check(s.Phase.Phase == FlightPhase.Parked && Open(s) == "shutdown", "shutdown: " + s.Phase.Phase + " " + Open(s));
    finish();
}

Test("737 iFly: the approved moments from cold and dark to power down, and the next leg", () =>
{
    var (fly, v, s, offered, finish) = New737();
    StartUp737(fly, v, s, finish);
    Fly737To(fly, v, s, offered, finish);
    LandAndShutDown737(fly, v, s, finish);
    fly(40);
    Check(Open(s) == "", "secure with the IRS still in NAV: " + Open(s));
    v["b737.irs1"] = 0; v["b737.irs2"] = 0; fly(8);
    Check(Open(s) == "secure", "IRS off: " + Open(s));
    finish(); fly(30);
    Check(Open(s) == "electrical_power_down", "power down after Secure: " + Open(s));
    finish();
    s.ClearOffers();
    // Second leg; this time the APU is already on before Preflight is finished.
    v["b737.apuSwitch"] = 0; WindowHeat(v, 0); fly(8);
    v["b737.apuSwitch"] = 10; fly(8);
    Check(Open(s) == "", "APU alone started " + Open(s));
    WindowHeat(v, 10); fly(425);
    Check(Open(s) == "preflight", "second leg preflight: " + Open(s));
    finish(); fly(8);
    Check(Open(s) == "before_start", "APU already on, after preflight: " + Open(s));
});

Test("737 PMDG: Secure waits for both IRS selectors to be OFF", () =>
{
    var (fly, v, s, offered, finish) = New737("PMDG 737-800");
    StartUp737(fly, v, s, finish);
    Fly737To(fly, v, s, offered, finish);
    v["b737.irs1"] = v["b737.irs2"] = 20;
    LandAndShutDown737(fly, v, s, finish);
    fly(40);
    Check(Open(s) == "", "secure with the IRS in NAV: " + Open(s));
    v["b737.irs1"] = 0; fly(10);
    Check(Open(s) == "", "secure with one IRS off: " + Open(s));
    v["b737.irs2"] = 0; fly(10);
    Check(Open(s) == "secure", "secure did not follow: " + Open(s));
});

Test("737: on a low flight Approach never comes before Descent", () =>
{
    var (fly, v, s, offered, finish) = New737("PMDG 737-800");
    StartUp737(fly, v, s, finish);
    v["b737.parkBrake"] = 0; v[Sig.GroundSpeed] = 15; fly(15); finish();
    foreach (var speed in new double[] { 45, 65, 85, 105, 125 }) { v[Sig.GroundSpeed] = speed; fly(2); }
    v[Sig.OnGround] = 0; v[Sig.GroundSpeed] = 180; v[Sig.Agl] = 2500; v[Sig.Altitude] = 3000; v[Sig.VerticalSpeed] = 2000; fly(8);
    v["b737.gearLever"] = 0; v["b737.flaps"] = 0; fly(10); finish();
    // Level at 11500 ft, then down: "descent" is only recognised once already below 10000 ft.
    v[Sig.Altitude] = 11500; v[Sig.Agl] = 11200; v[Sig.VerticalSpeed] = 0; fly(150);
    v[Sig.Altitude] = 9800; v[Sig.Agl] = 9500; v[Sig.VerticalSpeed] = -1800;
    for (int i = 0; i < 150 && Open(s) == ""; i++) fly(1);
    Check(Open(s) == "descent", "first on the way down: " + Open(s) + " in " + s.Phase.Phase);
    finish(); fly(30);
    Check(Open(s) == "approach", "after descent: " + Open(s));
});

Test("737: after a go-around Landing waits for the gear to be moved again", () =>
{
    var (fly, v, s, offered, finish) = New737();
    StartUp737(fly, v, s, finish);
    Fly737To(fly, v, s, offered, finish);
    v["b737.gearLever"] = 1; fly(6);
    Check(Open(s) == "landing", "gear down: " + Open(s));
    finish();
    v[Sig.Agl] = 300; v[Sig.Altitude] = 900; fly(12);
    offered.Clear();
    v[Sig.VerticalSpeed] = 2200; v[Sig.Agl] = 900; v[Sig.Altitude] = 1500; fly(15);
    Check(s.Phase.Phase == FlightPhase.Climb && Open(s) != "landing" && !offered.Contains("landing"),
        "landing reopened while climbing away: " + s.Phase.Phase + " " + Open(s));
    v["b737.gearLever"] = 0; fly(8);
    v["b737.gearLever"] = 1; fly(8);
    Check(Open(s) == "landing", "second approach: " + Open(s));
});

Test("737: a reading that covers only part of the answer warns but never confirms by itself", () =>
{
    foreach (var id in new[] { "pmdg-737", "ifly-737max" })
    {
        var profile = load.Profiles.First(p => p.Id == id);
        var all = profile.Checklists.SelectMany(c => c.Items).ToList();
        foreach (var item in new[] { "flaps_up", "passenger_signs", "signs_off", "landing_lights_off" })
            Check(all.First(i => i.Id == item) is { Verify: null, Guard: not null }, id + " " + item);
        Check(all.First(i => i.Id == "gear_down").Verify is not null, "whole readings still verify");
    }
});

Test("restart reads the open checklist again from the first item, also after it was ended", () =>
{
    var (session, speaker, _, _) = NewSession();
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    Check(!session.Restart(), "restarted with nothing open");
    var list = fenix.Checklists.First(c => c.Id == "cockpit_preparation");
    session.Start(list);
    Run(session, ref t, 4, parkedValues);
    session.Command(VoiceCommandKind.Skip, false, epoch.AddSeconds(t));
    Run(session, ref t, 3, parkedValues);
    Check(session.Engine.Index > 0, "no progress to lose");
    speaker.Said.Clear();
    Check(VoiceCommands.Parse("restart checklist", session.Engine.Current?.Item) == VoiceCommandKind.Restart, "phrase");
    Check(VoiceCommands.Parse("start checklist", session.Engine.Current?.Item) == VoiceCommandKind.Start, "start must stay start");
    Check(VoiceCommands.Parse("restart", session.Engine.Current?.Item) != VoiceCommandKind.Restart, "one word must not wipe the progress");
    session.Command(VoiceCommandKind.Restart, true, epoch.AddSeconds(t));
    Check(session.Engine.Active && session.Engine.Index == 0 && session.Engine.Items.All(i => ReferenceEquals(i.Item, list.Items[session.Engine.Items.ToList().IndexOf(i)])), "not from the start");
    Check(speaker.Said.Contains("Cockpit preparation checklist."), "title not read again");
    session.Engine.Stop();
    Check(session.Restart() && session.Engine.Active && session.Engine.Index == 0, "not after Bitir");
});

Test("an unconfirmed reading that differs warns once, then takes the pilot's word", () =>
{
    foreach (var switchedOn in new[] { false, true })
    {
        var (session, speaker, _, history) = NewSession();
        var v = new Dictionary<string, double>(parkedValues) { ["a32x.seatBelts"] = 0 };
        int t = 0;
        Run(session, ref t, 2, v);
        var belts = fenix.Checklists.SelectMany(c => c.Items).First(i => i.Id == "seat_belts");
        session.Engine.Start(new ChecklistDefinition { Id = "one", Title = "One", Items = [belts] });
        Run(session, ref t, 6, v);
        speaker.Said.Clear();
        Check(!session.Engine.Confirm(true, epoch.AddSeconds(t), "on"), "'on' with the switch off was taken at once");
        Check(speaker.Said.Contains("Negative. Please check.") && session.Engine.Active && history.Count == 0, "no warning");
        if (switchedOn) v["a32x.seatBelts"] = 1;
        Run(session, ref t, 4, v);
        Check(session.Engine.Confirm(true, epoch.AddSeconds(t), "on"), "the second answer was refused");
        Check(history.Single() is { Item: "seat_belts", Status: "PilotVoice" } h && h.Mismatch == !switchedOn,
            "history must say whether it still differed: " + history.Single());
    }
});

Test("joystick push-to-talk: held switches are ignored while assigning, and the device is found again by identity", () =>
{
    var capture = new JoystickCapture();
    // a throttle with two switches always "held" and a stick with nothing held
    JoystickState[] idle = [new(0, 0x294B, 0x1901, 0b1010_0000), new(1, 0x044F, 0x0405, 0)];
    Check(capture.Observe(idle) is null && capture.Observe(idle) is null, "a switch that is just on was taken");
    Check(capture.Observe([idle[0], new(1, 0x044F, 0x0405, 1u << 4)]) is { Vendor: 0x044F, Product: 0x0405, Button: 5 }, "new press not seen");
    var late = new JoystickCapture();
    Check(late.Observe([new(2, 1, 2, 0b1)]) is null, "a controller appearing with a held button was taken");

    var bound = JoystickButton.Parse("JOY:044F:0405:5");
    Check(bound is { } b && b.ToString() == "JOY:044F:0405:5", "round trip");
    Check(bound!.Value.IsDown([new(7, 0x044F, 0x0405, 1u << 4)]), "not found after Windows renumbered it");
    Check(!bound.Value.IsDown([new(0, 0x294B, 0x1901, 1u << 4)]) && !bound.Value.IsDown([new(0, 0x044F, 0x0405, 1u << 3)]), "wrong device or button");
    Check(JoystickButton.Parse("JOY:044F:0405:32")!.Value.IsDown([new(0, 0x044F, 0x0405, 1u << 31)]), "button 32");
    foreach (var bad in new[] { "", "F13", "JOY:044F:0405:0", "JOY:044F:0405:129", "JOY:xx:0405:1", "044F:0405:B5" })
        Check(JoystickButton.Parse(bad) is null, "accepted " + bad);
});

Test("737: flaps moved while taxiing do not open Before taxi", () =>
{
    var (fly, v, s, offered, _) = New737();
    fly(15);
    v[Sig.Engine1] = 1; v[Sig.Engine2] = 1; v["b737.parkBrake"] = 0; fly(8);
    v[Sig.GroundSpeed] = 12; fly(10);
    v["b737.flaps"] = 5; fly(15);
    Check(!offered.Contains("before_taxi") && Open(s) != "before_taxi", "opened while moving");
});

Test("'standby' answers the transponder item and still means hold elsewhere", () =>
{
    var pmdg = load.Profiles.First(p => p.Id == "pmdg-737");
    var xpdr = pmdg.Checklists.SelectMany(c => c.Items).First(i => i.Id == "transponder");
    var other = pmdg.Checklists.SelectMany(c => c.Items).First(i => i.Id == "recall");
    Check(VoiceCommands.Parse("standby", xpdr) == VoiceCommandKind.Confirm && VoiceCommands.Parse("stand by", xpdr) == VoiceCommandKind.Confirm, "xpdr");
    Check(VoiceCommands.Parse("hold", xpdr) == VoiceCommandKind.Hold, "hold lost");
    Check(VoiceCommands.Parse("stand by", other) == VoiceCommandKind.Hold && VoiceCommands.Parse("standby", null) == VoiceCommandKind.Hold, "hold elsewhere");
});

Test("matching: add-ons are told apart, livery changes keep the profile, unknown aircraft asks", () =>
{
    var none = new Dictionary<string, string>();
    ProfileMatch M(SimKind sim, string title, string path, string icao = "") => ProfileMatcher.Match(load.Profiles, sim, new(title, path, icao), none);
    var a = M(SimKind.Msfs2024, "Turkish Airlines TC-JTU", @"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_320_IAE_SL\config\aircraft.cfg");
    Check(a.Profile?.Id == "fenix-a320", "fenix");
    Check(M(SimKind.Msfs2020, "Some livery", @"SimObjects\Airplanes\PMDG 737-800\aircraft.cfg").Profile?.Id == "pmdg-737", "pmdg");
    Check(M(SimKind.XPlane12, "A321", @"Aircraft\X\ToLiss Airbus A321 v1.8\a321.acf", "A321").Profile?.Id == "toliss-a321-xp12", "toliss");
    Check(M(SimKind.Msfs2024, "Fenix A321", @"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_321_SL\config\aircraft.cfg").Profile?.Id == "fenix-a320", "fenix 321");
    Check(M(SimKind.Msfs2024, "x", @"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_319_CFM_WF_HD\config\aircraft.cfg").Profile?.Id == "fenix-a320", "fenix 319");
    Check(M(SimKind.Msfs2024, "x", @"SimObjects\Airplanes\FlyByWire_A320_NEO\aircraft.cfg").Profile?.Id == "a32x-flybywire", "fbw");
    Check(M(SimKind.Msfs2024, "x", @"SimObjects\Airplanes\FBW_A320_NEO-THY_AJET\aircraft.cfg").Profile?.Id == "a32x-flybywire", "fbw livery folder");
    Check(M(SimKind.Msfs2024, "x", @"SimObjects\Airplanes\microsoft-a321\aircraft.cfg").Profile?.Id == "a32x-inibuilds", "microsoft a321");
    Check(M(SimKind.Msfs2024, "x", @"SimObjects\Airplanes\microsoft-a320neo\aircraft.cfg").Profile?.Id == "a32x-inibuilds", "microsoft a320neo");
    Check(M(SimKind.Msfs2024, "x", @"SimObjects\Airplanes\FSLabs A321-NEO PW THY TC-LPA\aircraft.cfg").Profile?.Id == "a32x-fslabs", "fslabs");
    Check(M(SimKind.Msfs2020, "Airbus A320 Neo Asobo", "x").Profile?.Id == "a32x-generic", "default by title");
    Check(ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024, new("Some name", "x", "", "TT:ATCCOM.AC_MODEL A20N.0.text"), none).Profile?.Id == "a32x-generic", "default by model");
    Check(M(SimKind.XPlane12, "x", @"Aircraft\Laminar Research\A320N_V1p3p2\a320.acf").Profile?.Id == "a32x-generic", "x-plane a320n");
    Check(M(SimKind.Msfs2024, "PMDG 777F", @"SimObjects\Airplanes\PMDG 777F\aircraft.cfg").Profile?.Id == "pmdg-777", "pmdg 777f");
    Check(M(SimKind.Msfs2024, "PMDG 777-300ER", @"SimObjects\Airplanes\PMDG 777-300ER\aircraft.cfg").Profile?.Id == "pmdg-777", "pmdg 777w");
    Check(M(SimKind.Msfs2024, "A350 Airliner", @"SimObjects\Airplanes\A350\aircraft.cfg").Profile?.Id == "inibuilds-a350", "inibuilds a350");
    foreach (var other in new[] { @"SimObjects\Airplanes\FlyByWire_A380X\aircraft.cfg",
                 @"SimObjects\Airplanes\inibuilds-a340\aircraft.cfg" })
        Check(M(SimKind.Msfs2024, "wide body", other).Profile is null, "wide body got the A32X list: " + other);
    Check(M(SimKind.Msfs2024, "Cessna 172", "x") is { Profile: null, Ambiguous: true }, "unknown");
    var key1 = new AircraftIdentity("Livery A", @"C:\x\SimObjects\Airplanes\FNX_32X\presets\a\aircraft.cfg").Key(SimKind.Msfs2024);
    var key2 = new AircraftIdentity("Livery B", @"C:\x\SimObjects\Airplanes\FNX_32X\presets\a\aircraft.cfg").Key(SimKind.Msfs2024);
    var a320 = new AircraftIdentity("x", @"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_320_CFM_SL\config\aircraft.cfg").Key(SimKind.Msfs2024);
    var a321 = new AircraftIdentity("x", @"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_321_SL\config\aircraft.cfg").Key(SimKind.Msfs2024);
    Check(a320 != a321, "A320 choice would be applied to the A321");
    Check(key1 == key2, "livery changed the memory key");
    var chosen = ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024, new("Cessna 172", "x"),
        new Dictionary<string, string> { [new AircraftIdentity("Cessna 172", "x").Key(SimKind.Msfs2024)] = "generic-manual" });
    Check(chosen is { Remembered: true, Profile.Id: "generic-manual" }, "choice not remembered");
});

Test("installed aircraft are named from their folders, whatever the livery is called", () =>
{
    string? Name(string path) => AircraftCatalog.Recognise(new("Some livery", path));
    Check(Name(@"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_319_CFM_SL_HD\config\aircraft.cfg") == "Fenix A319", "319");
    Check(Name(@"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_320_CFM_WF\config\aircraft.cfg") == "Fenix A320", "320");
    Check(Name(@"SimObjects\Airplanes\iFly 737-MAX8\aircraft.cfg") == "iFly 737 MAX 8", "ifly");
    Check(Name(@"SimObjects\Airplanes\iFly 737-MAX8200\aircraft.cfg") == "iFly 737 MAX 8200", "8200");
    Check(Name(@"SimObjects\Airplanes\PMDG 777-300ER\presets\pmdg\PMDG 777-300ER\config\aircraft.cfg") == "PMDG 777-300ER", "777");
    Check(Name(@"SimObjects\Airplanes\FlyByWire_A320_NEO\aircraft.cfg") == "FlyByWire A320neo", "fbw");
    Check(Name(@"Aircraft\Laminar Research\ToLiss Airbus A321 v1.8\a321.acf") == "ToLiss A321", "toliss");
    Check(Name(@"SimObjects\Airplanes\Something\aircraft.cfg") is null, "unknown named");
});

Test("an aircraft without its own profile gets the pilot-only checklist by itself", () =>
{
    var (session, _, _, history) = NewSession();
    var ifly = new AircraftIdentity("Horizon 787", @"SimObjects\Airplanes\HorizonSim_B787_9\aircraft.cfg");
    for (int t = 0; t < 12; t++)
    {
        var s = Live(t, parkedValues) with { Aircraft = ifly };
        session.Tick(s, s.Time);
        if (t == 2) Check(session.Profile is null, "fallback before the identity settled");
    }
    Check(session.Profile?.Id == "generic-manual" && session.UsingFallback, "no fallback: " + session.Profile?.Id);
    Check(session.Profile!.Checklists.SelectMany(c => c.Items).All(i => i.Verify is null), "generic must not verify");
    var back = Live(20, parkedValues);
    session.Tick(back, back.Time);
    Check(session.Profile?.Id == "fenix-a320" && !session.UsingFallback, "own profile did not take over");
});

Test("MSFS startup keeps every other add-on and only manages its own entry", () =>
{
    var folder = Directory.CreateTempSubdirectory("cl-exexml-").FullName;
    try
    {
        string xml = Path.Combine(folder, "EXE.xml"), exe = Path.Combine(folder, "CheckerenList.exe");
        File.WriteAllText(exe, "x");
        File.WriteAllText(xml, """
            <?xml version="1.0" encoding="utf-8"?>
            <SimBase.Document Type="Launch" version="1,0"><Disabled>False</Disabled>
              <Launch.Addon><Name>PilotPing</Name><Path>C:\p\PilotPing.exe</Path><CommandLine>--tray</CommandLine></Launch.Addon>
              <Launch.Addon><Name>FSUIPC7</Name><Path>C:\FSUIPC7\FSUIPC7.exe</Path><CommandLine>-auto</CommandLine></Launch.Addon>
            </SimBase.Document>
            """);
        List<string> Names() => System.Xml.Linq.XDocument.Load(xml).Root!.Elements("Launch.Addon").Select(a => a.Element("Name")!.Value).ToList();
        MsfsStartup.UpdateFile(xml, exe, true);
        Check(Names().SequenceEqual(["PilotPing", "FSUIPC7", "CheckerenList"]), string.Join(",", Names()));
        Check(MsfsStartup.LaunchTarget(xml) == exe, "target");
        Check(Directory.GetFiles(folder, "*.bak").Length == 1, "no backup");
        MsfsStartup.UpdateFile(xml, exe, true);
        Check(Directory.GetFiles(folder, "*.bak").Length == 1, "unchanged entry rewrote the file");
        MsfsStartup.UpdateFile(xml, exe, false);
        Check(Names().SequenceEqual(["PilotPing", "FSUIPC7"]), "removal touched others");
        File.WriteAllText(xml, "<Other/>");
        var result = MsfsStartup.ApplyFiles([xml], exe, true);
        Check(result.Skipped.Count == 1 && File.ReadAllText(xml) == "<Other/>", "unrelated file changed");
    }
    finally { Directory.Delete(folder, true); }
});

Test("MSFS startup reads the informational version from the candidate DLL", () =>
{
    var dll = typeof(CheckerenList.App.LaunchControl).Assembly.Location;
    var exe = Path.ChangeExtension(dll, ".exe");
    var product = System.Diagnostics.FileVersionInfo.GetVersionInfo(dll).ProductVersion!.Split('+')[0];
    Check(MsfsStartup.VersionOf(exe)?.ToString() == product, "candidate lost its prerelease tag");
    Check(CheckerenList.App.LaunchControl.Version.ToString() == product, "running copy lost its prerelease tag");
});

Test("the newest copy wins; an older entry is retargeted, a newer one is left alone", () =>
{
    var versions = new Dictionary<string, AppVersion> { [@"C:\old\a.exe"] = new(0, 1, 0), [@"C:\new\a.exe"] = new(0, 3, 0) };
    AppVersion? Of(string? p) => p is not null && versions.TryGetValue(p, out var v) ? v : null;
    var me = new AppVersion(0, 2, 0);
    Check(MsfsStartup.NewerExecutable(@"C:\me\a.exe", me, versions.Keys, Of) == @"C:\new\a.exe", "newest not chosen");
    Check(MsfsStartup.NewerExecutable(@"C:\me\a.exe", new(0, 3, 0), versions.Keys, Of) is null, "handed off to a same or older copy");
    Check(MsfsStartup.ShouldRetarget(@"C:\old\a.exe", @"C:\me\a.exe", me, Of), "old kept");
    Check(!MsfsStartup.ShouldRetarget(@"C:\new\a.exe", @"C:\me\a.exe", me, Of), "newer overwritten");
    Check(MsfsStartup.ShouldRetarget(@"C:\gone\a.exe", @"C:\me\a.exe", me, Of), "missing kept");
});

Test("preview precedence is shared by hand-off, startup retarget and registration", () =>
{
    var labels = new[] { "0.4.6-preview.1", "0.4.6-preview.2", "0.4.6-preview.3", "0.4.6-preview.10", "0.4.6" };
    var versions = labels.Select(label => AppVersion.Parse(label)!).ToArray();
    var paths = labels.Select(label => Path.Combine(Path.GetTempPath(), label, "CheckerenList.exe")).ToArray();
    AppVersion? Of(string? path) => path is null ? null : versions[Array.IndexOf(paths, path)];
    for (int current = 0; current < paths.Length; current++)
    {
        Check(MsfsStartup.NewerExecutable(paths[current], versions[current], paths, Of) ==
            (current < paths.Length - 1 ? paths[^1] : null), "hand-off chose the wrong installation");
        for (int target = 0; target < paths.Length; target++)
        {
            Check(MsfsStartup.ShouldRetarget(paths[target], paths[current], versions[current], Of) == (target < current),
                "retarget did not honor preview precedence");
            Check(MsfsStartup.CanReplace(versions[target], versions[current]) == (target <= current),
                "registration did not honor preview precedence");
        }
    }
    Check(AppVersion.Parse("0.4.6-preview.3+local")!.CompareTo(versions[2]) == 0, "build metadata affected precedence");
    Check(AppVersion.Parse("0.4.6-preview.03") is null, "invalid numeric prerelease was accepted");
});

Test("update check: newer, current, nothing published, and a foreign link is refused", () =>
{
    ReleaseCheck Parse(string tag, string url) => ReleaseUpdates.Parse(System.Text.Json.JsonDocument.Parse(
        $$"""{"tag_name":"{{tag}}","draft":false,"prerelease":false,"html_url":"{{url}}"}""").RootElement, new AppVersion(0, 2, 0));
    var page = ReleaseUpdates.Web + "/releases/tag/";
    Check(Parse("v0.3.0", page + "v0.3.0").State == ReleaseCheckState.NewRelease, "newer");
    Check(Parse("v0.2.0", page + "v0.2.0").State == ReleaseCheckState.Current, "current");
    Check(Parse("v0.9.0", "https://example.com/x").State == ReleaseCheckState.Unavailable, "foreign link accepted");
    var none = ReleaseUpdates.CheckAsync(new(0, 2, 0), default, new HttpClient(new Status(HttpStatusCode.NotFound))).Result;
    Check(none.State == ReleaseCheckState.NothingPublished, "404 " + none.State);
    var offline = ReleaseUpdates.CheckAsync(new(0, 2, 0), default, new HttpClient(new Refusing())).Result;
    Check(offline.State == ReleaseCheckState.Unavailable, "offline " + offline.State);
});

// ---------------- X-Plane adapter against a fake Web API ----------------
Test("X-Plane adapter reads identity, units and array datarefs using GET only", () =>
{
    var fake = new FakeXPlane();
    var source = new XPlaneSource(fake);
    source.SetProfile(load.Profiles.First(p => p.Id == "toliss-a321-xp12"));
    var s = source.PollAsync(default).Result;
    Check(s.Connected && s.Sim == SimKind.XPlane12, source.Status);
    Check(s.Aircraft.Icao == "A321" && s.Aircraft.Path.Contains("ToLiss"), "identity: " + s.Aircraft);
    Check(Math.Abs(s.Read(Sig.GroundSpeed)!.Value - 19.438) < 0.01, "knots conversion");
    Check(s.Read(Sig.Engine1) == 1 && s.Read(Sig.Engine2) == 0, "array index");
    Check(fake.Methods.All(m => m == "GET"), "non-GET request sent");
});

Test("X-Plane polls telemetry independently of aircraft identity", () =>
{
    using var fake = new FakeXPlane { MissingDataref = "sim/aircraft/view/acf_author" };
    using var source = new XPlaneSource(fake);
    var first = source.PollAsync(default).Result;
    Check(first.Connected && source.Missing.Contains(fake.MissingDataref), source.Status);
    fake.Requests.Clear();
    var second = source.PollAsync(default).Result;
    Check(second.Connected && second.Aircraft == first.Aircraft, "aircraft identity was lost");
    int identityReads = fake.Requests.Count(r => r.Action == "read" && r.Name.StartsWith("sim/aircraft/view/"));
    int telemetryReads = fake.Requests.Count(r => r.Action == "read" && !r.Name.StartsWith("sim/aircraft/view/"));
    Check(identityReads == 0 && telemetryReads == 17, $"second poll: {identityReads} identity and {telemetryReads} telemetry reads");
});

Test("X-Plane adapter reports a closed simulator without throwing", () =>
{
    var source = new XPlaneSource(new Refusing());
    Check(!source.PollAsync(default).Result.Connected, "connected to nothing");
});

Test("X-Plane distinguishes a new flight in the same aircraft from rewinding simulator replay", () =>
{
    using var fake = new FakeXPlane { FlightTime = 300 };
    using var source = new XPlaneSource(fake);
    var first = source.PollAsync(default).Result;
    fake.FlightTime = 4;
    fake.SimReplay = true;
    Check(source.PollAsync(default).Result.Flight == first.Flight, "simulator replay changed the live flight");
    fake.SimReplay = false;
    var reset = source.PollAsync(default).Result;
    Check(reset.Connected && reset.Aircraft == first.Aircraft && reset.Session == first.Session && reset.Flight != first.Flight,
        "same-aircraft flight reload was not detected");
});

Test("X-Plane retries only missing DataRefs and detects an aircraft change", () =>
{
    const string author = "sim/aircraft/view/acf_author";
    var clock = new XPlaneTestClock();
    using var fake = new FakeXPlane { MissingDataref = author };
    using var source = new XPlaneSource(fake, clock: clock);
    var first = source.PollAsync(default).Result;
    Check(first.Connected && source.Missing.SequenceEqual([author]), source.Status);

    fake.Requests.Clear();
    fake.MissingDataref = null;
    clock.Now = clock.Now.AddSeconds(20);
    var next = source.PollAsync(default).Result;
    Check(fake.Requests.Where(r => r.Action == "resolve").Select(r => r.Name).SequenceEqual([author]), "known IDs were resolved again");
    Check(next.Aircraft.Author == "x" && source.Missing.Count == 0, "newly available identity was not read");

    fake.AircraftPath = "Aircraft/Other/other.acf";
    clock.Now = clock.Now.AddSeconds(2);
    next = source.PollAsync(default).Result;
    Check(next.Aircraft.Path.EndsWith("other.acf") && next.Session != first.Session, "aircraft change was not detected");
});

Test("PMDG block: switches are read from their places, AUTO belts and an unwritten block say nothing", () =>
{
    var block = new byte[PmdgNg3.Size];
    Check(!PmdgNg3.TryRead("PMDG:windowHeat1", block, out _), "an unwritten block was believed");
    block[654] = 6; // AircraftModel
    double Read(string name) => PmdgNg3.TryRead("PMDG:" + name, block, out var v) ? v : double.NaN;
    block[230] = 1; block[232] = 1;
    block[11] = 2; block[12] = 3; block[487] = 5;
    Check(Read("irs1") == 20 && Read("irs2") == 30 && Read("autobrake") == 50, "irs or autobrake");
    Check(Read("windowHeat1") == 1 && Read("windowHeat2") == 0 && Read("windowHeat3") == 1 && Read("windowHeat4") == 0, "window heats mixed up");
    block[379] = 2;
    Check(Read("apuSelector") == 2, "apu");
    Check(Read("fastenBelts") == 0, "belts off");
    block[219] = 2;
    Check(Read("fastenBelts") == 1, "belts on");
    block[219] = 1;
    Check(double.IsNaN(Read("fastenBelts")), "AUTO was read as on or off");
    Check(!PmdgNg3.TryRead("PMDG:nothing", block, out _) && !PmdgNg3.TryRead("L:nothing", block, out _), "unknown name answered");
});

Test("PMDG adapter clears last positions on explicit invalid data but allows a quiet broadcast", () =>
{
    using var source = new MsfsSource(() => "");
    const System.Reflection.BindingFlags privateInstance =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    var type = typeof(MsfsSource);
    object Field(string name) => type.GetField(name, privateInstance)!.GetValue(source)!;
    void Set(string name, object value) => type.GetField(name, privateInstance)!.SetValue(source, value);
    void Receive(byte[] data) => type.GetMethod("ReadPmdgBlock", privateInstance)!.Invoke(source, [data]);
    const string signal = "b737.windowHeat1";
    var readings = (Dictionary<string, SignalSample>)Field("signals");
    ((Dictionary<string, string>)Field("pmdgSignals"))[signal] = "PMDG:windowHeat1";
    Set("haveCore", true);
    void CorePacket(int second)
    {
        Set("lastPacket", epoch.AddSeconds(second));
        type.GetMethod("StampPmdg", privateInstance)!.Invoke(source, null);
    }
    var block = new byte[PmdgNg3.Size];
    block[654] = 6;
    block[230] = 1;
    Receive(block);
    CorePacket(1);
    Check(readings[signal].Value == 1, "valid block was lost");
    CorePacket(2);
    Check(readings[signal].Updated == epoch.AddSeconds(2), "quiet data stopped being refreshed");
    Receive(new byte[PmdgNg3.Size]);
    CorePacket(3);
    Check(!readings.ContainsKey(signal), "invalid block left an old switch position");
    block[230] = 0;
    Receive(block);
    CorePacket(4);
    Check(readings[signal].Value == 0, "valid data did not recover");
});

Test("PMDG gear: three green is down, no power says nothing, up or moving is not down", () =>
{
    var block = new byte[PmdgNg3.Size];
    block[654] = 6;
    double Read() => PmdgNg3.TryRead("PMDG:gearDown", block, out var v) ? v : double.NaN;
    block[506] = 2; // lever down, every light dark: no power
    Check(double.IsNaN(Read()), "dark panel was read as gear not down");
    block[503] = block[504] = block[505] = 1;
    Check(Read() == 1, "three green");
    block[505] = 0;
    Check(Read() == 0, "two green was read as down");
    block[505] = 1; block[501] = 1;
    Check(Read() == 0, "gear in transit was read as down");
    block[500] = block[501] = block[502] = block[503] = block[504] = block[505] = 0;
    block[506] = 0;
    Check(Read() == 0, "lever up");
});

Test("the PMDG 737 profile takes heats, APU, belts and gear from PMDG", () =>
{
    var pmdg = load.Profiles.First(p => p.Id == "pmdg-737");
    foreach (var name in new[] { "b737.windowHeat1", "b737.windowHeat2", "b737.windowHeat3", "b737.windowHeat4", "b737.apuSwitch", "b737.signs", "std.gearExtended", "b737.irs1", "b737.irs2", "b737.autoBrake" })
    {
        var block = new byte[PmdgNg3.Size];
        block[654] = 6;
        var variable = pmdg.Signals[name].Msfs!.Var;
        Check(variable.StartsWith(PmdgNg3.Prefix) && PmdgNg3.TryRead(variable, block, out _), name + " -> " + variable);
    }
    var sdkVariables = pmdg.Signals.Values.Select(signal => signal.Msfs!.Var).Where(variable => variable.StartsWith(PmdgNg3.Prefix)).ToArray();
    Check(sdkVariables.Distinct().Count() == sdkVariables.Length, "two signals share one PMDG value");
});

Test("PMDG 737 MCP and FMC readbacks respect power, blank IAS, Mach and unset speeds", () =>
{
    var profile = load.Profiles.Single(p => p.Id == "pmdg-737");
    var block = new byte[PmdgNg3.Size];
    block[654] = 6;
    bool Read(string name, out double value) => PmdgNg3.TryRead(profile.Signals["b737." + name].Msfs!.Var, block, out value);
    Check(!Read("mcpHeading", out _) && !Read("mcpAltitude", out _) && !Read("fmcV1", out _), "unavailable value reported");
    block[457] = 1;
    BitConverter.GetBytes(145f).CopyTo(block, 420);
    BitConverter.GetBytes((ushort)270).CopyTo(block, 428);
    BitConverter.GetBytes((ushort)5000).CopyTo(block, 430);
    byte[] fmc = [135, 140, 145, 30, 142];
    fmc.CopyTo(block, 621);
    var values = new (string Name, int Value)[]
    {
        ("mcpSpeed", 145), ("mcpHeading", 270), ("mcpAltitude", 5000),
        ("fmcV1", 135), ("fmcVr", 140), ("fmcV2", 145), ("fmcLandingFlaps", 30), ("fmcLandingVref", 142)
    };
    foreach (var (name, expected) in values)
        Check(Read(name, out double value) && value == expected, name);
    block[424] = 1;
    Check(!Read("mcpSpeed", out _), "blank IAS reported");
    block[424] = 0;
    BitConverter.GetBytes(0.78f).CopyTo(block, 420);
    Check(!Read("mcpSpeed", out _), "Mach reported as knots");
});

Test("737 readbacks accept complete numeric phrases and select the correct flap or brake option", () =>
{
    var cases = new (string Item, string Reply, string Wrong)[]
    {
        ("flight_instruments", "heading two seven zero, altimeter one zero one three", "heading two seven zero"),
        ("fuel", "fuel six thousand kilograms, pumps on", "six thousand kilograms pumps off"),
        ("mcp", "V2 one forty five, heading 270, altitude five thousand", "v2 145 heading 270"),
        ("takeoff_speeds", "V1 135, V Rotate 140, V2 145", "v1 135 vr 140"),
        ("stab_trim", "5.2 units", "five point units"),
        ("pressurization_descent", "landing altitude five hundred", "landing altitude off"),
        ("landing_data", "VREF 30/145, minimum 200", "vref 30 145 minimums"),
        ("altimeters", "29.92 inches", "contact approach one zero one three"),
        ("autobrake_rto", "reject takeoff", "one"),
        ("autobrake_landing", "two", "four"),
        ("takeoff_flaps", "five slash five slash five green light", "five five ten green light"),
        ("landing_flaps", "30/30/30 green light", "five five five green light"),
    };
    foreach (var profile in load.Profiles.Where(p => p.Id is "pmdg-737" or "ifly-737max"))
    {
        ChecklistItem Item(string id) => profile.Checklists.SelectMany(list => list.Items).Single(item => item.Id == id);
        foreach (var (id, reply, wrong) in cases)
        {
            var item = Item(id);
            Check(VoiceCommands.Parse(reply, item) == VoiceCommandKind.Confirm, $"{profile.Id}: {reply}");
            Check(VoiceCommands.Parse(wrong, item) == VoiceCommandKind.None, $"{profile.Id}: {wrong}");
            if (NumericReadbacks.Example(item.Readback) is { } example)
                Check(VoiceCommands.Parse(example, item) == VoiceCommandKind.Confirm, $"example: {example}");
        }
        Check(VoiceCommands.Parse("v one one three five v r one four zero v two one four five", Item("takeoff_speeds"))
            == VoiceCommandKind.Confirm, "letter-by-letter VR");
        foreach (var (id, reply, response) in new[]
        {
            ("autobrake_landing", "two", "Auto brake two"), ("takeoff_flaps", "five five five green light", "Flaps five"),
            ("landing_flaps", "30/30/30 green light", "Flaps thirty")
        })
        {
            var option = Item(id).Options.Single(o => o.Accept.Any(p => VoiceCommands.Normalize(p) == VoiceCommands.Normalize(reply)));
            Check(option.Response == response, $"{reply}: {option.Response}");
        }
    }
});

Test("777 and Airbus readbacks accept their own callouts and reject incomplete or wrong ones", () =>
{
    var boeing = new (string Id, string Reply, string Wrong)[]
    {
        ("flight_instruments", "heading two seven zero altimeter 1013", "heading two seven zero"),
        ("mcp", "v two 145 heading 270 altitude five thousand", "v two 145 heading 270"),
        ("takeoff_speeds", "v1 135 v r 140 v2 145", "v1 135 v r 140"),
        ("trim", "stabilizer green band, rudder zero, aileron zero", "stabilizer green band rudder two"),
        ("landing_data", "v ref 25/145 minimums 200", "v ref 25/145"),
        ("altimeters", "29.92 inches both set", "cleared altitude 3000"),
        ("autobrake_rto", "rejected takeoff", "one"),
        ("autobrake_ldg", "four", "five"),
        ("flaps_to", "five five five green light", "five five twenty green light"),
        ("flaps_ldg", "30/30/30 green light", "five five five green light"),
    };
    var airbus = new (string Id, string Reply, string Wrong)[]
    {
        ("fuel_quantity", "six thousand kilograms checked and balanced", "six thousand"),
        ("baro_ref", "qnh one zero one three both set", "heading one zero one three"),
        ("baro_ref_app", "twenty nine point nine two", "contact tower one zero one three"),
        ("to_speeds", "v1 135 v rotate 140 v2 145 flex 52", "v1 135 v rotate 140 v2 145"),
        ("to_speeds_change", "v1 135 v r 140 v2 145 toga", "v1 135 v r 140 toga"),
        ("pitch_trim", "t h s up zero point five", "trim up point"),
        ("rwy_sid", "runway 27L sid TETSI1A", "runway 27L"),
        ("fcu_alt", "flight level one zero zero", "heading one zero zero"),
        ("to_runway", "runway zero nine right checked", "runway thirty seven"),
        ("minimum", "radio minimums two hundred feet", "minimum heading two hundred"),
        ("flaps_setting", "configuration one plus f", "flaps forty"),
        ("packs", "both off", "left off right on"),
    };
    foreach (var profile in load.Profiles.Where(p => p.ChecklistsFrom is "b777.json" or "a32x.json" or "a350.json"))
    {
        ChecklistItem Item(string id) => profile.Checklists.SelectMany(list => list.Items).Single(item => item.Id == id);
        foreach (var (id, reply, wrong) in profile.Id == "pmdg-777" ? boeing : airbus)
        {
            var item = Item(id);
            Check(VoiceCommands.Parse(reply, item) == VoiceCommandKind.Confirm, $"{profile.Id}: {reply}");
            Check(VoiceCommands.Parse(wrong, item) == VoiceCommandKind.None, $"{profile.Id}: {wrong}");
            if (NumericReadbacks.Example(item.Readback) is { } example)
                Check(VoiceCommands.Parse(example, item) == VoiceCommandKind.Confirm, $"example: {example}");
        }
        if (profile.Id == "inibuilds-a350")
        {
            Check(VoiceCommands.Parse("rejected takeoff", Item("autobrake_to")) == VoiceCommandKind.Confirm, "A350 RTO");
            Check(VoiceCommands.Parse("brake to vacate", Item("auto_brake")) == VoiceCommandKind.Confirm, "A350 BTV");
            Check(VoiceCommands.Parse("configuration one", Item("flaps_setting")) == VoiceCommandKind.Confirm, "A350 CONF 1");
            Check(VoiceCommands.Parse("runway condition code five", Item("rwy_cond")) == VoiceCommandKind.Confirm, "A350 runway condition");
            Check(VoiceCommands.Parse("runway condition code seven", Item("rwy_cond")) == VoiceCommandKind.None, "invalid runway condition");
        }
    }
});

Test("readbacks normalise units and reject implausible values and reversed V speeds", () =>
{
    static bool Accept(NumericReadback form, string text) => NumericReadbacks.Matches(form, text);
    Check(!Accept(NumericReadback.FlightInstruments, "heading 999 altimeter 9999"), "implausible instruments");
    Check(!Accept(NumericReadback.TakeoffSpeeds, "v1 145 vr 138 v2 143"), "out-of-order speeds");
    Check(!Accept(NumericReadback.Minimums, "minimums 999999") && !Accept(NumericReadback.Minimums, "no dh"), "invalid minimum");
    Check(Accept(NumericReadback.Minimums, "cat three no d h"), "annotated no-DH readback");
    Check(Accept(NumericReadback.LandingData, "v ref 30 145 cat three no dh"), "no-DH landing data");
    Check(Accept(NumericReadback.TakeoffSpeedsWithBareValues, "one three five one four zero one four five") &&
        Accept(NumericReadback.TakeoffSpeedsWithBareValues, "135,140,145"), "ordered bare 777 speeds");
    Check(Accept(NumericReadback.TakeoffThrust, "TO-2 assumed temperature forty"), "Boeing thrust data");
    Check(Accept(NumericReadback.TakeoffSpeedsAndThrust, "flex 52 v1 135 vr 140 v2 145"), "Airbus thrust first");
    var fuel = NumericReadbacks.Parse(NumericReadback.Fuel, "thirteen thousand five hundred pounds pumps on");
    Check(fuel is not null && Math.Abs(fuel.Values["fuel"] - 6123.5) < 0.1, "pounds to kg");
    var runway = NumericReadbacks.Parse(NumericReadback.TakeoffRunway, "runway 27 left intersection bravo two");
    Check(runway is { Runway: "27l", Entry: "b2" }, "normalised runway and entry");
});

Test("readback comparison handles pilot altimeters, selected A350 flap and departure changes", () =>
{
    var (verifier, _, _) = NewVerifier();
    var engine = new CopilotEngine(new FakeSpeaker(), verifier);
    engine.SetMode(CopilotMode.Voice);
    int t = 0;
    void Start(string profileId, string listId, string itemId, Dictionary<string, double> readings)
    {
        var profile = load.Profiles.Single(p => p.Id == profileId);
        engine.SetProfile(profile);
        var item = profile.Checklists.Single(list => list.Id == listId).Items.Single(item => item.Id == itemId);
        engine.Observe(Live(t, readings) with { Replay = true }, epoch.AddSeconds(t));
        engine.Start(new ChecklistDefinition { Id = listId, Title = "Readback", Items = [item] });
        engine.Tick(Live(t + 1, readings) with { Replay = true }, epoch.AddSeconds(t + 1));
        engine.Tick(Live(t + 2, readings) with { Replay = true }, epoch.AddSeconds(t + 2));
        t += 3;
    }
    bool Say(string text) => engine.Confirm(true, epoch.AddSeconds(t), text);

    Start("pmdg-777", "approach", "altimeters", new() { [Sig.AltimeterHpa] = 1013, [Sig.SecondAltimeterHpa] = 1013 });
    Check(!Say("captain 1013 hpa first officer 1014 hpa") && engine.Message == "altimeter-disagreement", "altimeter disagreement");
    Check(!Say("checked"), "a generic reply bypassed the altimeter disagreement");
    Check(Say("captain 1013 hpa first officer 1013 hpa") && engine.Items[0].Status == ItemStatus.PilotVoice, "matching pair");

    Start("pmdg-737", "before_start", "takeoff_speeds", new() { ["b737.fmcV1"] = 135, ["b737.fmcVr"] = 140, ["b737.fmcV2"] = 145 });
    Check(!Say("v1 138 vr 140 v2 145") && engine.Message == "mismatch", "FMC comparison");
    Check(Say("v1 135 vr 140 v2 145"), "matching FMC speeds rejected");

    Start("inibuilds-a350", "landing", "flaps_ldg", new() { ["a350.flaps"] = 3 });
    Check(!Say("full") && engine.Message == "mismatch", "CONF 3 accepted as FULL");
    Check(Say("config three") && engine.Items[0].Option?.Response == "Config three", "CONF 3 rejected");

    Start("fenix-a320", "line_up", "to_runway", []);
    Check(Say("runway 27 left full length"), "first runway rejected");
    Start("fenix-a320", "line_up", "to_runway", []);
    Check(!Say("runway 27 left intersection bravo two") && engine.Message == "runway-data-review", "changed intersection did not ask for review");
    Check(!Say("checked"), "generic voice acknowledgement skipped the specific runway review");
    Check(Say("runway 27 left intersection bravo two takeoff data rechecked"), "explicit review declined");
});

Test("speech model selection prefers 0.22-lgraph over legacy small model while keeping explicit folder choice", () =>
{
    string temp = Path.Combine(Path.GetTempPath(), "checkerenlist-models-" + Guid.NewGuid().ToString("N"));
    try
    {
        string userRoot = Path.Combine(temp, "user"), sharedRoot = Path.Combine(temp, "shared");
        string MakeModel(string parent, string name)
        {
            string dir = Path.Combine(parent, name);
            Directory.CreateDirectory(Path.Combine(dir, "am"));
            Directory.CreateDirectory(Path.Combine(dir, "conf"));
            return dir;
        }
        string smallUser = MakeModel(userRoot, "vosk-model-small-en-us-0.15");
        Check(CheckerenList.App.VoiceInput.ChooseModelFolder("", [userRoot, sharedRoot]) == smallUser, "fallback small model not chosen");
        string lgraphShared = MakeModel(sharedRoot, "vosk-model-en-us-0.22-lgraph");
        Check(CheckerenList.App.VoiceInput.ChooseModelFolder("", [userRoot, sharedRoot]) == lgraphShared, "packaged 0.22-lgraph not preferred over legacy small");
        Check(CheckerenList.App.VoiceInput.ChooseModelFolder(smallUser, [userRoot, sharedRoot]) == smallUser, "explicit custom model ignored");
    }
    finally
    {
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
    }
});

Test("iFly 737 MAX uses MAX gear and start-switch answers while PMDG 737 NG keeps NG answers", () =>
{
    var pmdg = load.Profiles.First(p => p.Id == "pmdg-737");
    var ifly = load.Profiles.First(p => p.Id == "ifly-737max");
    ChecklistItem Item(AircraftProfile p, string listId, string itemId) =>
        p.Checklists.Single(c => c.Id == listId).Items.Single(i => i.Id == itemId);

    var ngGear = Item(pmdg, "after_takeoff", "gear_up");
    var maxGear = Item(ifly, "after_takeoff", "gear_up");
    Check(ngGear.Response == "Up and off" && ngGear.ResponseAudio == "a_up_and_off", "PMDG NG gear changed");
    Check(maxGear.Response == "Up" && maxGear.ResponseAudio == "a_up" && maxGear.Guard is not null, "MAX gear override missing");
    Check(VoiceCommands.Parse("up", maxGear) == VoiceCommandKind.Confirm &&
          VoiceCommands.Parse("gear up", maxGear) == VoiceCommandKind.Confirm &&
          VoiceCommands.Parse("up and off", maxGear) != VoiceCommandKind.Confirm, "MAX gear voice phrases");

    var ngTaxiSw = Item(pmdg, "before_taxi", "start_switches_taxi");
    var maxTaxiSw = Item(ifly, "before_taxi", "start_switches_taxi");
    Check(ngTaxiSw.Options.Select(o => o.Response).SequenceEqual(["Auto", "Continuous"]), "PMDG taxi switches changed");
    Check(maxTaxiSw.Options.Count == 0 && maxTaxiSw.Response == "Continuous" &&
          VoiceCommands.Parse("continuous", maxTaxiSw) == VoiceCommandKind.Confirm &&
          VoiceCommands.Parse("auto", maxTaxiSw) != VoiceCommandKind.Confirm, "MAX taxi switches still allow Auto");

    var ngClimbSw = Item(pmdg, "after_takeoff", "start_switches_climb");
    var maxClimbSw = Item(ifly, "after_takeoff", "start_switches_climb");
    Check(ngClimbSw.Options.Select(o => o.Response).SequenceEqual(["Off", "Auto", "Continuous"]), "PMDG climb switches changed");
    Check(maxClimbSw.Options.Select(o => o.Response).SequenceEqual(["Off", "Continuous"]) &&
          VoiceCommands.Parse("auto", maxClimbSw) != VoiceCommandKind.Confirm, "MAX climb switches still allow Auto");

    var ngLandSw = Item(pmdg, "landing", "start_switches_landing");
    var maxLandSw = Item(ifly, "landing", "start_switches_landing");
    Check(ngLandSw.Options.Select(o => o.Response).SequenceEqual(["Auto", "Continuous"]), "PMDG landing switches changed");
    Check(maxLandSw.Options.Count == 0 && maxLandSw.Response == "Continuous" &&
          VoiceCommands.Parse("auto", maxLandSw) != VoiceCommandKind.Confirm, "MAX landing switches still allow Auto");

    bool rejectedUnknown = false;
    try
    {
        AircraftProfile.Parse("""{"id":"x","name":"x","itemOverrides":{"missing.item":{"response":"Up"}},"checklists":[{"id":"a","items":[{"id":"i","challenge":"c","response":"Set"}]}]}""");
    }
    catch (InvalidDataException) { rejectedUnknown = true; }
    Check(rejectedUnknown, "unknown item override was accepted");
});

Test("turnaround clears post-flight offers on the ground, re-arms departure without power cycling, and refuses in flight", () =>
{
    var (fly, v, s, offered, finish) = New737();
    StartUp737(fly, v, s, finish);
    Fly737To(fly, v, s, offered, finish);
    Check(!s.CanStartNewLeg && !s.StartNewLeg(), "turnaround allowed in flight");
    LandAndShutDown737(fly, v, s, finish);
    Check(s.Scheduler.Arrived && s.Phase.Phase == FlightPhase.Parked && s.CanStartNewLeg, "not ready for turnaround at stand");

    var board = new NoticeBoard();
    s.Start(s.Profile!.Checklists.Single(c => c.Id == "secure"));
    _ = board.Next(s.Engine, s.Offer, epoch.AddSeconds(2000));
    finish();
    Check(board.Next(s.Engine, s.Offer, epoch.AddSeconds(2002)) is { Kind: NoticeKind.Complete or NoticeKind.AllSkipped }, "complete notice missing");
    offered.Clear();
    Check(s.StartNewLeg(), "turnaround refused at stand");
    board.Clear();
    Check(board.Next(s.Engine, s.Offer, epoch.AddSeconds(2003)) is null, "notice board not cleared on turnaround");
    Check(!s.Scheduler.Arrived && s.Scheduler.CompletedIds.Count == 0 && s.Engine.Checklist is null && s.Offer is null,
        "turnaround left stale state");

    v["b737.irs1"] = 0; v["b737.irs2"] = 0;
    fly(425);
    Check(Open(s) == "preflight" && !offered.Contains("secure") && !offered.Contains("electrical_power_down"),
        "turnaround did not start fresh preflight without post-flight lists: " + Open(s));
});

Test("single-engine taxi is off by default and when enabled allows Airbus After start and Boeing Before taxi on one engine", () =>
{
    var (fly737, v737, s737, offered737, _) = New737("PMDG 737-800");
    fly737(6);
    v737[Sig.Engine1] = 0; v737[Sig.Engine2] = 1; v737[Sig.GroundSpeed] = 0; v737["b737.flaps"] = 0;
    fly737(4);
    v737["b737.flaps"] = 5; fly737(8);
    Check(Open(s737) == "", "Before taxi opened on single engine with option off: " + Open(s737));

    s737.SingleEngineTaxi = true;
    v737[Sig.Engine2] = 0; v737["b737.flaps"] = 0; fly737(4);
    v737["b737.flaps"] = 5; fly737(8);
    Check(Open(s737) == "", "Before taxi opened with zero engines running");

    v737[Sig.Engine2] = 1; v737["b737.parkBrake"] = 0; v737[Sig.GroundSpeed] = 12; v737["b737.flaps"] = 0; fly737(6);
    v737["b737.flaps"] = 5; fly737(8);
    Check(Open(s737) != "before_taxi" && !offered737.Contains("before_taxi"), "Before taxi ignored ground speed limit on single engine");

    s737.Engine.Stop();
    v737["b737.parkBrake"] = 1; v737[Sig.GroundSpeed] = 0; v737["b737.flaps"] = 0; fly737(6);
    v737["b737.flaps"] = 5; fly737(8);
    Check(Open(s737) == "before_taxi", "Before taxi did not open on single engine while stopped: " + Open(s737));

    var (s320, _, _, _) = NewSession();
    var v320 = new Dictionary<string, double>(parkedValues)
    {
        [Sig.Engine1] = 1, [Sig.Engine2] = 0, ["a32x.parkBrake"] = 1, ["a32x.apuBleed"] = 1,
        ["std.n1a"] = 21, ["std.n1b"] = 0
    };
    int t = 0;
    Run(s320, ref t, 8, v320);
    Check(s320.FlowByVoice("hand signal received") == FlowResult.NotNow, "Airbus flow allowed single engine with option off");

    s320.SingleEngineTaxi = true;
    Check(s320.FlowByVoice("hand signal received") == FlowResult.Started && s320.Engine.Checklist?.Id == "after_start",
        "Airbus flow refused single engine with option on");

    var (sTandir, _, _, _) = NewSession();
    sTandir.Profiles = ProfileLibrary.Load(Path.Combine(root, "profiles")).Profiles;
    sTandir.SetTiming("tandir");
    sTandir.SingleEngineTaxi = true;
    var vt = new Dictionary<string, double>(parkedValues)
    {
        [Sig.Engine1] = 0, [Sig.Engine2] = 0, ["a32x.parkBrake"] = 1, ["a32x.apuBleed"] = 1,
        ["std.n1a"] = 0, ["std.n1b"] = 0
    };
    int tt = 0;
    Run(sTandir, ref tt, 4, vt);
    vt[Sig.Engine2] = 1; vt["std.n1b"] = 11;
    Run(sTandir, ref tt, 8, vt);
    vt["a32x.apuBleed"] = 0;
    Run(sTandir, ref tt, 25, vt);
    Check(!sTandir.Engine.Active, "Tandir After start fired before running engine stabilized N1");
    vt["a32x.apuBleed"] = 1; Run(sTandir, ref tt, 3, vt);
    vt["std.n1b"] = 19; vt["a32x.apuBleed"] = 0;
    Run(sTandir, ref tt, 25, vt);
    Check(sTandir.Engine.Checklist?.Id == "after_start", "Tandir After start did not fire on single stabilized engine");
});

Test("volume above 100% makes quiet speech louder and limits peaks without clipping", () =>
{
    float[] quiet = [0.2f, -0.2f], loud = [0.9f, -0.9f, 0.1f], plain = [0.5f];
    new VolumeBoost(2, 48000, 1).ProcessInPlace(quiet);
    Check(Math.Abs(quiet[0] - 0.4f) < 0.001f && Math.Abs(quiet[1] + 0.4f) < 0.001f, "200% volume did not double a quiet sample");
    new VolumeBoost(2, 48000, 1).ProcessInPlace(loud);
    Check(loud.All(v => Math.Abs(v) <= VolumeBoost.Ceiling + 0.001f), "boosted peak went over the limiter ceiling");
    Check(loud[2] < 0.2f, "limiter released instantly instead of gradually");
    new VolumeBoost(0.9, 48000, 1).ProcessInPlace(plain);
    Check(Math.Abs(plain[0] - 0.45f) < 0.001f, "volume below 100% changed behaviour");
});

Test("intercom audio processor shapes voice band, clamps peaks, keeps stereo centered, and emits squelch tail", () =>
{
    var raw = new float[] { 0.25f, -0.4f, 0.1f, 0f };
    var copy = (float[])raw.Clone();
    var off = new IntercomProcessor(IntercomEffect.Off, 48000, 1);
    off.ProcessInPlace(copy, copy.Length);
    Check(raw.SequenceEqual(copy) && off.ReadTail(new float[64]) == 0, "Off mode altered audio or emitted tail");

    static double RmsTone(IntercomEffect mode, int sr, float hz)
    {
        var dsp = new IntercomProcessor(mode, sr, 1);
        var buf = new float[sr];
        for (int i = 0; i < buf.Length; i++) buf[i] = 0.25f * MathF.Sin(2f * MathF.PI * hz * i / sr);
        dsp.ProcessInPlace(buf, buf.Length);
        double sum = 0;
        // Measure steady-state second half after filter settle and initial VOX click.
        for (int i = sr / 2; i < sr; i++) sum += buf[i] * buf[i];
        return Math.Sqrt(sum / (sr / 2));
    }

    foreach (var mode in new[] { IntercomEffect.Headset, IntercomEffect.Classic })
    {
        double bass = RmsTone(mode, 48000, 70f);
        double voice = RmsTone(mode, 48000, 2000f);
        double hiss = RmsTone(mode, 48000, 9500f);
        Check(voice > bass * 2.2 && voice > hiss * 2.5, $"{mode} band-shaping failed: bass={bass:F4} voice={voice:F4} hiss={hiss:F4}");

        // Low sample-rate TTS safety (16 kHz) + extreme input clamping + stereo symmetry + exact tail length.
        var stereo = new IntercomProcessor(mode, 16000, 2);
        var loud = new float[400];
        for (int i = 0; i < loud.Length; i += 2) { loud[i] = 4.5f; loud[i + 1] = 4.5f; }
        stereo.ProcessInPlace(loud, loud.Length);
        for (int i = 0; i < loud.Length; i += 2)
        {
            Check(float.IsFinite(loud[i]) && Math.Abs(loud[i]) <= 0.9801f, $"{mode} output out of bounds: {loud[i]}");
            Check(Math.Abs(loud[i] - loud[i + 1]) < 1e-6f, $"{mode} stereo channels diverged");
        }
        int totalTail = 0, guard = 0;
        var tailBuf = new float[64];
        while (guard++ < 100)
        {
            int n = stereo.ReadTail(tailBuf);
            if (n == 0) break;
            totalTail += n;
        }
        Check(totalTail == stereo.TailFrames * 2 && stereo.TailFinished, $"{mode} tail frame mismatch: {totalTail}");
    }
});

Test("intercom setting defaults to Headset for new and upgraded settings while preserving explicit Off", () =>
{
    Check(new CheckerenList.App.AppSettings().Intercom == IntercomEffect.Headset, "fresh AppSettings did not default to Headset");
    string previous = CheckerenList.App.AppPaths.Data;
    string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        CheckerenList.App.AppPaths.Data = folder;
        File.WriteAllText(CheckerenList.App.AppPaths.SettingsFile, """{"Language":"tr"}""");
        var upgraded = new CheckerenList.App.SettingsStore();
        Check(upgraded.Current.Intercom == IntercomEffect.Headset, "upgraded settings without Intercom key did not default to Headset");

        upgraded.Current.Intercom = IntercomEffect.Off;
        upgraded.Save();
        var reloadedOff = new CheckerenList.App.SettingsStore();
        Check(reloadedOff.Current.Intercom == IntercomEffect.Off, "explicit Off selection was not preserved across save/load");

        File.WriteAllText(CheckerenList.App.AppPaths.SettingsFile, """{"Intercom":99}""");
        var invalid = new CheckerenList.App.SettingsStore();
        Check(invalid.Current.Intercom == IntercomEffect.Headset, "out-of-range Intercom enum did not recover to Headset");
    }
    finally
    {
        CheckerenList.App.AppPaths.Data = previous;
        try { Directory.Delete(folder, true); } catch { }
    }
});

Test("ATC audio holds checklists, restarts the 40-second silence window on a reply, and yields to Radio PTT", () =>
{
    foreach (var valid in new[] { "vPilot", "xPilot.exe", "TrackAudio", "PilotUI", "Altitude", "pilot_core_fs24", "BeyondATC", "SayIntentions", "FSHud", "Pilot2ATC" })
        Check(AtcProcessMatcher.IsAtcProcess(valid), $"expected ATC client match: {valid}");
    foreach (var blocked in new[] { "FlightSimulator2024", "FlightSimulator", "X-Plane", "CheckerenList", "Discord" })
        Check(!AtcProcessMatcher.IsAtcProcess(blocked), $"unexpected ATC client match: {blocked}");
    Check(AtcProcessMatcher.IsAtcProcess("TeamSpeak3", "TeamSpeak3, Mumble") && !AtcProcessMatcher.IsAtcProcess("CheckerenList", "CheckerenList"), "extra CSV filter failed");

    var gate = new AtcAudioGate(threshold: 0.02f, hangoverSeconds: 2.0);
    Check(!gate.Observe(0.005f, "vPilot", epoch), "noise triggered ATC gate");
    Check(gate.Observe(0.08f, "vPilot", epoch.AddSeconds(1)) && gate.ActiveSource == "vPilot", "speech did not open ATC gate");
    Check(gate.Observe(0.0f, "vPilot", epoch.AddSeconds(2.5)), "hangover dropped too early");
    Check(!gate.Observe(0.0f, "vPilot", epoch.AddSeconds(3.2)), "hangover did not release");

    var (session, speaker, _, _) = NewSession();
    int t = 0;
    Run(session, ref t, 3, parkedValues);
    session.Start(fenix.Checklists[0]);
    Check(session.Engine.State == RunState.Running, "checklist not running");
    speaker.Said.Clear();

    void Hear(double second, float peak) =>
        session.SetAtcAudio(gate.Observe(peak, "BeyondATC", epoch.AddSeconds(second), waitForReply: true));

    Hear(4, 0.08f);
    Check(session.Engine.State == RunState.Holding && session.HeldByAtc && speaker.Said.Count == 0, "ATC hold spoke or did not hold");
    Hear(43.9, 0);
    Check(session.Engine.State == RunState.Holding && speaker.Said.Count == 0, "ATC resumed before 40 seconds");
    Hear(43.95, 0.08f);
    Hear(83.9, 0);
    Check(session.Engine.State == RunState.Holding && speaker.Said.Count == 0, "ATC reply did not restart the wait");
    Hear(83.95, 0);
    Hear(84, 0);
    Check(session.Engine.State == RunState.Running && !session.HeldByAtc && speaker.Said.Count(line => line == "Resuming.") == 1,
        "ATC did not announce exactly one resume after 40 seconds");

    // If pilot transmits on Radio PTT while held by ATC, auto-resume yields to manual resume
    session.SetAtcAudio(true, autoResume: true);
    session.SetRadioPtt(true);
    session.SetRadioPtt(false);
    session.SetAtcAudio(false, autoResume: true);
    Check(session.Engine.State == RunState.Holding && !session.HeldByAtc, "Radio PTT did not cancel ATC auto-resume");

    // Manual hold by pilot is never auto-resumed by ATC finishing
    session.SetAtcAudio(true, autoResume: true);
    session.SetAtcAudio(false, autoResume: true);
    Check(session.Engine.State == RunState.Holding, "manual hold overridden by ATC");
});

Test("PMDG Options.ini read-only checker detects enabled, commented, and missing EnableDataBroadcast across variants", () =>
{
    Check(PmdgOptionsCheck.IsBroadcastEnabled("[SDK]\r\nEnableDataBroadcast=1"), "standard enabled INI rejected");
    Check(!PmdgOptionsCheck.IsBroadcastEnabled("[SDK]\r\n;EnableDataBroadcast=1"), "commented INI accepted");
    Check(!PmdgOptionsCheck.IsBroadcastEnabled("[Other]\r\nEnableDataBroadcast=1"), "wrong section accepted");

    string root = Path.Combine(Path.GetTempPath(), "pmdg_chk_" + Guid.NewGuid().ToString("N"));
    try
    {
        string w77w = Path.Combine(root, "pmdg-aircraft-77w", "work");
        string w77f = Path.Combine(root, "pmdg-aircraft-77f", "work");
        Directory.CreateDirectory(w77w);
        Directory.CreateDirectory(w77f);
        File.WriteAllText(Path.Combine(w77w, "777_Options.ini"), "[SDK]\nEnableDataBroadcast=1\n");
        File.WriteAllText(Path.Combine(w77f, "777_Options.ini"), "[General]\nFoo=1\n");

        var all = PmdgOptionsCheck.Inspect("pmdg-777", SimKind.Msfs2024, null, [root]);
        Check(all.State == PmdgBroadcastState.MissingBroadcast && all.EnabledFiles.Count == 1 && all.MissingFiles.Count == 1, "combined report wrong");

        var only77w = PmdgOptionsCheck.Inspect("pmdg-777", SimKind.Msfs2024, @"SimObjects\Airplanes\PMDG 777-300ER\aircraft.cfg", [root]);
        Check(only77w.State == PmdgBroadcastState.AllEnabled, "variant narrowing for 777-300ER failed");

        var only77f = PmdgOptionsCheck.Inspect("pmdg-777", SimKind.Msfs2024, @"SimObjects\Airplanes\PMDG 777F\aircraft.cfg", [root]);
        Check(only77f.State == PmdgBroadcastState.MissingBroadcast, "variant narrowing for 777F failed");
    }
    finally { try { Directory.Delete(root, true); } catch { } }
});

Test("SimBrief OFP parser converts lbs/kgs, imports PilotPing ID, and warns on low fuel", () =>
{
    string jsonLbs = """
    {
      "params": { "request_id": "991", "units": "lbs", "time_generated": "1760000000" },
      "general": { "icao_airline": "THY", "flight_number": "1923", "initial_altitude": "36000" },
      "origin": { "icao_code": "LTFM", "plan_rwy": "35L", "trans_alt": "10000" },
      "destination": { "icao_code": "LTFJ", "plan_rwy": "06R", "trans_level": "110" },
      "aircraft": { "icaocode": "B77W", "name": "B777-300ER" },
      "fuel": { "plan_ramp": "22046" },
      "weights": { "est_zfw": "380000", "est_tow": "402046" },
      "tlr": { "takeoff": { "runway": [ { "identifier": "35L", "flap_setting": "5", "speeds_v1": "144", "speeds_vr": "151", "speeds_v2": "158" } ] } }
    }
    """;
    using var doc = System.Text.Json.JsonDocument.Parse(jsonLbs);
    var plan = SimBriefClient.ParseJson(doc.RootElement);
    Check(plan.Callsign == "THY1923" && plan.Origin == "LTFM" && plan.Destination == "LTFJ", "header parse failed");
    Check(plan.BlockFuelKg is >= 9999 and <= 10001, $"lbs->kg conversion wrong: {plan.BlockFuelKg}");
    Check(plan.TransitionAltitudeFt == 10000 && plan.TransitionLevelFt == 11000, $"transition parse wrong: {plan.TransitionAltitudeFt}/{plan.TransitionLevelFt}");
    Check(plan.TakeoffFlaps == "5" && plan.V1 == 144 && plan.Vr == 151 && plan.V2 == 158, "TLR takeoff speeds wrong");

    var fuelItem = fenix.Checklists[0].Items.First(i => i.Id == "fuel_quantity");
    var lowSnap = Live(1, new Dictionary<string, double> { [Sig.FuelKg] = 9200 });
    var okSnap = Live(2, new Dictionary<string, double> { [Sig.FuelKg] = 10050 });
    Check(plan.ItemHint(fuelItem, lowSnap, FlightPhase.Parked, true) is { Warn: true }, "low fuel did not warn");
    Check(plan.ItemHint(fuelItem, okSnap, FlightPhase.Parked, true) is { Warn: false }, "sufficient fuel warned falsely");

    string tmp = Path.GetTempFileName();
    try
    {
        File.WriteAllText(tmp, """{"SimBriefId":"  456789  "}""");
        Check(SimBriefClient.TryReadPilotPingId(tmp) == "456789", "PilotPing ID import failed");
    }
    finally { try { File.Delete(tmp); } catch { } }
});

Test("SimBrief auto-refresh runs on start, new session, turnaround, and every 10 minutes while hiding Pilot ID", () =>
{
    var defaults = new CheckerenList.App.AppSettings();
    Check(defaults.HideSimBriefId && defaults.AutoFetchSimBrief, "HideSimBriefId and AutoFetchSimBrief must default to true");
    Check(SimBriefClient.MaskId("987654") == "••••••" && SimBriefClient.MaskId("") == "", "MaskId formatting wrong");

    // 1. Initial launch (lastFetchUtc == default) triggers auto-refresh when ID is present
    Check(SimBriefClient.ShouldAutoRefresh(true, "987654", false, epoch, default, false, false, "", ""), "startup refresh did not trigger");
    Check(!SimBriefClient.ShouldAutoRefresh(true, "   ", false, epoch, default, false, false, "", ""), "blank ID should never refresh");
    Check(!SimBriefClient.ShouldAutoRefresh(false, "987654", false, epoch, default, false, false, "", ""), "disabled autoFetch triggered");
    Check(!SimBriefClient.ShouldAutoRefresh(true, "987654", true, epoch, default, false, false, "", ""), "concurrent fetch triggered");

    // 2. 10-minute periodic cadence
    Check(!SimBriefClient.ShouldAutoRefresh(true, "987654", false, epoch.AddMinutes(9.9), epoch, true, false, "s1", "s1"), "polled before 10 minutes");
    Check(SimBriefClient.ShouldAutoRefresh(true, "987654", false, epoch.AddMinutes(10), epoch, true, false, "s1", "s1"), "did not poll at 10 minutes");

    // 3. New simulator session triggers immediately even within 10 minutes (unless replay)
    Check(SimBriefClient.ShouldAutoRefresh(true, "987654", false, epoch.AddMinutes(2), epoch, true, false, "s2", "s1"), "new live session did not trigger");
    Check(!SimBriefClient.ShouldAutoRefresh(true, "987654", false, epoch.AddMinutes(2), epoch, true, true, "s2", "s1"), "replay session triggered auto-fetch");

    // 4. Error messages never leak Pilot ID / URL
    string secretId = "987654321";
    try
    {
        SimBriefClient.FetchAsync(secretId, default, new HttpClient(new Status(HttpStatusCode.BadRequest))).GetAwaiter().GetResult();
        Check(false, "400 should fail");
    }
    catch (Exception ex) { Check(!ex.Message.Contains(secretId), "400 error leaked Pilot ID"); }

    try
    {
        SimBriefClient.FetchAsync(secretId, default, new HttpClient(new Refusing())).GetAwaiter().GetResult();
        Check(false, "offline should fail");
    }
    catch (Exception ex) { Check(!ex.Message.Contains(secretId), "offline error leaked Pilot ID"); }
});

Test("offline QR encoder produces valid ISO 18004 finder, timing, alignment, and dark modules", () =>
{
    var grid = QrCodeEncoder.Encode("http://192.168.1.42:8787/?k=A1B2C3D4");
    int n = grid.GetLength(0);
    Check(n == 29, $"expected Version 3 (29x29), got {n}");
    // Top-left, top-right, bottom-left finder centers must be dark; dark module (size-8, 8) must be dark
    Check(grid[3, 3] && grid[3, n - 4] && grid[n - 4, 3] && grid[n - 8, 8], "finder center or dark module missing");
    // Version 3 alignment center at (22, 22) must be dark surrounded by light ring
    Check(grid[22, 22] && !grid[21, 22] && grid[20, 22], "alignment pattern malformed");
});

Test("local kneeboard server enforces QR token, serves live state JSON, and dispatches touch commands", () =>
{
    string receivedAction = "", receivedId = "";
    using var server = new CheckerenList.App.KneeboardServer(
        () => """{"connected":true,"challenge":"Flaps?","response":"CONFIG 2"}""",
        (act, id, _) =>
        {
            if (id == "active") return Task.FromResult(false);
            receivedAction = act; receivedId = id ?? "";
            return Task.FromResult(true);
        });
    Check(server.Start(0) && server.Port > 0, "kneeboard failed to bind ephemeral port");
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

    var forbidden = http.GetAsync($"http://127.0.0.1:{server.Port}/api/state?k=WRONG").Result;
    Check(forbidden.StatusCode == HttpStatusCode.Forbidden, "invalid token was not rejected with 403");

    var html = http.GetStringAsync($"http://127.0.0.1:{server.Port}/?k={server.Token}").Result;
    Check(html.Contains("Mobile Checklist"), "HTML page missing");

    var state = http.GetStringAsync($"http://127.0.0.1:{server.Port}/api/state?k={server.Token}").Result;
    Check(state.Contains("Flaps?"), "state JSON missing");

    var post = http.PostAsync($"http://127.0.0.1:{server.Port}/api/cmd?k={server.Token}",
        new StringContent("""{"action":"start","id":"taxi"}""", Encoding.UTF8, "application/json")).Result;
    Check(post.IsSuccessStatusCode && receivedAction == "start" && receivedId == "taxi", "command dispatch failed");
    var conflict = http.PostAsync($"http://127.0.0.1:{server.Port}/api/cmd?k={server.Token}",
        new StringContent("""{"action":"start","id":"active"}""", Encoding.UTF8, "application/json")).Result;
    Check(conflict.StatusCode == HttpStatusCode.Conflict && receivedId == "taxi", "rejected command was not reported");
    var oldToken = server.Token;
    Check(server.Start(0) && server.Token.Length == 32 && server.Token != oldToken, "mobile pairing key was not rotated");
});

Test("kneeboard VR view serves high-contrast mode and companion 127.0.0.1 URL", () =>
{
    using var server = new CheckerenList.App.KneeboardServer(
        () => """{"connected":true,"listTitle":"Before start","challenge":"Parking brake?","response":"SET","items":[{"mark":"▶","challenge":"Parking brake?","answer":"SET","current":true},{"mark":"○","challenge":"Beacon?","answer":"ON","current":false}]}""",
        (_, _, _) => Task.FromResult(true));
    Check(server.Start(0) && server.Port > 0 && server.LocalPort == server.Port, "loopback kneeboard failed to start");
    string vrUrl = server.LocalUrl(vr: true);
    Check(vrUrl.StartsWith($"http://127.0.0.1:{server.LocalPort}/?k={server.Token}", StringComparison.Ordinal) && vrUrl.EndsWith("&vr=1", StringComparison.Ordinal),
        $"unexpected VR local URL: {vrUrl}");
    Check(server.PrimaryUrl(vr: true).EndsWith("&vr=1", StringComparison.Ordinal), "PrimaryUrl(vr: true) missing vr=1");

    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    var forbidden = http.GetAsync($"http://127.0.0.1:{server.LocalPort}/?k=WRONG&vr=1").Result;
    Check(forbidden.StatusCode == HttpStatusCode.Forbidden, "invalid token on VR URL was not rejected with 403");

    var html = http.GetStringAsync(vrUrl).Result;
    Check(html.Contains("id=\"vVr\"") && html.Contains("id=\"vPhone\"") && html.Contains("id=\"vrNextList\"") && html.Contains("params.get('vr') === '1'"),
        "VR kneeboard HTML structure missing");

    if (CheckerenList.App.KneeboardServer.BestLanIp() is { } lan && IPAddress.TryParse(lan, out var lanAddr))
    {
        Check(server.Start(0, lanAddr) && server.Port > 0 && server.LocalPort > 0, "LAN kneeboard failed to start companion 127.0.0.1 listener");
        string localVr = server.LocalUrl(vr: true);
        Check(localVr.StartsWith("http://127.0.0.1:", StringComparison.Ordinal) && localVr.EndsWith("&vr=1", StringComparison.Ordinal),
            $"companion local URL wrong: {localVr}");
        var localHtml = http.GetStringAsync(localVr).Result;
        var lanState = http.GetStringAsync($"http://{lan}:{server.Port}/api/state?k={server.Token}").Result;
        Check(localHtml.Contains("id=\"vVr\"") && lanState.Contains("Parking brake?"), "companion loopback or LAN endpoint failed");
    }
});

Test("VR kneeboard UI strings and v0.6.30 release notes are localized in all 10 languages", () =>
{
    (string Tr, string En)[] vrTexts =
    [
        ("VR Görünümü", "VR View"),
        ("Normal Görünüm", "Normal View"),
        ("Sıradaki maddeler", "Up next"),
        ("VR'da kullan (OpenKneeboard / OVR Toolkit / XSOverlay)", "Use in VR (OpenKneeboard / OVR Toolkit / XSOverlay)"),
        ("VR adresi (127.0.0.1)", "VR URL (127.0.0.1)"),
        ("VR adresini kopyala", "Copy VR URL"),
        ("VR görünümünü aç", "Open VR view"),
        ("Kopyalandı", "Copied"),
        ("Kneeboard'ı aç ve VR adresini al", "Start kneeboard & get VR URL")
    ];
    foreach (var (lang, _) in I18n.Languages)
    {
        foreach (var (tr, en) in vrTexts)
        {
            string value = I18n.T(lang, tr, en);
            Check(!string.IsNullOrWhiteSpace(value), $"empty VR translation for {lang}: {en}");
            if (lang != "en")
                Check(value != en, $"untranslated VR string in {lang}: {en}");
        }
    }
    var notes = ReleaseNotes.ToShow("0.6.28", new AppVersion(0, 6, 30), firstRun: false);
    Check(notes.Count == 1 && notes[0].Version == new AppVersion(0, 6, 30), "0.6.30 release notes missing");
    var enLines = notes[0].Lines("en");
    Check(enLines.Count == 2 && enLines[0].Contains("VR") && enLines[1].Contains("200%"), "0.6.30 release notes should cover VR and 200% volume");
    foreach (var (lang, _) in I18n.Languages)
    {
        var lines = notes[0].Lines(lang);
        Check(lines.Count == 2 && lines.All(l => !string.IsNullOrWhiteSpace(l)), $"empty 0.6.30 note for {lang}");
        if (lang != "en")
            Check(lines[0] != enLines[0] && lines[1] != enLines[1], $"untranslated 0.6.30 note for {lang}");
    }
});

Test("MSFS 2024 EFB loopback page works without QR token while state and commands need the EFB header", () =>
{
    string receivedAction = "";
    using var server = new CheckerenList.App.KneeboardServer(
        () => """{"connected":true,"challenge":"Flaps?","ui":{"confirm":"Onayla"}}""",
        (act, _, _) => { receivedAction = act; return Task.FromResult(true); });
    Check(server.Start(0) && server.Port > 0 && server.LocalPort == server.Port, "kneeboard failed to start");
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    string baseUrl = $"http://127.0.0.1:{server.LocalPort}";

    var ping = http.GetAsync(baseUrl + "/efb/ping").Result;
    Check(ping.IsSuccessStatusCode && ping.Headers.TryGetValues("Access-Control-Allow-Origin", out var cors) && cors.Contains("*"),
        "EFB ping missing CORS header");

    var page = http.GetStringAsync(baseUrl + "/efb").Result;
    Check(page.Contains("X-CheckerenList-EFB") && page.Contains("/api/state") && page.Contains("/api/cmd") && page.Contains("id=\"bOk\""),
        "EFB page HTML structure missing");

    var tokenless = http.GetAsync(baseUrl + "/api/state").Result;
    Check(tokenless.StatusCode == HttpStatusCode.Forbidden, "tokenless loopback state without the EFB header must be 403");

    // DNS rebinding: another host name resolving to 127.0.0.1 must not get the tokenless EFB shortcut.
    foreach (var (path, addHeader) in new[] { ("/efb/ping", false), ("/efb", false), ("/api/state", true), ("/api/cmd", true) })
    {
        using var spoof = new HttpRequestMessage(path == "/api/cmd" ? HttpMethod.Post : HttpMethod.Get, baseUrl + path);
        spoof.Headers.Host = "evil.example";
        if (addHeader) spoof.Headers.Add("X-CheckerenList-EFB", "1");
        if (path == "/api/cmd") spoof.Content = new StringContent("""{"action":"confirm"}""", Encoding.UTF8, "application/json");
        var rejected = http.SendAsync(spoof).Result;
        Check(rejected.StatusCode == HttpStatusCode.Forbidden, $"spoofed Host must be rejected on {path} (got {rejected.StatusCode})");
    }

    // Duplicate Host headers are refused as well (RFC 9112).
    using (var raw = new System.Net.Sockets.TcpClient())
    {
        raw.Connect(IPAddress.Loopback, server.LocalPort);
        using var rawStream = raw.GetStream();
        byte[] duplicateHost = Encoding.ASCII.GetBytes(
            $"GET /efb HTTP/1.1\r\nHost: 127.0.0.1:{server.LocalPort}\r\nHost: evil.example\r\nConnection: close\r\n\r\n");
        rawStream.Write(duplicateHost);
        using var reader = new StreamReader(rawStream, Encoding.ASCII);
        string statusLine = reader.ReadLine() ?? "";
        Check(statusLine.Contains("403"), $"duplicate Host must be rejected (got '{statusLine}')");
    }

    using (var options = new HttpRequestMessage(HttpMethod.Options, baseUrl + "/efb/ping"))
    {
        options.Headers.Add("Origin", "coui://html_ui");
        options.Headers.Add("Access-Control-Request-Method", "GET");
        options.Headers.Add("Access-Control-Request-Private-Network", "true");
        var preflight = http.SendAsync(options).Result;
        Check(preflight.IsSuccessStatusCode && preflight.Headers.TryGetValues("Access-Control-Allow-Private-Network", out var pna) && pna.Contains("true"),
            "EFB ping preflight must allow private network access");
    }

    var rootPage = http.GetAsync(baseUrl + "/?k=" + server.Token).Result;
    Check(rootPage.Headers.TryGetValues("X-Frame-Options", out var frame) && frame.Contains("DENY"), "mobile page must refuse framing");

    using (var stateReq = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/api/state"))
    {
        stateReq.Headers.Add("X-CheckerenList-EFB", "1");
        var state = http.SendAsync(stateReq).Result;
        Check(state.IsSuccessStatusCode && state.Content.ReadAsStringAsync().Result.Contains("Flaps?"), "EFB header state read failed");
    }
    using (var cmdReq = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/api/cmd"))
    {
        cmdReq.Headers.Add("X-CheckerenList-EFB", "1");
        cmdReq.Content = new StringContent("""{"action":"confirm"}""", Encoding.UTF8, "application/json");
        var cmd = http.SendAsync(cmdReq).Result;
        Check(cmd.IsSuccessStatusCode && receivedAction == "confirm", "EFB header command dispatch failed");
    }

    if (CheckerenList.App.KneeboardServer.BestLanIp() is { } lan && IPAddress.TryParse(lan, out var lanAddr))
    {
        Check(server.Start(0, lanAddr) && server.Port > 0, "LAN kneeboard failed to start");
        var lanEfb = http.GetAsync($"http://{lan}:{server.Port}/efb").Result;
        Check(lanEfb.StatusCode == HttpStatusCode.Forbidden, "EFB page must not be served to LAN clients without a token");
        using var lanCmd = new HttpRequestMessage(HttpMethod.Get, $"http://{lan}:{server.Port}/api/state");
        lanCmd.Headers.Add("X-CheckerenList-EFB", "1");
        Check(http.SendAsync(lanCmd).Result.StatusCode == HttpStatusCode.Forbidden, "EFB header must not bypass the token from the LAN");
    }

    // The copilot link uses the same server class but must never expose the EFB shortcut.
    using var copilot = new CheckerenList.App.KneeboardServer(
        () => """{"connected":true,"challenge":"Flaps?"}""", (_, _, _) => Task.FromResult(true), allowEfbClients: false);
    Check(copilot.Start(0) && copilot.LocalPort == copilot.Port, "copilot-style server failed to start");
    string copilotBase = $"http://127.0.0.1:{copilot.LocalPort}";
    Check(http.GetAsync(copilotBase + "/efb").Result.StatusCode == HttpStatusCode.Forbidden, "copilot link must not serve /efb without a token");
    Check(http.GetAsync(copilotBase + "/efb/ping").Result.StatusCode == HttpStatusCode.Forbidden, "copilot link must not answer /efb/ping without a token");
    using (var copilotState = new HttpRequestMessage(HttpMethod.Get, copilotBase + "/api/state"))
    {
        copilotState.Headers.Add("X-CheckerenList-EFB", "1");
        Check(http.SendAsync(copilotState).Result.StatusCode == HttpStatusCode.Forbidden, "copilot link must not accept the EFB header shortcut");
    }
    Check(http.GetStringAsync($"{copilotBase}/api/state?k={copilot.Token}").Result.Contains("Flaps?"), "copilot link token access broken");
});

Test("MSFS 2024 EFB package uses UserCfg, installs only its own folder and stays in sync with the app version", () =>
{
    string temp = Path.Combine(Path.GetTempPath(), "cl-efb-test-" + Guid.NewGuid().ToString("N"));
    try
    {
        string packages = Path.Combine(temp, "Packages");
        string community = Path.Combine(packages, "Community");
        string cfgDir = Path.Combine(temp, "LocalCache");
        Directory.CreateDirectory(community);
        Directory.CreateDirectory(cfgDir);
        string cfg = Path.Combine(cfgDir, "UserCfg.opt");
        File.WriteAllText(cfg, "Version 66\r\nInstalledPackagesPath \"" + packages + "\"\r\n");
        Check(CheckerenList.App.MsfsEfb.ParseInstalledPackagesPath(File.ReadAllText(cfg)) == packages, "UserCfg InstalledPackagesPath not parsed");
        Check(CheckerenList.App.MsfsEfb.FindCommunityFolder(cfg) == community, "Community folder not resolved from UserCfg");
        var candidates = CheckerenList.App.MsfsEfb.UserCfgCandidates();
        Check(candidates.Count == 2 && candidates[0].EndsWith(@"Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\UserCfg.opt", StringComparison.Ordinal) &&
            candidates[1].EndsWith(@"Microsoft Flight Simulator 2024\UserCfg.opt", StringComparison.Ordinal),
            "Store and Steam UserCfg.opt paths missing");

        string bundle = Path.Combine(temp, "efb", "checkerenlist-efb");
        string appDir = Path.Combine(bundle, "html_ui", "efb_ui", "efb_apps", "CheckerenList");
        Directory.CreateDirectory(appDir);
        File.WriteAllText(Path.Combine(bundle, "manifest.json"), """{"package_version":"9.9.9"}""");
        File.WriteAllText(Path.Combine(bundle, "layout.json"), "{}");
        File.WriteAllText(Path.Combine(appDir, "CheckerenList.js"), "// test");
        Check(CheckerenList.App.MsfsEfb.FindBundledPackageDir(temp) == bundle, "bundled EFB package not found");
        Check(CheckerenList.App.MsfsEfb.ReadPackageVersion(bundle) == "9.9.9", "package version not read");

        Directory.CreateDirectory(Path.Combine(community, "other-addon"));
        File.WriteAllText(Path.Combine(community, "other-addon", "keep.txt"), "keep");
        Check(CheckerenList.App.MsfsEfb.InstalledVersion(community) is null, "package should not be installed yet");
        var result = CheckerenList.App.MsfsEfb.Install(bundle, community);
        Check(result.Ok && CheckerenList.App.MsfsEfb.InstalledVersion(community) == "9.9.9", "EFB package install failed: " + result.Error);
        Check(File.Exists(Path.Combine(community, "checkerenlist-efb", "html_ui", "efb_ui", "efb_apps", "CheckerenList", "CheckerenList.js")),
            "EFB app file missing after install");
        Check(File.Exists(Path.Combine(community, "other-addon", "keep.txt")), "install touched another Community package");

        string manualCommunity = Path.Combine(temp, "OtherPackages", "Community");
        string invalidFolder = Path.Combine(temp, "NotCommunity");
        string community2024 = Path.Combine(temp, "Packages2024", "Community2024");
        Directory.CreateDirectory(manualCommunity);
        Directory.CreateDirectory(invalidFolder);
        Directory.CreateDirectory(community2024);
        Check(CheckerenList.App.MsfsEfb.IsUsableCommunityFolder(manualCommunity) && !CheckerenList.App.MsfsEfb.IsUsableCommunityFolder(invalidFolder),
            "Community folder validation wrong");
        Check(CheckerenList.App.MsfsEfb.IsUsableCommunityFolder(community2024), "Community2024 must be accepted");
        Check(CheckerenList.App.MsfsEfb.FindCommunityFolder(cfg, manualCommunity) == Path.GetFullPath(manualCommunity),
            "manual Community folder override was not preferred over UserCfg");
        Check(CheckerenList.App.MsfsEfb.FindCommunityFolder(cfg, invalidFolder) is null,
            "an invalid manual Community folder must not silently fall back");
        Check(!CheckerenList.App.MsfsEfb.Install(bundle, invalidFolder).Ok, "install must reject a folder not named Community");

        Check(CheckerenList.App.MsfsEfb.CompareVersions("0.6.32", "0.6.31") > 0 &&
              CheckerenList.App.MsfsEfb.CompareVersions("0.6.31", "0.6.31") == 0 &&
              CheckerenList.App.MsfsEfb.CompareVersions("0.6.31.0", "0.6.31") == 0 &&
              CheckerenList.App.MsfsEfb.CompareVersions("0.6.32-beta", "0.6.32") < 0 &&
              CheckerenList.App.MsfsEfb.CompareVersions("0.6.32", "0.6.32-beta") > 0 &&
              CheckerenList.App.MsfsEfb.CompareVersions("0.6.30", "0.6.31") < 0, "version comparison wrong");
        Check(CheckerenList.App.MsfsEfb.CompareVersions("-1.-2", "0.0.0") == 0 &&
              CheckerenList.App.MsfsEfb.CompareVersions("-1.0.0", "0.0.0") == 0, "negative version components must clamp to zero");
        Check(CheckerenList.App.MsfsEfb.IsPackageComplete(community) && !CheckerenList.App.MsfsEfb.NeedsInstallOrUpdate(community, bundle),
            "whole installed package should be up to date");
        File.Delete(Path.Combine(community, "checkerenlist-efb", "html_ui", "efb_ui", "efb_apps", "CheckerenList", "CheckerenList.js"));
        Check(!CheckerenList.App.MsfsEfb.IsPackageComplete(community) && CheckerenList.App.MsfsEfb.NeedsInstallOrUpdate(community, bundle),
            "a partial package must be offered for repair");
        Check(CheckerenList.App.MsfsEfb.Install(bundle, community).Ok && CheckerenList.App.MsfsEfb.IsPackageComplete(community),
            "repair install failed");
        File.WriteAllText(Path.Combine(community, "checkerenlist-efb", "html_ui", "efb_ui", "efb_apps", "CheckerenList", "CheckerenList.js"), "");
        Check(!CheckerenList.App.MsfsEfb.IsPackageComplete(community) && CheckerenList.App.MsfsEfb.NeedsInstallOrUpdate(community, bundle),
            "an empty app file must not count as a complete package");
        Directory.Delete(Path.Combine(community, "checkerenlist-efb"), true);
        Check(CheckerenList.App.MsfsEfb.NeedsInstallOrUpdate(community, bundle), "missing package must need installation");
    }
    finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    var defaults = new CheckerenList.App.AppSettings();
    Check(defaults.EfbCommunityFolder == "" && !defaults.EfbStartupPromptDisabled && !defaults.KneeboardEnabled, "new EFB settings defaults wrong");

    string? repoBundle = CheckerenList.App.MsfsEfb.FindBundledPackageDir(root);
    Check(repoBundle is not null, "repository EFB package is missing (run efb/build.ps1)");
    string version = CheckerenList.App.MsfsEfb.ReadPackageVersion(repoBundle!) ?? "";
    string js = File.ReadAllText(Path.Combine(repoBundle!, "html_ui", "efb_ui", "efb_apps", "CheckerenList", "CheckerenList.js")).Replace("\r\n", "\n");
    var appVersion = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(root, "src", "CheckerenList.App", "CheckerenList.App.csproj")), @"<Version>([^<]+)</Version>");
    Check(appVersion.Success && version == appVersion.Groups[1].Value, "EFB package version must match the app version (run efb/build.ps1)");
    Check(version.Length > 0 && js.Contains($"var VERSION = '{version}';") && js.Contains("http://127.0.0.1:8787/efb"),
        "EFB package version or loopback URL is out of sync");
});

Test("MSFS 2024 EFB settings strings are localized in all 10 languages", () =>
{
    (string Tr, string En)[] efbTexts =
    [
        ("MSFS 2024 EFB tablet uygulaması", "MSFS 2024 EFB tablet app"),
        ("EFB uygulaması", "EFB app"),
        ("CheckerenList'i MSFS 2024'ün uçak içi EFB tabletine uygulama olarak ekler; VR'da kokpitteki EFB'den açılır. Mobil Checklist sunucusunu da açar. Kurduktan sonra MSFS'i yeniden başlat.",
         "Adds CheckerenList as an app on the MSFS 2024 in-cockpit EFB tablet; open it from the cockpit EFB in VR. Also starts the Mobile Checklist server. Restart MSFS after installing."),
        ("EFB uygulamasını kur", "Install EFB app"),
        ("✓ Kurulu (sürüm {0})", "✓ Installed (version {0})"),
        ("Kurulu değil", "Not installed"),
        ("MSFS 2024 Community klasörü bulunamadı. MSFS 2024'ü bir kez açıp kapatınca burada görünür.",
         "MSFS 2024 Community folder not found. Open MSFS 2024 once and it will show up here."),
        ("✓ EFB uygulaması kuruldu. MSFS açıksa yeniden başlat; uçak içi EFB'de CheckerenList'i seç.",
         "✓ EFB app installed. Restart MSFS if it is running, then pick CheckerenList in the in-cockpit EFB."),
        ("EFB uygulaması kurulamadı: {0}", "Could not install the EFB app: {0}"),
        ("EFB paketi bu kurulumda bulunamadı.", "EFB package was not found in this installation."),
        ("Kurulu sürüm {0} → yeni sürüm {1}", "Installed version {0} → new version {1}"),
        ("EFB uygulamasını güncelle", "Update EFB app"),
        ("Community klasörünü seç", "Choose Community folder"),
        ("Klasör değiştir...", "Change folder..."),
        ("Otomatik bul", "Detect automatically"),
        ("Seçilen klasörün adı Community olmalı.", "The selected folder must be named Community."),
        ("Community klasörü", "Community folder"),
        ("Açılışta öner", "Offer at startup"),
        ("CheckerenList açılırken MSFS 2024 EFB uygulaması kurulu değilse veya güncel değilse kurmayı öner",
         "When CheckerenList starts, offer to install the MSFS 2024 EFB app if it is missing or outdated"),
        ("Şimdi değil", "Not now"),
        ("Bir daha sorma", "Don't ask again"),
        ("CheckerenList EFB uygulamasını kur", "Install the CheckerenList EFB app"),
        ("CheckerenList EFB uygulamasını güncelle", "Update the CheckerenList EFB app"),
        ("Kapat", "Close")
    ];
    foreach (var (lang, _) in I18n.Languages)
    {
        foreach (var (tr, en) in efbTexts)
        {
            string value = I18n.T(lang, tr, en);
            Check(!string.IsNullOrWhiteSpace(value), $"empty EFB translation for {lang}: {en}");
            if (lang != "en")
                Check(value != en, $"untranslated EFB string in {lang}: {en}");
        }
    }
});

Test("FSLabs A321neo uses approved A32X checklist with consensus triggers while unapproved drafts stay hidden", () =>
{
    Check(load.Profiles.All(p => p.Id != "fbw-a380x"), "draft profile fbw-a380x leaked into shipped profiles");

    var fslabs = load.Profiles.Single(p => p.Id == "a32x-fslabs");
    Check(fslabs.Checklists.Single(c => c.Id == "after_start").Trigger is { AutoStart: false } &&
          fslabs.Checklists.Single(c => c.Id == "taxi").Trigger!.HoldSeconds == 600, "FSLabs after_start / taxi triggers wrong");
    Check(fslabs.Checklists.Single(c => c.Id == "taxi").Items.Single(i => i.Id == "flaps_setting").Options.All(o => o.When is null),
          "FSLabs flaps should stay with pilot without unverified comparison");
});

Test("LandingAnalysis scores centerline aimpoint touchdown and penalizes hard off-centerline landing", () =>
{
    var rwy = new LandingRunway("LTFJ", "06R", 40.898, 29.309, 47, 3000, 45, 0);
    const double metersPerDegree = Math.PI * 6371008.8 / 180;
    (double Lat, double Lon) AtRunway(double fromThresholdM, double crossM)
    {
        double h = rwy.HeadingDeg * Math.PI / 180, along = fromThresholdM - rwy.LengthM / 2;
        double north = along * Math.Cos(h) - crossM * Math.Sin(h);
        double east = along * Math.Sin(h) + crossM * Math.Cos(h);
        return (rwy.Latitude + north / metersPerDegree, rwy.Longitude + east / (metersPerDegree * Math.Cos(rwy.Latitude * Math.PI / 180)));
    }

    var pGood = AtRunway(395, 0.6);
    var good = LandingAnalysis.Assess(new LandingContact(-162, 138, 4.1, -0.8, pGood.Lat, pGood.Lon, 47.2, 47.0, 1.12, 135, 16)
        { GroundSpeedKt = 140 }, [rwy], "Fenix A320");
    Check(good.Runway == "LTFJ 06R" && good.Score is >= 92, $"expected >=92 score on LTFJ 06R, got {good.Score} ({good.Runway})");
    Check(good.WindBonus > 0 && Math.Abs((good.ThresholdM ?? 0) - 395) < 2, "crosswind bonus or threshold distance wrong");

    var pHard = AtRunway(950, 18.0);
    var hard = LandingAnalysis.Assess(new LandingContact(-520, 148, 8.2, 7.5, pHard.Lat, pHard.Lon, 55.0, 48.0, 1.95, 47, 5)
        { GroundSpeedKt = 145 }, [rwy], "PMDG 737-800");
    Check(hard.Score is < 50 && hard.BaseScore > hard.Score, $"hard off-centerline landing was not penalized: {hard.Score}");

    var demo = LandingReportFormatter.CreateDemoFlight(epoch);
    string plainTr = LandingReportFormatter.Plain(demo, 0, tr: true);
    Check(plainTr.Contains("LTFM → LTFJ") && plainTr.Contains("Checklist karnesi: 11/11 checklist") && plainTr.Contains("/100"),
        "formatted landing report missing route, score or checklist debrief");
});

Test("FlightJournalTracker records live flight lifecycle and FlightJournalStore imports PilotPing flights read-only", () =>
{
    var tempRoot = Directory.CreateTempSubdirectory("cl-journal-").FullName;
    var fakePilotPing = Directory.CreateTempSubdirectory("pp-journal-").FullName;
    try
    {
        var rwyDep = new LandingRunway("LTFM", "35L", 41.275, 28.752, 354, 3750, 60, 0);
        var rwyArr = new LandingRunway("LTFJ", "06R", 40.898, 29.309, 47, 3000, 45, 0);
        const double metersPerDegree = Math.PI * 6371008.8 / 180;
        double h = rwyArr.HeadingDeg * Math.PI / 180, along = 400 - rwyArr.LengthM / 2;
        double tdLat = rwyArr.Latitude + (along * Math.Cos(h)) / metersPerDegree;
        double tdLon = rwyArr.Longitude + (along * Math.Sin(h)) / (metersPerDegree * Math.Cos(rwyArr.Latitude * Math.PI / 180));

        var store = new FlightJournalStore(tempRoot);
        Check(store.Initialize() is null, "empty store should have no recovery flight");
        var tracker = new FlightJournalTracker();
        int completedEvents = 0;
        tracker.LandingCompleted += _ => completedEvents++;

        var ac = new AircraftIdentity("Turkish Airlines", @"SimObjects\Airplanes\FNX_32X\presets\fnx\FNX_320_CFM_SL\config\aircraft.cfg");
        var ofp = new SimBriefPlan { Callsign = "THY241", Origin = "LTFM", Destination = "LTFJ", AircraftIcao = "A320", BlockFuelKg = 6800 };
        var debrief = new ChecklistDebrief(11, 11, 32, 8, 0);

        Snapshot Snap(int sec, bool onGround, double gs, double agl, double lat, double lon, double vs, double pb = 0, LandingContact? contact = null, DateTimeOffset? stamp = null)
        {
            var t = epoch.AddSeconds(sec);
            var sigs = new Dictionary<string, SignalSample>
            {
                [Sig.OnGround] = new(onGround ? 1 : 0, t),
                [Sig.GroundSpeed] = new(gs, t),
                [Sig.Ias] = new(Math.Max(gs, 138), t),
                [Sig.Agl] = new(agl, t),
                [Sig.Latitude] = new(lat, t),
                [Sig.Longitude] = new(lon, t),
                [Sig.VerticalSpeed] = new(vs, t),
                [Sig.ParkBrake] = new(pb, t),
                [Sig.Engine1] = new(pb > 0.5 && sec > 80 ? 0 : 1, t),
                [Sig.Engine2] = new(pb > 0.5 && sec > 80 ? 0 : 1, t)
            };
            return new Snapshot
            {
                Sim = SimKind.Msfs2024,
                Connected = true,
                Time = t,
                Session = "sess-1",
                Aircraft = ac,
                Signals = sigs,
                LandingRunways = [rwyDep, rwyArr],
                LandingContact = contact,
                LandingContactStamp = stamp,
                ReadLandingReplay = () => [new LandingReplayFrame(-5, tdLat, tdLon, 60, 140, -650, 1.0, false), new LandingReplayFrame(0, tdLat, tdLon, 0, 137, -155, 1.13, true)]
            };
        }

        // Ground -> Takeoff -> Climb/Cruise -> Approach -> Touchdown -> Parked
        store.Save(tracker.Observe(Snap(0, true, 0, 0, 41.275, 28.752, 0, pb: 1), FlightPhase.Parked, ofp, "VATSIM", debrief, epoch));
        store.Save(tracker.Observe(Snap(5, false, 155, 120, 41.280, 28.755, 1800), FlightPhase.Takeoff, ofp, "VATSIM", debrief, epoch.AddSeconds(5)));
        store.Save(tracker.Observe(Snap(10, false, 175, 650, 41.290, 28.765, 2100), FlightPhase.Climb, ofp, "VATSIM", debrief, epoch.AddSeconds(10)));
        store.Save(tracker.Observe(Snap(30, false, 290, 8500, 41.050, 29.050, 0), FlightPhase.Cruise, ofp, "VATSIM", debrief, epoch.AddSeconds(30)));
        store.Save(tracker.Observe(Snap(50, false, 142, 400, 40.885, 29.290, -700), FlightPhase.Approach, ofp, "VATSIM", debrief, epoch.AddSeconds(50)));

        var tdStamp = epoch.AddSeconds(56);
        var tdContact = new LandingContact(-155, 137, 4.0, -0.5, tdLat, tdLon, 47.0, 47.0, 1.13, 50, 6) { GroundSpeedKt = 135 };
        store.Save(tracker.Observe(Snap(56, true, 132, 0, tdLat, tdLon, -155, 0, tdContact, tdStamp), FlightPhase.Landing, ofp, "VATSIM", debrief, tdStamp));
        store.Save(tracker.Observe(Snap(60, true, 75, 0, tdLat, tdLon, 0, 0, tdContact, tdStamp), FlightPhase.AfterLanding, ofp, "VATSIM", debrief, epoch.AddSeconds(60)));
        store.Save(tracker.Observe(Snap(110, true, 0, 0, tdLat, tdLon, 0, pb: 1), FlightPhase.Parked, ofp, "VATSIM", debrief, epoch.AddSeconds(110)));

        Check(completedEvents >= 1, "LandingCompleted did not fire");
        var saved = store.List();
        Check(saved.Length == 1 && saved[0].State == JournalState.Completed, "completed flight was not persisted");
        Check(saved[0].Departure == "LTFM" && saved[0].Arrival == "LTFJ" && saved[0].Score is >= 90 && saved[0].ChecklistsDone == 11,
            $"unexpected header: {saved[0]}");
        var loaded = store.Read(saved[0].Id)!;
        Check(loaded.Landings.Length == 1 && loaded.Landings[0].Assessment?.Runway == "LTFJ 06R", "persisted landing assessment missing");
        string blocked = Path.Combine(tempRoot, "blocked");
        File.WriteAllText(blocked, "not a directory");
        var failedWrite = new FlightJournalStore(blocked).Save([loaded]);
        Check(failedWrite.Count == 1 && failedWrite[0].Flight.Header.Id == loaded.Header.Id,
            "disk failure did not return the flight for retry");

        // Verify PilotPing 2-line .flight read-only import compatibility (without CheckerenList's extra fields in JSON)
        var ppId = Guid.NewGuid();
        string ppHeaderJson = $$"""{"Id":"{{ppId}}","Started":"2026-11-28T18:00:00+00:00","LastSeen":"2026-11-28T19:15:00+00:00","Landed":"2026-11-28T19:10:00+00:00","Departure":"LTAC","Arrival":"LTAI","Aircraft":"Boeing 737-800","Callsign":"PGT412","Network":"VATSIM","Simulator":"MSFS 2024","State":1,"DistanceNm":242.5,"AirSeconds":4200,"LandingCount":1,"Rate":-142,"PeakG":1.11,"Score":94,"PartialStart":false,"Results":[{"Time":"2026-11-28T19:10:00+00:00","Rate":-142,"Score":94}]}""";
        string ppFlightJson = $$"""{"Header":{{ppHeaderJson}},"Track":[],"Planned":[],"Timeline":[],"Landings":[],"LegacyReport":null,"SchemaVersion":1}""";
        string ppFile = Path.Combine(fakePilotPing, ppId.ToString("N") + ".flight");
        File.WriteAllText(ppFile, ppHeaderJson + "\n" + ppFlightJson);

        Check(store.CountPilotPingAvailable(fakePilotPing) == 1, "PilotPing available count wrong");
        Check(store.ImportFromPilotPing(fakePilotPing) == 1, "PilotPing import failed");
        Check(store.ImportFromPilotPing(fakePilotPing) == 0, "duplicate PilotPing import occurred");
        Check(File.Exists(ppFile), "source PilotPing file was modified or deleted");
        Check(store.List().Any(x => x.Id == ppId && x.Departure == "LTAC" && x.Arrival == "LTAI" && x.Score == 94), "imported PilotPing header mismatch");
    }
    finally
    {
        Directory.Delete(tempRoot, true);
        Directory.Delete(fakePilotPing, true);
    }
});

Test("AutoTurnaroundDetector detects refueling, new SimBrief OFP, and departure prep without interrupting Parking or false-firing on Securing", () =>
{
    var det = new AutoTurnaroundDetector();
    var leg1Plan = new SimBriefPlan { RequestId = "101", Origin = "LTFM", Destination = "LTFJ", GeneratedUtc = epoch };
    var parkingDef = fenix.Checklists.Single(c => c.Id == "parking");
    var securingDef = fenix.Checklists.Single(c => c.Id == "securing");

    Snapshot GateSnap(int sec, double fuelKg, double beacon = 0, double belts = 0)
    {
        var t = epoch.AddSeconds(sec);
        return Live(sec, new Dictionary<string, double>
        {
            [Sig.OnGround] = 1,
            [Sig.GroundSpeed] = 0,
            [Sig.Engine1] = 0,
            [Sig.Engine2] = 0,
            [Sig.ParkBrake] = 1,
            [Sig.FuelKg] = fuelKg,
            [Sig.Beacon] = beacon,
            ["a32x.beacon"] = beacon,
            ["a32x.seatBelts"] = belts
        });
    }

    // 1. Normal end-of-day power-down (APU burns fuel down, switches stay OFF) never false-triggers
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [securingDef], GateSnap(0, 2400), leg1Plan, "LTFJ", epoch) == TurnaroundReason.None, "t=0");
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [securingDef], GateSnap(40, 2385), leg1Plan, "LTFJ", epoch.AddSeconds(40)) == TurnaroundReason.None, "end-of-day false trigger");

    // 2. Refueling (+350 kg) latches while Parking checklist is active, waits for Parking to end, then fires and clears Securing
    Check(det.Observe(true, true, FlightPhase.Parked, true, false, [parkingDef], GateSnap(45, 2760), leg1Plan, "LTFJ", epoch.AddSeconds(45)) == TurnaroundReason.None, "interrupted active Parking");
    Check(det.Observe(true, true, FlightPhase.Parked, true, false, [parkingDef], GateSnap(49, 2780), leg1Plan, "LTFJ", epoch.AddSeconds(49)) == TurnaroundReason.None, "interrupted active Parking 2");
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [securingDef], GateSnap(52, 2800), leg1Plan, "LTFJ", epoch.AddSeconds(52)) == TurnaroundReason.Refueling, "refueling did not fire after Parking finished");

    // 3. New SimBrief OFP triggers only when departing the arrival airport
    det.Reset();
    det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(0, 2200), leg1Plan, "LTFJ", epoch);
    var foreignPlan = new SimBriefPlan { RequestId = "102", Origin = "EGLL", Destination = "LFPG", GeneratedUtc = epoch.AddSeconds(25) };
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(25, 2200), foreignPlan, "LTFJ", epoch.AddSeconds(25)) == TurnaroundReason.None, "mismatched origin OFP triggered turnaround");
    var leg2Plan = new SimBriefPlan { RequestId = "103", Origin = "LTFJ", Destination = "LTAI", GeneratedUtc = epoch.AddSeconds(30) };
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(27, 2200), foreignPlan, null, epoch.AddSeconds(27)) == TurnaroundReason.None, "unknown arrival allowed unrelated OFP");
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], Live(28, new Dictionary<string, double> { [Sig.FuelKg] = 2200 }), leg2Plan, "LTFJ", epoch.AddSeconds(28)) == TurnaroundReason.None, "missing ground state or speed allowed new leg");
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(30, 2200), leg2Plan, "LTFJ", epoch.AddSeconds(30)) == TurnaroundReason.SimBriefNewLeg, "matching new SimBrief OFP did not trigger");

    // 3b. After the baseline, an old OFP (4 days) or one without a generation time from the arrival airport never starts a leg
    det.Reset();
    det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(0, 2200), leg1Plan, "LTFJ", epoch);
    var oldPlan = new SimBriefPlan { RequestId = "099", Origin = "LTFJ", Destination = "LTAI", GeneratedUtc = epoch.AddDays(-4) };
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(30, 2200), oldPlan, "LTFJ", epoch.AddSeconds(30)) == TurnaroundReason.None, "four-day-old OFP started a new leg");
    var undatedPlan = new SimBriefPlan { RequestId = "098", Origin = "LTFJ", Destination = "LTAI" };
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(35, 2200), undatedPlan, "LTFJ", epoch.AddSeconds(35)) == TurnaroundReason.None, "OFP without generation time started a new leg");
    var backHomePlan = new SimBriefPlan { RequestId = "097", Origin = "LTFJ", Destination = "LTFJ", GeneratedUtc = epoch.AddSeconds(38) };
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(38, 2200), backHomePlan, "LTFJ", epoch.AddSeconds(38)) == TurnaroundReason.None, "OFP ending at the arrival airport started a new leg");
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(40, 2200), leg2Plan, "LTFJ", epoch.AddSeconds(40)) == TurnaroundReason.SimBriefNewLeg, "fresh OFP after an old one did not trigger");

    // 4. SeatBelts/Beacon OFF -> ON triggers DeparturePrep AND preserveSeenOff lets Before start fire immediately
    det.Reset();
    var (sess, spk, trust, _) = NewSession();
    trust.Set(Verifier.TrustKey(fenix, SimKind.Msfs2024, "a32x.beacon"), true);
    sess.Tick(GateSnap(1, 3000, beacon: 1), epoch.AddSeconds(1));   // prove L:Var exists from Leg 1
    sess.Tick(GateSnap(10, 3000, beacon: 0), epoch.AddSeconds(10)); // seenOff records before_start a32x.beacon==0
    det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(10, 3000, beacon: 0, belts: 0), leg1Plan, "LTFJ", epoch.AddSeconds(10));
    det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(42, 3000, beacon: 0, belts: 0), leg1Plan, "LTFJ", epoch.AddSeconds(42));
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(44, 3000, beacon: 1, belts: 1), leg1Plan, "LTFJ", epoch.AddSeconds(44)) == TurnaroundReason.None, "beacon <3s fired early");
    Check(det.Observe(true, true, FlightPhase.Parked, false, false, [], GateSnap(48, 3000, beacon: 1, belts: 1), leg1Plan, "LTFJ", epoch.AddSeconds(48)) == TurnaroundReason.DeparturePrep, "beacon/belts OFF->ON did not fire");

    Check(sess.StartNewLeg(preserveSeenOff: true, autoReason: "DeparturePrep"), "StartNewLeg failed");
    for (int t = 48; t <= 54; t++)
        sess.Tick(GateSnap(t, 3000, beacon: 1, belts: 1), epoch.AddSeconds(t));
    Check(sess.Engine.Checklist?.Id == "before_start" || sess.Offer?.Id == "before_start", "preserveSeenOff did not keep beacon transition for Before start");
});

Test("PMDG 777 and iniBuilds A350 ECL prompts use observed visibility and completion", () =>
{
    // 1. Pmdg777X binary decoder offsets for EFIS_Display (536..541), ECL_ChecklistComplete (588..597), door, fuel pumps, anti-ice, emer lights
    var block = new byte[Pmdg777X.Size];
    block[542] = 5; // 777F written
    Check(Pmdg777X.TryRead("PMDG777:eclOpen", block, out double ecl0) && ecl0 == 0, "closed CHKL read as open");
    block[539] = 7; // Lower DU = CHKL (7)
    Check(Pmdg777X.TryRead("PMDG777:eclOpen", block, out double ecl1) && ecl1 == 1, "open CHKL not detected");
    block[588] = 1; // PREFLIGHT complete
    block[589] = 0; // BEFORE_START incomplete
    Check(Pmdg777X.TryRead("PMDG777:eclComplete0", block, out double c0) && c0 == 1, "eclComplete0 wrong");
    Check(Pmdg777X.TryRead("PMDG777:eclComplete1", block, out double c1) && c1 == 0, "eclComplete1 wrong");
    Check(Pmdg777X.TryRead("PMDG777:cockpitDoorClosed", block, out double doorClosed) && doorClosed == 1, "closed door wrong");
    block[483] = 1;
    Check(Pmdg777X.TryRead("PMDG777:cockpitDoorClosed", block, out double doorOpen) && doorOpen == 0, "open door wrong");

    // 2. PMDG 777 ECL voice flow: closed -> Open; open -> Tick items; incomplete at finish -> Complete ECL.
    var pmdg777 = load.Profiles.Single(p => p.Id == "pmdg-777");
    var beforeStart777 = pmdg777.Checklists.Single(c => c.Id == "before_start");
    var approach777 = pmdg777.Checklists.Single(c => c.Id == "approach");
    var afterTo777 = pmdg777.Checklists.Single(c => c.Id == "after_takeoff");

    var spk = new FakeSpeaker();
    var (_, _, trustStore) = NewVerifier();
    var sess = new CopilotSession(spk, trustStore, new SessionChoices()) { Profiles = load.Profiles };
    sess.Choose(pmdg777);

    var ac777 = new AircraftIdentity("PMDG 777F", @"SimObjects\Airplanes\PMDG 777F\aircraft.cfg");
    Snapshot Snap777(int sec, double eclOpen, double preflightDone, double beforeStartDone, double approachDone = 0, double afterToDone = 1) =>
        Live(sec, new Dictionary<string, double>
        {
            [Sig.OnGround] = 1,
            [Sig.GroundSpeed] = 0,
            ["b777.eclOpen"] = eclOpen,
            ["b777.eclComplete0"] = preflightDone,
            ["b777.eclComplete1"] = beforeStartDone,
            ["b777.eclComplete4"] = afterToDone,
            ["b777.eclComplete6"] = approachDone,
            ["b777.gearLever"] = 0,
            ["b777.flaps"] = 0
        }) with { Aircraft = ac777 };

    // 2a. CHKL closed -> says "Open the aircraft electronic checklist."
    sess.Tick(Snap777(1, eclOpen: 0, preflightDone: 1, beforeStartDone: 0), epoch.AddSeconds(1));
    spk.Lines.Clear();
    sess.Start(approach777);
    Check(spk.Lines.Any(l => l.AudioId == "sys.ecl_open"), "expected sys.ecl_open when CHKL closed");

    // Finish approach while eclComplete6 == 0 -> says "Complete the aircraft electronic checklist."
    sess.Tick(Snap777(2, eclOpen: 0, preflightDone: 1, beforeStartDone: 0, approachDone: 0), epoch.AddSeconds(2));
    spk.Lines.Clear();
    Check(sess.Engine.Confirm(byVoice: false, epoch.AddSeconds(4)), "confirm approach altimeters failed");
    Check(spk.Lines.Any(l => l.AudioId == "sys.ecl_complete") && sess.Engine.EclIncompleteAtFinish, "expected sys.ecl_complete when ECL left incomplete");

    // 2b. A prior incomplete list does not reveal which page is visible.
    sess.Tick(Snap777(6, eclOpen: 1, preflightDone: 0, beforeStartDone: 0), epoch.AddSeconds(6));
    spk.Lines.Clear();
    sess.Start(beforeStart777);
    Check(spk.Lines.Any(l => l.AudioId == "sys.ecl_tick") && spk.Lines.All(l => l.AudioId != "sys.ecl_wrong_page"),
        "an incomplete earlier checklist was treated as a known visible page");

    // 2c. CHKL open on active page (all earlier complete, approachDone == 0) -> says "Tick items...", and when pilot completes ECL before finish -> silent!
    var allPrevDone = Snap777(9, 1, 1, 1, 0).Signals.ToDictionary(kv => kv.Key, kv => kv.Value.Value);
    allPrevDone["b777.eclComplete2"] = 1; allPrevDone["b777.eclComplete3"] = 1; allPrevDone["b777.eclComplete4"] = 1; allPrevDone["b777.eclComplete5"] = 1;
    var snapRightPage = Live(9, allPrevDone) with { Aircraft = ac777 };
    sess.Tick(snapRightPage, epoch.AddSeconds(9));
    spk.Lines.Clear();
    sess.Start(approach777);
    Check(spk.Lines.Any(l => l.AudioId == "sys.ecl_tick"), "expected sys.ecl_tick when CHKL open on active page");

    allPrevDone["b777.eclComplete6"] = 1; // pilot ticked it green on the MFD!
    sess.Tick(Live(10, allPrevDone) with { Aircraft = ac777 }, epoch.AddSeconds(10));
    spk.Lines.Clear();
    Check(sess.Engine.Confirm(byVoice: false, epoch.AddSeconds(12)), "confirm approach altimeters 2 failed");
    Check(!spk.Lines.Any(l => l.AudioId == "sys.ecl_complete") && !sess.Engine.EclIncompleteAtFinish, "should stay silent when aircraft ECL is already green");

    // 2d. Closed-loop sensed-only checklist (after_takeoff: EclManualItems == false) -> no start prompt
    spk.Lines.Clear();
    sess.Start(afterTo777);
    Check(!spk.Lines.Any(l => l.AudioId.StartsWith("sys.ecl_", StringComparison.Ordinal)), "sensed-only checklist should not nag at start");

    // 3. iniBuilds A350 C/L MENU flow + RecordingList catalog check
    var a350 = load.Profiles.Single(p => p.Id == "inibuilds-a350");
    var ac350 = new AircraftIdentity("A350 Airliner", @"SimObjects\Airplanes\A350\aircraft.cfg");
    sess.Tick(Live(20, new() { [Sig.OnGround] = 1, [Sig.GroundSpeed] = 0, ["a350.eclMenu1"] = 0 }) with { Aircraft = ac350 }, epoch.AddSeconds(20));
    var cockpitPrep = a350.Checklists.Single(c => c.Id == "cockpit_preparation");
    spk.Lines.Clear();
    sess.Start(cockpitPrep);
    Check(spk.Lines.Any(l => l.AudioId == "sys.ecl_open"), "A350 should ask to open C/L MENU when closed");

    var allLines = RecordingList.Build(load.Profiles);
    Check(allLines.All(l => l.FileName != "sys.ecl_wrong_page.wav"), "retired ECL recording still requested");
    var recDir = Path.Combine(root, "recordings");
    var missingWavs = allLines.Where(l => !File.Exists(Path.Combine(recDir, l.FileName))).Select(l => l.FileName).ToList();
    Check(missingWavs.Count == 0, "missing WAV recordings: " + string.Join(", ", missingWavs));
});

Test("PMDG 1-click EnableDataBroadcast backup/write, orphan WASM filtering, and 777 preflight trigger timing", () =>
{
    var tempDir = Path.Combine(Path.GetTempPath(), "CheckerenList_PmdgTest_" + Guid.NewGuid().ToString("N"));
    try
    {
        var wasmRoot = Path.Combine(tempDir, "WASM");
        var pkgRoot = Path.Combine(tempDir, "Community");
        var activeWork = Path.Combine(wasmRoot, "pmdg-aircraft-77w", "work");
        var orphanWork = Path.Combine(wasmRoot, "pmdg-aircraft-77w-2024", "work");
        Directory.CreateDirectory(activeWork);
        Directory.CreateDirectory(orphanWork);
        Directory.CreateDirectory(Path.Combine(pkgRoot, "pmdg-aircraft-77w")); // only 77w is actually installed!

        var activeIni = Path.Combine(activeWork, "777_Options.ini");
        var orphanIni = Path.Combine(orphanWork, "777_Options.ini");
        File.WriteAllText(activeIni, "[Panel State]\r\nStartupPanelState=EREN\r\n\r\n[SDK]\r\nEnableDataBroadcast=1\r\n");
        File.WriteAllText(orphanIni, "[Panel State]\r\nStartupPanelState=EREN\r\n");

        // 1. Orphan folder pmdg-aircraft-77w-2024 is ignored because only pmdg-aircraft-77w is in Community
        var filtered = CheckerenList.Sim.PmdgOptionsCheck.Inspect(
            "pmdg-777", SimKind.Msfs2024,
            @"SimObjects\Airplanes\PMDG 777-300ER\presets\pmdg\PMDG 777-300ER\config\aircraft.CFG",
            rootsOverride: [wasmRoot],
            packageRootsOverride: [pkgRoot]);
        Check(filtered.State == CheckerenList.Sim.PmdgBroadcastState.AllEnabled && filtered.MissingFiles.Count == 0,
            $"orphan WASM folder caused false MissingBroadcast: {filtered.State}");

        // 2. 1-click EnableBroadcast writes .bak backup and cleanly enables [SDK] EnableDataBroadcast=1
        var res = CheckerenList.Sim.PmdgOptionsCheck.EnableBroadcast([orphanIni]);
        Check(res.UpdatedFiles.Count == 1 && res.Errors.Count == 0, "EnableBroadcast failed");
        Check(File.Exists(orphanIni + ".bak"), "missing .bak backup");
        Check(!CheckerenList.Sim.PmdgOptionsCheck.IsBroadcastEnabled(File.ReadAllText(orphanIni + ".bak")), ".bak should keep original text");
        Check(CheckerenList.Sim.PmdgOptionsCheck.IsBroadcastEnabled(File.ReadAllText(orphanIni)), "updated INI should have broadcast enabled");

        // 3. Text transforms preserve existing sections and flip EnableDataBroadcast=0 -> 1
        string flipped = CheckerenList.Sim.PmdgOptionsCheck.EnableBroadcastInText("[SDK]\r\nEnableDataBroadcast=0\r\nEnableCDUBroadcast.0=1\r\n");
        Check(CheckerenList.Sim.PmdgOptionsCheck.IsBroadcastEnabled(flipped) && flipped.Contains("EnableCDUBroadcast.0=1", StringComparison.Ordinal),
            "EnableBroadcastInText broke existing SDK keys");
    }
    finally
    {
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
    }

    // 4. PMDG 777 Preflight comes seven minutes after ADIRU, window heat and seat belts are all on; CHKL is not needed
    var b777 = load.Profiles.Single(p => p.Id == "pmdg-777");
    var ac777 = new AircraftIdentity("PMDG 777-300ER", @"SimObjects\Airplanes\PMDG 777-300ERircraft.cfg");
    var (_, _, trustStore) = NewVerifier();
    var spk = new FakeSpeaker();
    var sess = new CopilotSession(spk, trustStore, new SessionChoices()) { Profiles = [b777] };
    sess.Choose(b777);
    var vals = new Dictionary<string, double>(parkedValues)
    {
        ["b777.adiru"] = 1, ["b777.windowHeat1"] = 1, ["b777.windowHeat2"] = 1, ["b777.windowHeat3"] = 1, ["b777.windowHeat4"] = 1,
        ["b777.seatBelts"] = 0, ["b777.autobrake"] = 1, ["b777.eclOpen"] = 0
    };
    for (int s = 0; s < 15; s++)
        sess.Tick(Live(s, vals) with { Aircraft = ac777 }, epoch.AddSeconds(s));
    Check(!sess.Engine.Active, "777 Preflight started without seat belts");

    vals["b777.seatBelts"] = 1; // AUTO
    for (int s = 15; s < 15 + 410; s++)
        sess.Tick(Live(s, vals) with { Aircraft = ac777 }, epoch.AddSeconds(s));
    Check(!sess.Engine.Active, "777 Preflight started before seven minutes");

    for (int s = 15 + 410; s <= 15 + 425; s++)
        sess.Tick(Live(s, vals) with { Aircraft = ac777 }, epoch.AddSeconds(s));
    Check(sess.Engine.Active && sess.Engine.Checklist?.Id == "preflight", "777 Preflight did not start seven minutes after the overhead scan");

    // 5. iniBuilds A350 C/L MENU uses live-verified L:INI_FMC_PAGE1/2 == 89 with MapDefault = 0
    var a350 = load.Profiles.Single(p => p.Id == "inibuilds-a350");
    var ecl1 = a350.Signals["a350.eclMenu1"].Msfs!;
    var ecl2 = a350.Signals["a350.eclMenu2"].Msfs!;
    Check(ecl1.Var == "L:INI_FMC_PAGE1" && ecl1.Translate(89) == 1 && ecl1.Translate(1) == 0 && ecl1.Translate(0) == 0,
        "A350 eclMenu1 must map page 89 -> 1 and all other MFD pages -> 0");
    Check(ecl2.Var == "L:INI_FMC_PAGE2" && ecl2.Translate(89) == 1 && ecl2.Translate(14) == 0,
        "A350 eclMenu2 must map page 89 -> 1 and all other MFD pages -> 0");
});

Test("iniBuilds A330 and Headwind A330-900neo profiles match cleanly with normal Airbus A320 checklist and Tandir timing", () =>
{
    var ini330 = load.Profiles.Single(p => p.Id == "a330-inibuilds");
    var hw330 = load.Profiles.Single(p => p.Id == "a330-headwind");
    Check(ini330.Checklists.Count == 11 && hw330.Checklists.Count == 11, "A330 profiles must inherit 11 Airbus checklists");

    var emptyChoices = new Dictionary<string, string>();
    var mIni = ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024,
        new("Turkish Airlines TC-JNJ", @"SimObjects\Airplanes\microsoft-a330\liveries\inibuilds\300rr_TC-JNJ\livery.cfg", "A333"), emptyChoices);
    Check(mIni.Profile?.Id == "a330-inibuilds", "iniBuilds A330 THY livery failed to match a330-inibuilds: " + mIni.Profile?.Id);
    Check(AircraftCatalog.Recognise(new("THY", @"SimObjects\Airplanes\microsoft-a330\aircraft.cfg")) == "iniBuilds / MSFS A330", "catalog ini330");

    var mHw = ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024,
        new("Airbus A330-900neo Headwind Simulations", @"SimObjects\Airplanes\_Headwind_A330neo-LIVERY\aircraft.cfg", "A339"), emptyChoices);
    Check(mHw.Profile?.Id == "a330-headwind", "Headwind A330neo livery failed to match a330-headwind: " + mHw.Profile?.Id);
    Check(AircraftCatalog.Recognise(new("HW", @"SimObjects\Airplanes\_Headwind_A330neo-LIVERY\aircraft.cfg")) == "Headwind A330neo", "catalog hw330");

    var mFsltl = ProfileMatcher.Match(load.Profiles, SimKind.Msfs2024,
        new("FSLTL A330-300", @"SimObjects\Airplanes\FSLTL_A333\aircraft.cfg", "A333"), emptyChoices);
    Check(mFsltl.Profile is null, "FSLTL AI traffic A330 should not match pilot A330 profile");

    var copy = AircraftProfile.ParseFile(Path.Combine(root, "profiles", "a330-inibuilds.json"));
    copy.UseTiming("tandir");
    Check(copy.Checklists.Single(c => c.Id == "taxi").Trigger!.CustomTiming == false &&
          copy.Checklists.Single(c => c.Id == "after_start").Trigger!.HoldSeconds == 20, "Tandir timing did not apply to A330");

    var airbusAudio = RecordingList.Build(load.Profiles, "fenix-a320").Select(line => line.AudioId).ToHashSet();
    foreach (var id in new[] { ini330.Id, hw330.Id })
        Check(airbusAudio.SetEquals(RecordingList.Build(load.Profiles, id).Select(line => line.AudioId)),
            $"{id} must reuse the shared Airbus recordings");
});

Test("VoiceProfileManager, VoiceClipMastering, ZIP pack sharing, and SpeechService fallback leave built-in recordings untouched", () =>
{
    string prevData = CheckerenList.App.AppPaths.Data;
    string tempData = Path.Combine(Path.GetTempPath(), "CheckerenList_VoicePackTest_" + Guid.NewGuid().ToString("N"));
    try
    {
        CheckerenList.App.AppPaths.Data = tempData;
        Check(CheckerenList.App.VoiceProfileManager.SanitizeName("  Kendi Sesim! /:*?  ") == "Kendi Sesim!", "sanitize name");
        Check(CheckerenList.App.VoiceProfileManager.SanitizeName("CON") == "", "reject Windows device name");

        string created = CheckerenList.App.VoiceProfileManager.CreateProfile("Pilot Ahmet");
        Check(created == "Pilot Ahmet" && CheckerenList.App.VoiceProfileManager.ListCustomProfiles().SequenceEqual(["Pilot Ahmet"]), "create/list profile");

        // Synthesize 1.2s buffer: 0.35s silence + 0.50s 220Hz speech-like tone (quiet 0.04 amplitude) + 0.35s silence
        int sr = 48000;
        var raw = new float[(int)(sr * 1.2)];
        for (int i = (int)(sr * 0.35); i < (int)(sr * 0.85); i++)
            raw[i] = 0.04f * MathF.Sin(2f * MathF.PI * 220f * i / sr);

        Check(CheckerenList.App.VoiceClipMastering.TryMaster(raw, sr, out var mastered, out _, out _), "mastering rejected valid speech");
        Check(mastered.Length < (int)(sr * 0.75) && mastered.Length > (int)(sr * 0.45), $"silence was not trimmed properly: {mastered.Length}");
        float peak = mastered.Max(s => Math.Abs(s));
        Check(peak is > 0.08f and <= 0.63f, $"unexpected mastered peak {peak}");

        string profileDir = CheckerenList.App.VoiceProfileManager.TryGetCustomFolder("Pilot Ahmet")!;
        string wavFile = Path.Combine(profileDir, "a_set.wav");
        CheckerenList.App.VoiceClipMastering.WritePcm16Wav(wavFile, mastered, sr);
        Check(new FileInfo(wavFile).Length > 40_000, "written WAV too small");

        // Reject silent recording
        Check(!CheckerenList.App.VoiceClipMastering.TryMaster(new float[sr], sr, out _, out var errTr, out _) && errTr.Length > 0, "silent buffer should fail");

        // SpeechService fallback behavior
        var appSettings = new CheckerenList.App.AppSettings { VoiceProfile = "Pilot Ahmet", CustomProfileFallbackToDefault = true };
        using var speechSvc = new CheckerenList.App.SpeechService(() => appSettings) { Muted = true };
        Check(speechSvc.OwnRecording("a_set") == wavFile && speechSvc.Recording("a_set") == wavFile, "custom recording should win");
        Check(speechSvc.OwnRecording("q_oxygen") is null && speechSvc.Recording("q_oxygen") is not null, "fallback to Eren recording should work when enabled");
        appSettings.CustomProfileFallbackToDefault = false;
        Check(speechSvc.Recording("q_oxygen") is null, "fallback disabled should return null so TTS takes over");

        // Export ZIP and Import ZIP into collision-safe "Pilot Ahmet (2)"
        string zipPath = Path.Combine(tempData, "ahmet.zip");
        Check(CheckerenList.App.VoiceProfileManager.ExportZip("Pilot Ahmet", zipPath) == 1, "ExportZip count");
        var allowed = RecordingList.Build(load.Profiles).Select(l => l.AudioId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (importedId, count) = CheckerenList.App.VoiceProfileManager.ImportZip(zipPath, allowed);
        Check(importedId == "Pilot Ahmet (2)" && count == 1, $"ImportZip collision rename failed: {importedId} ({count})");

        string longName = CheckerenList.App.VoiceProfileManager.CreateProfile(new string('A', 48));
        var (longImport, longCount) = CheckerenList.App.VoiceProfileManager.ImportZip(zipPath, allowed, longName);
        Check(longImport.Length == 48 && longImport.EndsWith(" (2)") && longCount == 1 &&
            CheckerenList.App.VoiceProfileManager.TryGetCustomFolder(longImport) is not null, "maximum-length collision created an unusable profile");
        string emptyPack = Path.Combine(tempData, "empty.zip");
        using (var archive = System.IO.Compression.ZipFile.Open(emptyPack, System.IO.Compression.ZipArchiveMode.Create))
            archive.CreateEntry("readme.txt");
        try { CheckerenList.App.VoiceProfileManager.ImportZip(emptyPack, allowed); throw new Exception("empty pack accepted"); }
        catch (InvalidDataException) { }
        Check(Directory.GetDirectories(CheckerenList.App.AppPaths.VoiceProfiles).Length == 4, "failed import left a directory behind");
        string legacyName = longName + " (3)";
        Directory.CreateDirectory(Path.Combine(CheckerenList.App.AppPaths.VoiceProfiles, legacyName));
        Check(CheckerenList.App.VoiceProfileManager.ListCustomProfiles().Contains(legacyName) &&
            CheckerenList.App.VoiceProfileManager.TryGetCustomFolder(legacyName) is not null, "previously orphaned 0.6.7 profile was not recovered");

        Check(CheckerenList.App.VoiceProfileManager.DeleteProfile("Pilot Ahmet") &&
              CheckerenList.App.VoiceProfileManager.DeleteProfile("Pilot Ahmet (2)"), "DeleteProfile failed");
    }
    finally
    {
        CheckerenList.App.AppPaths.Data = prevData;
        if (Directory.Exists(tempData)) Directory.Delete(tempData, recursive: true);
    }
});

Test("mini HUD modes keep text readable and only-when-needed follows checklist attention", () =>
{
    var smartIdle = CheckerenList.App.MiniHudAppearance.Evaluate(CheckerenList.App.MiniHudMode.Smart, .9, false, false);
    var smartHover = CheckerenList.App.MiniHudAppearance.Evaluate(CheckerenList.App.MiniHudMode.Smart, .9, false, true);
    var fixedIdle = CheckerenList.App.MiniHudAppearance.Evaluate(CheckerenList.App.MiniHudMode.Fixed, .6, false, false);
    var hidden = CheckerenList.App.MiniHudAppearance.Evaluate(CheckerenList.App.MiniHudMode.WhenNeeded, .9, false, true);
    var attention = CheckerenList.App.MiniHudAppearance.Evaluate(CheckerenList.App.MiniHudMode.WhenNeeded, .9, true, false);
    Check(smartIdle is { Visible: true, BackgroundOpacity: .28, ControlsOpacity: < 1 } &&
          smartHover is { Visible: true, BackgroundOpacity: .9, ControlsOpacity: 1 }, "smart idle or hover");
    Check(fixedIdle is { Visible: true, BackgroundOpacity: .6, ControlsOpacity: 1 }, "fixed goes dim");
    Check(!hidden.Visible && attention.Visible, "only-when-needed visibility");
});

Test("mini HUD prediction keeps Line up out of cruise", () =>
{
    var (session, _, _, _) = NewSession();
    int t = 0;
    Run(session, ref t, 2, parkedValues);
    var profile = session.Profile!;
    var taxi = profile.Checklists.Single(c => c.Id == "taxi");
    Check(session.SetPhase(FlightPhase.Taxi), "could not enter taxi");
    session.Start(taxi);
    Check(session.UpcomingAutomaticChecklist?.Id == "line_up", "taxi lost its next list");
    Check(session.SetPhase(FlightPhase.Cruise), "could not enter cruise");
    Check(session.UpcomingAutomaticChecklist?.Id != "line_up", "passed departure list shown during cruise");
});

Test("silent observation logs real trigger timing without offering, reading or completing a list", () =>
{
    var (session, speaker, _, _) = NewSession();
    var lines = new List<string>();
    session.Trace += lines.Add;
    session.SetObserveAutomaticTiming(true);
    int historyCount = 0;
    int offered = 0;
    session.Engine.Recorded += _ => historyCount++;
    session.Offered += _ => offered++;
    int t = 0;
    Run(session, ref t, 15, parkedValues);
    Run(session, ref t, 20, new(parkedValues) { ["a32x.beacon"] = 1 });
    Check(lines.Count(line => line.StartsWith("shadow would start before_start |")) == 1,
        "Before start timing missing or repeated: " + string.Join(" / ", lines.Where(line => line.Contains("shadow"))));
    Check(offered == 0 && session.Offer is null && !session.Engine.Active && speaker.Said.Count == 0,
        "observation offered or read a checklist");
    Check(historyCount == 0 && !session.Scheduler.CompletedIds.Any(), "observation completed a checklist");
    session.Start(session.Profile!.Checklists.Single(list => list.Id == "before_start"));
    Check(session.Engine.Active, "manual start was blocked");
    Run(session, ref t, 2, parkedValues);
    Check(speaker.Said.Count > 0, "manual checklist could not speak");
});

Test("notification display survives restart, Windows renumbering and a temporarily absent monitor", () =>
{
    var rect = new System.Drawing.Rectangle(0, 0, 1920, 1080);
    var main = new CheckerenList.App.NoticeDisplay(@"\\.\DISPLAY1", "monitor-main", true, rect, rect);
    var side = new CheckerenList.App.NoticeDisplay(@"\\.\DISPLAY2", "monitor-side", false, rect, rect);
    var migrated = CheckerenList.App.NoticeDisplay.Find(side.DeviceName, [main, side]);
    Check(migrated?.Key == "monitor-side", "old display number did not migrate to its monitor identity");

    string previousData = CheckerenList.App.AppPaths.Data;
    var folder = Directory.CreateTempSubdirectory("cl-monitor-");
    try
    {
        CheckerenList.App.AppPaths.Data = folder.FullName;
        var settings = new CheckerenList.App.SettingsStore();
        settings.Current.CornerNoticeMonitor = migrated!.Key;
        settings.Save();
        var restarted = new CheckerenList.App.SettingsStore();
        string choice = restarted.Current.CornerNoticeMonitor;
        Check(CheckerenList.App.NoticeDisplay.Resolve(choice, [main]) == main, "disconnected monitor did not fall back to primary");
        var renumbered = side with { DeviceName = @"\\.\DISPLAY4" };
        Check(CheckerenList.App.NoticeDisplay.Resolve(choice, [main, renumbered]) == renumbered, "restart lost the selected physical monitor");
        Check(restarted.Current.CornerNoticeMonitor == side.Key, "fallback replaced the saved preference");
    }
    finally { CheckerenList.App.AppPaths.Data = previousData; folder.Delete(true); }
});

Test("microphone selection uses the explicit device and reports a disconnected device", () =>
{
    Check(CheckerenList.App.VoiceInput.CaptureDevice([(0, "Headset"), (3, "USB Mic")], "", false) == -1, "Windows default was not selected");
    Check(CheckerenList.App.VoiceInput.CaptureDevice([(0, "Headset"), (3, "USB Mic")], "USB Mic", false) == 3, "wrong device selected");
    try
    {
        CheckerenList.App.VoiceInput.CaptureDevice([(0, "Headset")], "USB Mic", false);
        throw new Exception("disconnected microphone silently fell back");
    }
    catch (InvalidOperationException error) { Check(error.Message.Contains("USB Mic"), "missing device was not named"); }
});

Test("I18n supports all 10 languages with roundtrip normalization and format templates", () =>
{
    Check(I18n.Languages.Length == 10, $"expected 10 languages, got {I18n.Languages.Length}");
    Check(new CheckerenList.App.AppSettings().Language == "en", "default language must be en");
    foreach (var (lang, _) in I18n.Languages)
    {
        Check(I18n.CodeFromNative(I18n.NativeName(lang)) == lang, $"roundtrip failed for {lang}");
        Check(!string.IsNullOrWhiteSpace(I18n.Culture(lang).Name), $"culture missing for {lang}");
        var settingsText = I18n.T(lang, "Ayarlar", "Settings");
        var logbookText = I18n.T(lang, "Uçuş kayıtları", "Flight logbook");
        Check(!string.IsNullOrWhiteSpace(settingsText) && (lang == "en" || settingsText != "Settings"), $"untranslated Settings for {lang}");
        Check(!string.IsNullOrWhiteSpace(logbookText) && (lang == "en" || logbookText != "Flight logbook"), $"untranslated Flight logbook for {lang}");
        var fmt = I18n.F(lang, "Yeni sürüm var: v{0}", "New version available: v{0}", "0.6.22");
        Check(fmt.Contains("0.6.22") && (lang == "en" || fmt != "New version available: v0.6.22"), $"format failed for {lang}: {fmt}");
    }
    Check(I18n.Normalize("pt-br") == "pt-BR", "pt-br normalize failed");
    Check(I18n.Normalize("zh-cn") == "zh-CN", "zh-cn normalize failed");
    Check(I18n.Normalize("unknown-xx") == "en", "unknown fallback failed");
});

Test("I18n locale dictionaries share exact keys, non-empty values and matching placeholders", () =>
{
    string[] extra = ["de", "es", "fr", "pt-BR", "it", "pl", "ru", "zh-CN"];
    var asm = typeof(I18n).Assembly;
    var maps = new Dictionary<string, Dictionary<string, string>>();
    var phRegex = new System.Text.RegularExpressions.Regex(@"\{(\d+)(?:[^}]*)\}");
    foreach (var lang in extra)
    {
        using var stream = asm.GetManifestResourceStream($"CheckerenList.Core.locales.{lang}.json");
        Check(stream is not null, $"missing embedded locale {lang}");
        var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(stream!)!;
        Check(dict.Count >= 700, $"too few keys in {lang}: {dict.Count}");
        maps[lang] = dict;
    }
    var baseline = maps["de"].Keys.ToHashSet(StringComparer.Ordinal);
    foreach (var (lang, dict) in maps)
    {
        var keys = dict.Keys.ToHashSet(StringComparer.Ordinal);
        Check(keys.SetEquals(baseline), $"key set mismatch in {lang}: missing={baseline.Except(keys).Count()}, extra={keys.Except(baseline).Count()}");
        foreach (var key in new[] { "Heard", "Voice confirmed", "missing", "button", "s" })
            Check(keys.Contains(key), $"missing UI label in {lang}: {key}");
        foreach (var k in baseline)
        {
            string v = dict[k];
            Check(!string.IsNullOrWhiteSpace(v), $"empty translation in {lang} for '{k}'");
            string expectedPh = string.Join(",", phRegex.Matches(k).Select(m => m.Groups[1].Value).OrderBy(x => x));
            string actualPh = string.Join(",", phRegex.Matches(v).Select(m => m.Groups[1].Value).OrderBy(x => x));
            Check(expectedPh == actualPh, $"placeholder mismatch in {lang} for '{k}': {expectedPh} vs {actualPh}");
        }
    }
    var demo = LandingReportFormatter.CreateDemoFlight(epoch);
    foreach (var (lang, _) in I18n.Languages)
    {
        string plain = LandingReportFormatter.Plain(demo, 0, lang);
        Check(plain.Contains("LTFM") && plain.Contains("LTFJ"), $"demo report failed for {lang}");
    }
});

Test("ReleaseNotes selects notes only for updates and localizes lines", () =>
{
    var v0625 = new AppVersion(0, 6, 25);
    var latest = ReleaseNotes.ToShow("0.6.24", v0625, firstRun: false).Single();
    Check(latest.Version == v0625 && latest.Lines("de")[0] != latest.Lines("en")[0], "new release notes missing or not localized");
    var v0624 = new AppVersion(0, 6, 24);
    Check(ReleaseNotes.ToShow("", v0624, firstRun: true).Count == 0, "first run must not show release notes");
    Check(ReleaseNotes.ToShow("0.6.24", v0624, firstRun: false).Count == 0, "same version must not show release notes");
    var shown = ReleaseNotes.ToShow("0.6.23", v0624, firstRun: false);
    Check(shown.Count == 1 && shown[0].Version.Equals(v0624), "upgrade from 0.6.23 must show 0.6.24 notes");
    foreach (var (lang, _) in I18n.Languages)
    {
        var lines = shown[0].Lines(lang);
        Check(lines.Count >= 1 && lines.All(l => !string.IsNullOrWhiteSpace(l)), $"empty release note line for {lang}");
    }
});

Test("Voice-requested checklist continues through all items even while ATC audio is active", () =>
{
    var speaker = new FakeSpeaker();
    var session = new CopilotSession(speaker, new MemoryTrustStore(), new SessionChoices()) { Profiles = [fenix] };
    session.Choose(fenix);
    Check(session.StartByName("start approach checklist"), "voice start failed");
    session.SetAtcAudio(true, autoResume: true);
    Check(session.Engine.State == RunState.Running && !session.HeldByAtc, "ATC audio paused a voice-requested checklist");
    for (int t = 1; t <= 40 && session.Engine.Active; t++)
    {
        session.Command(VoiceCommandKind.Confirm, byVoice: true, epoch.AddSeconds(t), "checked");
        session.Tick(new Snapshot { Time = epoch.AddSeconds(t), Connected = true }, epoch.AddSeconds(t));
    }
    Check(session.Engine.State == RunState.Completed && session.Engine.Items.All(i => i.Status == ItemStatus.PilotVoice),
        "voice-requested checklist did not complete through all items");
    Check(!session.AtcHoldSuppressed, "completed checklist kept its ATC override");
    session.Command(VoiceCommandKind.Undo, byVoice: false, epoch.AddSeconds(41));
    Check(session.Engine.Active && !session.AtcHoldSuppressed, "reopening a completed checklist restored the ATC override");
});

Test("checklist PTT releases only an ATC hold, without needing a recognised phrase", () =>
{
    foreach (bool autoResume in new[] { true, false })
    {
        var (session, speaker, _, _) = NewSession();
        var checklist = fenix.Checklists.First(l => l.Id == "approach");
        int t = 0;
        Run(session, ref t, 11, parkedValues);
        session.PressChecklistPtt();
        Check(!session.Engine.Active, "PTT started a checklist with no active request");
        session.Start(checklist);
        Run(session, ref t, 3, parkedValues);
        session.SetAtcAudio(true, autoResume);
        int index = session.Engine.Index;
        int spoken = speaker.Said.Count;
        session.Command(VoiceCommandKind.None, byVoice: true, epoch.AddSeconds(t), "unrelated speech");
        session.Command(VoiceCommandKind.Confirm, byVoice: true, epoch.AddSeconds(t), "checked");
        Check(session.Engine.State == RunState.Holding && session.HeldByAtc && !session.AtcHoldSuppressed,
            "an unaccepted utterance released the ATC hold");
        session.PressChecklistPtt();
        Check(session.Engine.State == RunState.Running && session.AtcHoldSuppressed && !session.HeldByAtc &&
            session.Engine.Index == index && speaker.Said.Count == spoken, "PTT did not resume the same item silently");
        session.Command(VoiceCommandKind.None, byVoice: true, epoch.AddSeconds(t), "unrelated speech");
        Check(session.Engine.Index == index, "unrecognised speech advanced the item");
        session.Command(VoiceCommandKind.Hold, byVoice: false, epoch.AddSeconds(t));
        session.PressChecklistPtt();
        session.Command(VoiceCommandKind.Restart, byVoice: true, epoch.AddSeconds(t));
        Check(session.Engine.State == RunState.Holding && !session.AtcHoldSuppressed, "PTT overrode a manual hold");
        session.Command(VoiceCommandKind.Resume, byVoice: false, epoch.AddSeconds(t));
        session.SetRadioPtt(true);
        session.PressChecklistPtt();
        Check(session.Engine.State == RunState.Holding && !session.AtcHoldSuppressed, "PTT overrode the radio transmit hold");
        session.SetRadioPtt(false);
        session.SetAtcAudio(false, autoResume);
        session.Start(fenix.Checklists.First(l => l.Id == "landing"), byHand: false);
        session.SetAtcAudio(true, autoResume);
        Check(session.Engine.State == RunState.Holding && !session.AtcHoldSuppressed, "next non-voice checklist inherited the override");
    }
});

Test("voice requests retain their ATC behaviour when a queued checklist starts", () =>
{
    var profile = CustomTiming.CopyForPreview(fenix);
    var first = profile.Checklists.First(l => l.Id == "approach");
    var taxi = profile.Checklists.First(l => l.Id == "taxi");
    var timing = new TimingPreset { Name = "Voice", Rules = { [taxi.Id] = new()
    {
        Start = ChecklistStart.Voice, Phases = [FlightPhase.Taxi], VoiceInPhase = true, VoicePhrase = "read my taxi list"
    } } };
    var choices = new SessionChoices { TimingPresets = { [profile.Id] = [timing] }, ActiveTimingPreset = { [profile.Id] = timing.Name } };
    foreach (string request in new[] { "name", "flow", "timing" })
    {
        var session = new CopilotSession(new FakeSpeaker(), new MemoryTrustStore(), request == "timing" ? choices : new());
        session.Choose(profile);
        int t = 0;
        void Feed()
        {
            var sample = Live(t++, parkedValues) with { Aircraft = AircraftIdentity.None, Replay = true };
            session.Tick(sample, sample.Time);
        }
        for (int i = 0; i < 8; i++) Feed();
        session.SetPhase(FlightPhase.Taxi);
        session.Start(first);
        Check(request switch
        {
            "name" => session.StartByName("taxi checklist", queueIfActive: true),
            "flow" => session.FlowByVoice("cabin report received") == FlowResult.Queued,
            _ => session.TimingByVoice(taxi, session.Snapshot.Time) == FlowResult.Queued
        }, $"{request} did not queue Taxi");
        Check(session.Engine.Checklist == first && !session.AtcHoldSuppressed, $"{request} changed the running checklist");
        session.SetAtcAudio(true);
        session.Engine.Stop();
        Feed();
        Check(session.Engine.Checklist == taxi && session.Engine.State == RunState.Running && session.AtcHoldSuppressed,
            $"{request} was not read under continuing ATC");
    }
});

Test("a checklist complete cut off by ATC is said again in the next gap", () =>
{
    var speaker = new FakeSpeaker { Talking = true };
    var session = new CopilotSession(speaker, new MemoryTrustStore(), new SessionChoices()) { Profiles = [fenix] };
    session.Choose(fenix);
    Check(session.StartByName("start approach checklist"), "voice start failed");
    int t = 1;
    void Feed() { var now = epoch.AddSeconds(t++); session.Tick(new Snapshot { Time = now, Connected = true }, now); }
    while (t <= 40 && session.Engine.Active)
    {
        session.Command(VoiceCommandKind.Confirm, byVoice: true, epoch.AddSeconds(t), "checked");
        Feed();
    }
    Check(session.Engine.State == RunState.Completed && session.Engine.ClosingPlaying, "no closing line being said");
    string closing = speaker.Said[^1];
    int Times() => speaker.Said.Count(s => s == closing);
    session.SetAtcTalking(true);
    session.SetAtcAudio(true);
    Feed();
    Check(Times() == 1, "spoke over ATC");
    session.SetAtcTalking(false);
    Feed();
    Check(Times() == 2, "not said again in the gap inside the reply window");
    Feed();
    Check(Times() == 2, "said more than once again");
});

Test("ATC speaking again holds a checklist that was read in a gap of the reply window", () =>
{
    var (session, _, _, _) = NewSession();
    int t = 0;
    Run(session, ref t, 11, parkedValues);
    session.SetAtcTalking(true);
    session.SetAtcAudio(true);
    session.SetAtcTalking(false);
    session.Start(fenix.Checklists.First(l => l.Id == "approach"), byHand: false);
    Run(session, ref t, 3, parkedValues);
    Check(session.Engine.State == RunState.Running, "quiet gap still blocked the checklist");
    session.SetAtcTalking(true);
    Check(session.Engine.State == RunState.Holding && session.HeldByAtc, "copilot kept talking over ATC");
    session.SetAtcAudio(false);
    Check(session.Engine.State == RunState.Running, "not resumed after the reply window");
});

Test("simulator exit stays for hand, Windows and setting-off starts", () =>
{
    var processes = new List<string> { "FlightSimulator2024" };
    var gate = new SimulatorExitGate(() => processes);
    var now = epoch;
    for (int i = 0; i < 5; i++, now = now.AddSeconds(1))
        Check(!gate.Observe(now, startedBySimulator: false, enabled: true, SimLink.Msfs, false, false, false), "manual start exited while connected");
    processes.Clear();
    for (int i = 0; i < 60; i++, now = now.AddSeconds(1))
        Check(!gate.Observe(now, startedBySimulator: false, enabled: true, SimLink.Down, false, false, false), "manual start auto-exited");
    Check(gate.ProcessChecks == 0, "manual start checked processes");
    for (int i = 0; i < 60; i++, now = now.AddSeconds(1))
        Check(!gate.Observe(now, startedBySimulator: false, enabled: true, SimLink.Down, false, false, false), "Windows start auto-exited");

    var off = new SimulatorExitGate(() => []);
    var t = epoch;
    for (int i = 0; i < 5; i++, t = t.AddSeconds(1))
        Check(!off.Observe(t, startedBySimulator: true, enabled: false, SimLink.Msfs, false, false, false), "off setting exited while connected");
    for (int i = 0; i < 60; i++, t = t.AddSeconds(1))
        Check(!off.Observe(t, startedBySimulator: true, enabled: false, SimLink.Down, false, false, false), "off setting auto-exited");
    Check(off.ProcessChecks == 0 && !off.ExitRequested, "off setting checked processes or requested exit");
});

Test("simulator exit closes 10 s after MSFS is gone and checks every 5 s", () =>
{
    var processes = new List<string> { "FlightSimulator", "explorer" };
    var gate = new SimulatorExitGate(() => processes);
    Check(!gate.Observe(epoch, true, true, SimLink.Down, false, false, false), "closed on first sight");
    Check(gate.SeenSimulator && gate.ProcessChecks == 1, "first process check missing");
    processes.Remove("FlightSimulator");
    for (int second = 1; second < 10; second++)
        Check(!gate.Observe(epoch.AddSeconds(second), true, true, SimLink.Down, false, false, false), "closed before 10 s at " + second);
    Check(gate.Observe(epoch.AddSeconds(10), true, true, SimLink.Down, false, false, false), "did not close after 10 s");
    Check(gate.ProcessChecks == 3, "process check cadence wrong: " + gate.ProcessChecks);
});

Test("simulator exit closes when MSFS crashes while the link still says connected", () =>
{
    var processes = new List<string> { "FlightSimulator2024" };
    var gate = new SimulatorExitGate(() => processes);
    Check(!gate.Observe(epoch, true, true, SimLink.Msfs, false, false, false), "closed on first sight");
    Check(gate.ProcessChecks == 1, "process list not read while the MSFS link was up");
    processes.Clear();
    for (int second = 1; second < 10; second++)
        Check(!gate.Observe(epoch.AddSeconds(second), true, true, SimLink.Msfs, false, false, false), "closed before 10 s at " + second);
    Check(gate.Observe(epoch.AddSeconds(10), true, true, SimLink.Msfs, false, false, false),
        "did not close while the stale MSFS link still said connected");
    Check(gate.ProcessChecks == 3, "expected checks at 0, 5 and 10 s, got " + gate.ProcessChecks);
});

Test("simulator exit handles a normal simulator quit and a crash after the link drops", () =>
{
    var processes = new List<string> { "FlightSimulator2024" };
    var gate = new SimulatorExitGate(() => processes);
    var t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Msfs, false, false, false), "closed while linked");
    Check(gate.ProcessChecks == 1, "process list not read while link was up");
    processes.Clear();
    bool exit = false;
    int elapsed = 0;
    for (; elapsed < 13 && !exit; elapsed++)
    {
        t = t.AddSeconds(1);
        exit = gate.Observe(t, true, true, SimLink.Down, false, false, false);
    }
    Check(exit && elapsed >= 10 && elapsed <= 12, "normal quit timing wrong: " + elapsed);

    processes = ["FlightSimulator"];
    gate = new SimulatorExitGate(() => processes);
    t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Msfs, false, false, false), "closed while MSFS link alive");
    processes.Clear();
    t = t.AddSeconds(1);
    Check(!gate.Observe(t, true, true, SimLink.Msfs, false, false, false), "closed on a stale link");
    Check(gate.ProcessChecks == 1, "crashed sim probed every tick instead of every 5 s");
    exit = false;
    for (; t < epoch.AddSeconds(20) && !exit;)
    {
        t = t.AddSeconds(1);
        exit = gate.Observe(t, true, true, SimLink.Msfs, false, false, false);
    }
    Check(exit && t >= epoch.AddSeconds(10), "crash did not close 10 s after the last sign of MSFS");
    Check(gate.ProcessChecks == 3, "crash check cadence wrong: " + gate.ProcessChecks);
});

Test("simulator exit watches MSFS 2020 and 2024 together", () =>
{
    var processes = new List<string> { "FlightSimulator", "FlightSimulator2024" };
    var gate = new SimulatorExitGate(() => processes);
    var t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed with both simulators running");
    processes.Remove("FlightSimulator");
    for (int i = 0; i < 30; i++)
    {
        t = t.AddSeconds(1);
        Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed while MSFS 2024 still ran");
    }
    processes.Clear();
    bool exit = false;
    int waited = 0;
    while (!exit && waited < 20)
    {
        t = t.AddSeconds(1);
        waited++;
        exit = gate.Observe(t, true, true, SimLink.Down, false, false, false);
    }
    Check(exit && waited >= 10 && waited <= 12, "both simulators gone timing wrong: " + waited);
    Check(SimulatorExitGate.LinkOf(new Snapshot { Connected = true, Sim = SimKind.XPlane12 }) == SimLink.Other, "X-Plane link not Other");
    Check(SimulatorExitGate.LinkOf(new Snapshot { Connected = true, Sim = SimKind.Msfs2020 }) == SimLink.Msfs, "MSFS 2020 link wrong");
    Check(SimulatorExitGate.LinkOf(new Snapshot { Connected = true, Sim = SimKind.Msfs2024 }) == SimLink.Msfs, "MSFS 2024 link wrong");
    Check(SimulatorExitGate.LinkOf(new Snapshot()) == SimLink.Down, "down link wrong");
});

Test("X-Plane link blocks exit only while it sends data or its process exists", () =>
{
    var processes = new List<string> { "FlightSimulator" };
    var gate = new SimulatorExitGate(() => processes);
    var t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed on first sight");
    processes.Clear();
    for (int i = 0; i < 30; i++)
    {
        t = t.AddSeconds(1);
        Check(!gate.Observe(t, true, true, SimLink.Other, true, false, false), "closed while X-Plane really sent data");
    }
    Check(gate.ProcessChecks == 7, "process list not read every 5 s while X-Plane was linked: " + gate.ProcessChecks);
    Check(gate.Observe(t.AddSeconds(1), true, true, SimLink.Other, false, false, false),
        "stale X-Plane link without its process still blocked the exit");

    processes = ["FlightSimulator"];
    gate = new SimulatorExitGate(() => processes);
    t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed on first sight (process)");
    processes.Clear();
    processes.Add("X-Plane");
    for (int i = 0; i < 30; i++)
    {
        t = t.AddSeconds(1);
        Check(!gate.Observe(t, true, true, SimLink.Other, false, false, false), "closed while the X-Plane process existed");
    }
    Check(gate.ProcessChecks == 7, "process list not read every 5 s with X-Plane process: " + gate.ProcessChecks);
    processes.Remove("X-Plane");
    bool exit = false;
    int waited = 0;
    while (!exit && waited < 8)
    {
        t = t.AddSeconds(1);
        waited++;
        exit = gate.Observe(t, true, true, SimLink.Other, false, false, false);
    }
    Check(exit && waited <= 6, "did not close once X-Plane process and data were both gone: " + waited);
    var snapshot = new Snapshot { Connected = true, Sim = SimKind.XPlane12, Time = epoch };
    Check(SimulatorExitGate.LinkSendingData(snapshot, epoch.AddSeconds(1)), "fresh X-Plane snapshot not treated as live data");
    Check(!SimulatorExitGate.LinkSendingData(snapshot, epoch.AddSeconds(10)), "stale X-Plane snapshot treated as live data");
});

Test("simulator exit restarts its 10 s count when the simulator comes back within 10 s", () =>
{
    var processes = new List<string> { "FlightSimulator" };
    var gate = new SimulatorExitGate(() => processes);
    var t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed on first sight");
    processes.Clear();
    for (int i = 0; i < 8; i++)
    {
        t = t.AddSeconds(1);
        Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed before restart");
    }
    processes.Add("FlightSimulator");
    for (int i = 0; i < 12; i++)
    {
        t = t.AddSeconds(1);
        Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed after restart within 10 s");
    }
    Check(gate.SeenSimulator && !gate.ExitRequested, "restart was not seen");
    processes.Clear();
    bool exit = false;
    int waited = 0;
    while (!exit && waited < 20)
    {
        t = t.AddSeconds(1);
        waited++;
        exit = gate.Observe(t, true, true, SimLink.Down, false, false, false);
    }
    Check(exit && waited >= 10 && waited <= 12, "did not close after the final disappearance: " + waited);
});

Test("simulator exit never closes when no MSFS process was ever seen", () =>
{
    var gate = new SimulatorExitGate(() => ["notepad", "explorer"]);
    var t = epoch;
    for (int i = 0; i < 60; i++, t = t.AddSeconds(1))
        Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed without ever seeing a simulator");
    Check(!gate.SeenSimulator && !gate.ExitRequested && gate.ProcessChecks == 12, "unexpected process checks: " + gate.ProcessChecks);
});

Test("simulator exit waits for work in progress and a foreground window, then exits", () =>
{
    var processes = new List<string> { "FlightSimulator" };
    var gate = new SimulatorExitGate(() => processes);
    var t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "early exit");
    processes.Clear();
    for (int i = 0; i < 10; i++)
    {
        t = t.AddSeconds(1);
        Check(!gate.Observe(t, true, true, SimLink.Down, false, true, false), "exited while work was in progress");
    }
    Check(gate.ExitRequested, "exit was not requested after 10 s");
    for (int i = 0; i < 5; i++)
    {
        t = t.AddSeconds(1);
        Check(!gate.Observe(t, true, true, SimLink.Down, false, true, false), "exited during work in progress");
    }
    t = t.AddSeconds(1);
    Check(!gate.Observe(t, true, true, SimLink.Down, false, false, true), "exited while a foreground window was open");
    t = t.AddSeconds(1);
    Check(gate.Observe(t, true, true, SimLink.Down, false, false, false), "did not exit after work finished and the window was hidden or minimised");

    var returned = new List<string> { "FlightSimulator" };
    var cancelled = new SimulatorExitGate(() => returned);
    t = epoch;
    Check(!cancelled.Observe(t, true, true, SimLink.Down, false, false, false), "early exit (return)");
    returned.Clear();
    for (int i = 0; i < 10; i++)
    {
        t = t.AddSeconds(1);
        Check(!cancelled.Observe(t, true, true, SimLink.Down, false, false, true), "exited while foreground window was open");
    }
    Check(cancelled.ExitRequested, "pending exit missing under foreground window");
    returned.Add("FlightSimulator2024");
    for (int i = 0; i < 5; i++)
    {
        t = t.AddSeconds(1);
        Check(!cancelled.Observe(t, true, true, SimLink.Down, false, false, true), "exited in foreground after simulator returned");
    }
    t = t.AddSeconds(1);
    Check(!cancelled.Observe(t, true, true, SimLink.Down, false, false, false), "restart did not cancel the pending exit");
    Check(!cancelled.ExitRequested, "pending exit survived the simulator restart");
});

Test("simulator exit treats an unreadable process list as unknown", () =>
{
    Check(SimulatorExitGate.RunningProcesses(_ => throw new System.ComponentModel.Win32Exception()) is null,
        "a process list read error must be unknown, not absent");
    var processes = new List<string> { "FlightSimulator" };
    IReadOnlyCollection<string>? read = processes;
    var gate = new SimulatorExitGate(() => read);
    Check(!gate.Observe(epoch, true, true, SimLink.Down, false, false, false), "closed on first sight");
    processes.Clear();
    for (int second = 1; second < 10; second++)
        Check(!gate.Observe(epoch.AddSeconds(second), true, true, SimLink.Down, false, false, false), "closed early at " + second);
    read = null;
    Check(!gate.Observe(epoch.AddSeconds(10), true, true, SimLink.Down, false, false, false), "unknown process list closed the program");
    Check(!gate.ExitRequested && gate.SeenSimulator, "unknown process list continued or reset the count");
    read = processes;
    for (int second = 11; second < 20; second++)
        Check(!gate.Observe(epoch.AddSeconds(second), true, true, SimLink.Down, false, false, false), "closed before 10 new s after unknown at " + second);
    Check(gate.Observe(epoch.AddSeconds(20), true, true, SimLink.Down, false, false, false), "did not close 10 s after the unknown reading");

    IReadOnlyCollection<string>? none = null;
    var unseen = new SimulatorExitGate(() => none);
    for (int second = 0; second <= 60; second++)
        Check(!unseen.Observe(epoch.AddSeconds(second), true, true, SimLink.Down, false, false, false), "unknown started the count without a simulator");
    Check(!unseen.SeenSimulator && !unseen.ExitRequested && unseen.ProcessChecks == 13, "unexpected unknown checks: " + unseen.ProcessChecks);
});

Test("simulator exit starts counting anew after PC sleep/resume", () =>
{
    var processes = new List<string> { "FlightSimulator" };
    var gate = new SimulatorExitGate(() => processes);
    Check(!gate.Observe(epoch, true, true, SimLink.Down, false, false, false), "closed on first sight");
    processes.Clear();
    for (int second = 1; second <= 6; second++)
        Check(!gate.Observe(epoch.AddSeconds(second), true, true, SimLink.Down, false, false, false), "closed before sleep at " + second);
    var resume = epoch.AddSeconds(126);
    Check(!gate.Observe(resume, true, true, SimLink.Down, false, false, false), "exited on resume");
    Check(!gate.ExitRequested, "resume did not restart the count");
    for (int second = 1; second < 10; second++)
        Check(!gate.Observe(resume.AddSeconds(second), true, true, SimLink.Down, false, false, false), "closed before 10 s after resume at " + second);
    Check(gate.Observe(resume.AddSeconds(10), true, true, SimLink.Down, false, false, false), "did not close 10 s after resume");
});

Test("close-with-simulator setting takes effect at once", () =>
{
    var processes = new List<string> { "FlightSimulator" };
    var gate = new SimulatorExitGate(() => processes);
    var t = epoch;
    Check(!gate.Observe(t, true, true, SimLink.Down, false, false, false), "closed on first sight");
    processes.Clear();
    for (int second = 1; second <= 9; second++)
        Check(!gate.Observe(epoch.AddSeconds(second), true, true, SimLink.Down, false, false, false), "closed before 10 s");
    Check(!gate.Observe(epoch.AddSeconds(10), true, false, SimLink.Down, false, false, false), "setting off did not take effect at once");
    Check(!gate.ExitRequested, "pending exit survived turning the setting off");
    processes.Add("FlightSimulator");
    Check(!gate.Observe(epoch.AddSeconds(11), true, true, SimLink.Down, false, false, false), "closed after turning the setting back on");
    processes.Clear();
    for (int second = 12; second <= 20; second++)
        Check(!gate.Observe(epoch.AddSeconds(second), true, true, SimLink.Down, false, false, false), "closed early after turn on at " + second);
    Check(gate.Observe(epoch.AddSeconds(21), true, true, SimLink.Down, false, false, false), "did not close 10 s after turning the setting back on");
});

Test("update notice does not reveal the main window for an MSFS start", () =>
{
    Check(!CheckerenList.App.MainWindow.RevealMainWindowForUpdate(fromMsfs: true, minimized: true, hidden: true),
        "an MSFS start revealed the main window for an update");
    Check(!CheckerenList.App.MainWindow.RevealMainWindowForUpdate(true, false, true), "MSFS start revealed a hidden window");
    Check(CheckerenList.App.MainWindow.RevealMainWindowForUpdate(false, true, false), "minimised manual start not revealed");
    Check(CheckerenList.App.MainWindow.RevealMainWindowForUpdate(false, false, true), "hidden manual start not revealed");
    Check(!CheckerenList.App.MainWindow.RevealMainWindowForUpdate(false, false, false), "visible manual start needlessly revealed");
});

Test("sim loop restart publishes a disconnected snapshot", () =>
{
    var settings = new CheckerenList.App.AppSettings { Source = "auto" };
    var connected = new TaskCompletionSource<Snapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
    var disconnected = new TaskCompletionSource<Snapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
    using var loop = new CheckerenList.App.SimLoop(settings, snapshot =>
    {
        if (snapshot.Connected) connected.TrySetResult(snapshot);
        else disconnected.TrySetResult(snapshot);
    }, _ => [new FakeSimSource()]);
    loop.Start(null);
    Check(connected.Task.Wait(TimeSpan.FromSeconds(5)), "fake source never connected");
    loop.Start(null);
    Check(disconnected.Task.Wait(TimeSpan.FromSeconds(5)), "sim loop restart published no disconnected snapshot");
});

Test("close-with-simulator setting defaults on, persists off and new strings are localized", () =>
{
    Check(new CheckerenList.App.AppSettings().CloseWithSimulator, "CloseWithSimulator must default on");
    string previous = CheckerenList.App.AppPaths.Data;
    var folder = Directory.CreateTempSubdirectory("cl-simexit-").FullName;
    try
    {
        CheckerenList.App.AppPaths.Data = folder;
        var settings = new CheckerenList.App.SettingsStore();
        Check(settings.Current.CloseWithSimulator, "fresh settings must default on");
        settings.Current.CloseWithSimulator = false;
        settings.Save();
        var reloaded = new CheckerenList.App.SettingsStore();
        Check(!reloaded.Current.CloseWithSimulator, "off setting was not saved");
    }
    finally
    {
        CheckerenList.App.AppPaths.Data = previous;
        try { Directory.Delete(folder, true); } catch { }
    }
    foreach (var (lang, _) in I18n.Languages)
    {
        string label = I18n.T(lang, "MSFS kapanınca", "When MSFS closes");
        string toggle = I18n.T(lang, "MSFS'in başlattığı kopya kendiliğinden kapansın (elle açılan kalır)",
            "Close the copy MSFS started (manual starts stay open)");
        Check(!string.IsNullOrWhiteSpace(label) && !string.IsNullOrWhiteSpace(toggle), "empty setting string for " + lang);
        if (lang != "en")
            Check(label != "When MSFS closes" && toggle != "Close the copy MSFS started (manual starts stay open)",
                "untranslated setting string for " + lang);
    }
    var notes = ReleaseNotes.ToShow("0.6.30", new AppVersion(0, 6, 31), firstRun: false);
    Check(notes.Count == 1 && notes[0].Version == new AppVersion(0, 6, 31), "0.6.31 release notes missing");
    var enLines = notes[0].Lines("en");
    Check(enLines.Count == 2 && enLines[0].Contains("10 seconds"), "0.6.31 release notes wrong");
    foreach (var (lang, _) in I18n.Languages)
    {
        var lines = notes[0].Lines(lang);
        Check(lines.Count == 2 && lines.All(l => !string.IsNullOrWhiteSpace(l)), $"empty 0.6.31 note for {lang}");
        if (lang != "en")
            Check(lines[0] != enLines[0] && lines[1] != enLines[1], $"untranslated 0.6.31 note for {lang}");
    }
});

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

sealed class FakeSimSource : ISimSource
{
    public string Status => "fake";
    public void SetProfile(AircraftProfile? profile) { }
    public Task<Snapshot> PollAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new Snapshot { Time = DateTimeOffset.UtcNow, Connected = true, Sim = SimKind.Msfs2024 });
    public void Dispose() { }
}

sealed class FakeCapture : NAudio.Wave.IWaveIn
{
    public NAudio.Wave.WaveFormat WaveFormat { get; set; } = new(16000, 16, 1);
    public event EventHandler<NAudio.Wave.WaveInEventArgs>? DataAvailable { add { } remove { } }
    public event EventHandler<NAudio.Wave.StoppedEventArgs>? RecordingStopped;
    public void StartRecording() { }
    public void StopRecording() => RecordingStopped?.Invoke(this, new());
    public void Dispose() { }
    public void Fail(Exception error) => RecordingStopped?.Invoke(this, new(error));
    public Action PostedFailure(Exception error)
    {
        var posted = RecordingStopped;
        return () => posted?.Invoke(this, new(error));
    }
}

sealed class FakeSpeaker : ISpeaker
{
    public readonly List<string> Said = [];
    public readonly List<SpeechLine> Lines = [];
    public bool Busy => false;
    public void Say(SpeechLine line) { Said.Add(line.Text); Lines.Add(line); }
    public Func<SpeechLine, SpeechPlayback> Playback { get; set; } = _ => SpeechPlayback.Played;
    /// <summary>Tracked lines stay unfinished, as if still being said.</summary>
    public bool Talking { get; set; }
    public Task<SpeechPlayback> SayTracked(SpeechLine line)
    {
        Say(line);
        return Talking ? new TaskCompletionSource<SpeechPlayback>().Task : Task.FromResult(Playback(line));
    }
    public void Stop() { }
}

sealed class FakeXPlane : HttpMessageHandler
{
    public readonly List<string> Methods = [];
    public readonly List<(string Action, string Name)> Requests = [];
    public string? MissingDataref { get; set; }
    public string AircraftPath { get; set; } = "Aircraft/Laminar Research/ToLiss Airbus A321 v1.8/a321.acf";
    public double FlightTime { get; set; }
    public bool SimReplay { get; set; }
    private readonly Dictionary<string, long> ids = [];
    private readonly Dictionary<long, string> names = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Methods.Add(request.Method.Method);
        string url = Uri.UnescapeDataString(request.RequestUri!.PathAndQuery);
        string body;
        if (url.EndsWith("/api/capabilities")) body = """{"api":{"versions":["v1","v2","v3"]}}""";
        else if (url.Contains("filter[name]="))
        {
            string name = url[(url.IndexOf('=') + 1)..];
            Requests.Add(("resolve", name));
            if (name == MissingDataref)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"data":[]}""") });
            if (!ids.TryGetValue(name, out long id)) { id = ids.Count + 1; ids[name] = id; names[id] = name; }
            body = $$"""{"data":[{"id":{{id}},"name":"{{name}}"}]}""";
        }
        else
        {
            string name = names[long.Parse(url.Split('/')[^2])];
            Requests.Add(("read", name));
            string B64(string text) => "\"" + Convert.ToBase64String(Encoding.UTF8.GetBytes(text + "\0")) + "\"";
            string value = name switch
            {
                "sim/aircraft/view/acf_relative_path" => B64(AircraftPath),
                "sim/aircraft/view/acf_ICAO" => B64("A321"),
                "sim/aircraft/view/acf_ui_name" => B64("Airbus A321"),
                "sim/aircraft/view/acf_descrip" or "sim/aircraft/view/acf_author" => B64("x"),
                "sim/flightmodel/position/groundspeed" => "10",
                "sim/flightmodel/engine/ENGN_running" => "[1,0,0,0]",
                "sim/flightmodel2/gear/deploy_ratio" => "[1,1,1]",
                "sim/time/sim_speed" => "1",
                "sim/time/total_flight_time_sec" => FlightTime.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "sim/time/is_in_replay" => SimReplay ? "1" : "0",
                _ => "0"
            };
            body = $$"""{"data":{{value}}}""";
        }
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }
}

sealed class XPlaneTestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
    public override DateTimeOffset GetUtcNow() => Now;
}

sealed class Status(HttpStatusCode code) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        Task.FromResult(new HttpResponseMessage(code));
}

sealed class Refusing : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        throw new HttpRequestException("refused");
}
