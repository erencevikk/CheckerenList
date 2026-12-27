using System.IO;
using System.Text.Json;
using CheckerenList.Core;

namespace CheckerenList.App;

public sealed class AppSettings
{
    [System.Text.Json.Serialization.JsonExtensionData] public Dictionary<string, JsonElement> Extra { get; set; } = [];
    public string Language { get; set; } = "en";
    public string LastSeenVersion { get; set; } = "";
    public bool InitialSetupPending { get; set; }
    public bool DayTheme { get; set; }
    public CopilotMode Mode { get; set; } = CopilotMode.Auto;
    /// <summary>auto | msfs | xplane</summary>
    public string Source { get; set; } = "auto";
    public string SimConnectPath { get; set; } = "";
    public string RecordingsFolder { get; set; } = "";
    /// <summary>"" = built-in Eren Çevik voice pack; otherwise folder name under AppPaths.VoiceProfiles.</summary>
    public string VoiceProfile { get; set; } = "";
    /// <summary>When using a custom VoiceProfile, fall back to built-in Eren recordings for unrecorded lines before Windows TTS.</summary>
    public bool CustomProfileFallbackToDefault { get; set; } = true;
    public string VoiceName { get; set; } = "";
    public int SpeechRate { get; set; }
    public double Volume { get; set; } = 0.9;
    public string OutputDevice { get; set; } = "";
    public string InputDevice { get; set; } = "";
    public string VoiceModelFolder { get; set; } = "";
    /// <summary>When off the microphone listens whenever the copilot is silent.</summary>
    public bool PushToTalk { get; set; } = true;
    /// <summary>How much the spoken words have to match; relaxed unless the pilot chose another.</summary>
    public VoiceStrictness VoiceStrictness { get; set; } = VoiceStrictness.Relaxed;
    /// <summary>Up to 0.6.25; true becomes <see cref="VoiceStrictness.Strict"/> when the settings are read.</summary>
    public bool StrictVoiceConfirm { get; set; }
    /// <summary>Action name -> keyboard key ("Ctrl+Alt+K").</summary>
    public Dictionary<string, string> Bindings { get; set; } = [];
    public bool AlwaysOnTop { get; set; }
    public bool CheckUpdates { get; set; } = true;
    /// <summary>The window's X hides the app next to the clock; false: the X quits.</summary>
    public bool CloseToTray { get; set; } = true;
    /// <summary>An instance started by MSFS (EXE.xml) closes itself 10 s after MSFS is gone; manual starts stay.</summary>
    public bool CloseWithSimulator { get; set; } = true;
    /// <summary>Optional controller button for push-to-talk ("JOY:vendor:product:button"); empty: none.</summary>
    public string JoystickPtt { get; set; } = "";
    public string JoystickRadioPtt { get; set; } = "";
    /// <summary>Optional controller buttons for "confirm" and "hold / resume".</summary>
    public string JoystickConfirm { get; set; } = "";
    public string JoystickHold { get; set; } = "";
    /// <summary>The pilot closed the "assign your keys" note.</summary>
    public bool SetupHintDismissed { get; set; }
    public KeyAnswerVoice KeyAnswer { get; set; } = KeyAnswerVoice.Off;
    public IntercomEffect Intercom { get; set; } = IntercomEffect.Headset;
    /// <summary>Subtle EFB/cockpit chime on item confirmation and checklist completion.</summary>
    public bool CockpitChime { get; set; } = true;
    /// <summary>When false (default), developer/advanced tabs (Signals, History, Sounds, Timing, Example data) stay hidden.</summary>
    public bool ShowAdvancedTabs { get; set; }
    public AtcListenMode AtcListen { get; set; } = AtcListenMode.AutoResume;
    public string AtcExtraProcesses { get; set; } = "";
    public string SimBriefId { get; set; } = "";
    public bool HideSimBriefId { get; set; } = true;
    public bool AutoFetchSimBrief { get; set; } = true;
    public bool SimBriefPromptDismissed { get; set; }
    public bool KneeboardEnabled { get; set; }
    public int KneeboardPort { get; set; } = 8787;
    /// <summary>Manual MSFS 2024 Community folder for the EFB app; empty = auto-detect (Store / Steam UserCfg.opt).</summary>
    public string EfbCommunityFolder { get; set; } = "";
    /// <summary>The startup MSFS 2024 EFB app install/update offer is off ("Don't ask again").</summary>
    public bool EfbStartupPromptDisabled { get; set; }
    public bool ShowMiniPanel { get; set; }
    public MiniHudMode MiniHudMode { get; set; }
    public double MiniHudOpacity { get; set; } = 0.9;
    public bool MiniHudConfirmFeedback { get; set; } = true;
    public bool ObserveAutomaticTiming { get; set; }
    /// <summary>The corner notification (what is read and what to say), for flying with one screen.</summary>
    public bool CornerNotice { get; set; }
    public string CornerNoticeMonitor { get; set; } = "";
    /// <summary>"" = the normal checklist timing; "tandir" = the second set for the Airbus lists.</summary>
    public string Timing { get; set; } = "";
    /// <summary>When enabled, Airbus After start and Boeing Before taxi can proceed on a single running engine.</summary>
    public bool SingleEngineTaxi { get; set; }
    public bool AutoTurnaround { get; set; } = true;
    public bool AnnounceElectronicChecklist { get; set; } = true;
    public bool TenThousandFlowEnabled { get; set; } = true;
    public double MiniLeft { get; set; } = double.NaN;
    public double MiniTop { get; set; } = double.NaN;
    public string MiniMonitor { get; set; } = "";
    public double MiniRelativeX { get; set; } = 1;
    public double MiniRelativeY { get; set; }
    public SessionChoices Choices { get; set; } = new();
    public HashSet<string> ConfirmedMappings { get; set; } = [];
}

public static class AppPaths
{
    /// <summary>--data-dir (used by tests and smoke runs) replaces the per-user folder.</summary>
    public static string Data { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CheckerenList");
    public static string SettingsFile => Path.Combine(Data, "settings.json");
    public static string Log => Path.Combine(Data, "error.log");
    public static string FlightLog => Path.Combine(Data, "ucus-gunlugu.txt");
    /// <summary>Example data has its own file, so it can never overwrite a real flight in progress.</summary>
    public static string SavedFlight(bool example) => Path.Combine(Data, example ? "ucus-durumu-ornek.json" : "ucus-durumu.json");
    public static string TtsCache => Path.Combine(Data, "tts");
    public static string History => Path.Combine(Data, "history");
    public static string UserProfiles => Path.Combine(Data, "profiles");
    public static string VoiceProfiles => Path.Combine(Data, "voice-profiles");
    public static string Models => Path.Combine(Data, "models");

    /// <summary>The folder next to the executable, or the repository root when run from a build folder.</summary>
    public static string Shared(string name)
    {
        for (var folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder.TrimEnd('\\')))
        {
            if (Directory.Exists(Path.Combine(folder, name)) &&
                (folder == AppContext.BaseDirectory || File.Exists(Path.Combine(folder, "CheckerenList.sln"))))
                return Path.Combine(folder, name);
        }
        return Path.Combine(AppContext.BaseDirectory, name);
    }

    /// <summary>Recordings live in the project folder when there is one, so a new publish never hides them.</summary>
    public static string DefaultRecordings()
    {
        for (var folder = AppContext.BaseDirectory.TrimEnd('\\'); folder is not null; folder = Path.GetDirectoryName(folder))
            if (File.Exists(Path.Combine(folder, "CheckerenList.sln")))
                return Path.Combine(folder, "recordings");
        // A copy handed to someone else carries its recordings next to the program.
        string packaged = Path.Combine(AppContext.BaseDirectory, "recordings");
        return Directory.Exists(packaged) ? packaged : Path.Combine(Data, "recordings");
    }
}

public sealed class SettingsStore : ITrustStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    public AppSettings Current { get; private set; } = new();
    public bool IsFirstRun => Current.InitialSetupPending;

    public SettingsStore()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile), Json)
                    ?? throw new JsonException("The settings root must be an object.");
            else
                Current.InitialSetupPending = true;
            RecoverNulls(Current, new AppSettings(), "");
            Current.Language = I18n.Normalize(Current.Language);
            if (!Enum.IsDefined(Current.VoiceStrictness)) Current.VoiceStrictness = VoiceStrictness.Relaxed;
            if (Current.StrictVoiceConfirm)
            {
                Current.VoiceStrictness = VoiceStrictness.Strict;
                Current.StrictVoiceConfirm = false;
            }
            if (!Enum.IsDefined(Current.Intercom)) Current.Intercom = IntercomEffect.Headset;
            if (!Enum.IsDefined(Current.AtcListen)) Current.AtcListen = AtcListenMode.AutoResume;
            if (!Enum.IsDefined(Current.MiniHudMode)) Current.MiniHudMode = MiniHudMode.Smart;
            Current.MiniHudOpacity = MiniHudAppearance.ClampOpacity(Current.MiniHudOpacity);
            Current.KneeboardPort = Math.Clamp(Current.KneeboardPort == 0 ? 8787 : Current.KneeboardPort, 1024, 65535);
            RecoverNulls(Current.Choices, new SessionChoices(), "Choices.");
            foreach (var key in Current.Choices.TimingPresets.Where(pair => pair.Value is null).Select(pair => pair.Key).ToList())
                Current.Choices.TimingPresets.Remove(key);
            foreach (var binding in Current.Bindings.Where(b => b.Value is null).ToList())
            {
                Log.Write($"settings load {AppPaths.SettingsFile}: Bindings[{binding.Key}] is null; removed");
                Current.Bindings.Remove(binding.Key);
            }
            foreach (var choice in Current.Choices.Aircraft.Where(p => p.Value is null).ToList())
            {
                Log.Write($"settings load {AppPaths.SettingsFile}: Choices.Aircraft[{choice.Key}] is null; removed");
                Current.Choices.Aircraft.Remove(choice.Key);
            }
            // Joystick bindings from an earlier build are dropped: only keyboard keys are supported.
            foreach (var old in Current.Bindings.Where(b => b.Value.Contains(":B")).Select(b => b.Key).ToList()) Current.Bindings.Remove(old);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Write("settings load " + AppPaths.SettingsFile, e);
            try { File.Copy(AppPaths.SettingsFile, AppPaths.SettingsFile + ".bad", true); }
            catch (Exception backupError) when (backupError is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void RecoverNulls(object values, object defaults, string prefix)
    {
        foreach (var field in values.GetType().GetProperties())
        {
            if (field.GetValue(values) is not null || field.GetValue(defaults) is not { } fallback) continue;
            Log.Write($"settings load {AppPaths.SettingsFile}: {prefix}{field.Name} is null; default used");
            field.SetValue(values, fallback);
        }
    }

    public void CompleteInitialSetup(AppVersion version)
    {
        Current.InitialSetupPending = false;
        Current.LastSeenVersion = version.ToString();
        Save();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Data);
            string temp = AppPaths.SettingsFile + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Current, Json));
            File.Move(temp, AppPaths.SettingsFile, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("settings save", e); }
    }

    public bool IsConfirmed(string key) => Current.ConfirmedMappings.Contains(key);
    public void Set(string key, bool confirmed)
    {
        if (confirmed) Current.ConfirmedMappings.Add(key);
        else Current.ConfirmedMappings.Remove(key);
        Save();
    }
}

/// <summary>Small size-capped local log, same approach as PilotPing's ErrorLog.</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string? flightContext, flightContextPath;

    /// <summary>Why each checklist came when it did. Stays on this PC; the pilot sends it if something was mistimed.</summary>
    public static void Flight(string line) => WriteFlight(line, context: false);

    internal static void FlightContext(string line) => WriteFlight(line, context: true);

    private static void WriteFlight(string line, bool context)
    {
        try
        {
            lock (Gate)
            {
                string path = AppPaths.FlightLog;
                Directory.CreateDirectory(AppPaths.Data);
                var info = new FileInfo(path);
                bool fresh = !info.Exists || info.Length == 0;
                if (!fresh && info.Length > 512 * 1024)
                {
                    File.Move(path, path + ".eski", true);
                    fresh = true;
                }
                string Stamp(string value) => $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} {value}{Environment.NewLine}";
                if (context)
                {
                    if (!fresh && flightContextPath == path && flightContext == line) return;
                    File.AppendAllText(path, Stamp(line));
                    flightContext = line;
                    flightContextPath = path;
                    return;
                }
                string prefix = fresh && flightContextPath == path && flightContext is not null ? Stamp(flightContext) : "";
                File.AppendAllText(path, prefix + Stamp(line));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void Write(string context, Exception? error = null)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.Data);
                var info = new FileInfo(AppPaths.Log);
                if (info.Exists && info.Length > 256 * 1024) info.Delete();
                File.AppendAllText(AppPaths.Log, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {context} {error}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
