using System.IO;
using System.Text.Json;
using CheckerenList.Core;

namespace CheckerenList.App;

public sealed class AppSettings
{
    public string Language { get; set; } = "tr";
    public bool DayTheme { get; set; }
    public CopilotMode Mode { get; set; } = CopilotMode.Auto;
    /// <summary>auto | msfs | xplane</summary>
    public string Source { get; set; } = "auto";
    public string SimConnectPath { get; set; } = "";
    public string RecordingsFolder { get; set; } = "";
    public string VoiceName { get; set; } = "";
    public int SpeechRate { get; set; }
    public double Volume { get; set; } = 0.9;
    public string OutputDevice { get; set; } = "";
    public string InputDevice { get; set; } = "";
    public string VoiceModelFolder { get; set; } = "";
    /// <summary>When off the microphone listens whenever the copilot is silent.</summary>
    public bool PushToTalk { get; set; } = true;
    /// <summary>Action name -> keyboard key ("Ctrl+Alt+K").</summary>
    public Dictionary<string, string> Bindings { get; set; } = [];
    public bool AlwaysOnTop { get; set; }
    public bool CheckUpdates { get; set; } = true;
    /// <summary>The window's X hides the app next to the clock; false: the X quits.</summary>
    public bool CloseToTray { get; set; } = true;
    /// <summary>Optional controller button for push-to-talk ("JOY:vendor:product:button"); empty: none.</summary>
    public string JoystickPtt { get; set; } = "";
    /// <summary>Optional controller buttons for "confirm" and "hold / resume".</summary>
    public string JoystickConfirm { get; set; } = "";
    public string JoystickHold { get; set; } = "";
    /// <summary>The pilot closed the "assign your keys" note.</summary>
    public bool SetupHintDismissed { get; set; }
    public KeyAnswerVoice KeyAnswer { get; set; } = KeyAnswerVoice.Off;
    public bool ShowMiniPanel { get; set; }
    public double MiniLeft { get; set; } = double.NaN;
    public double MiniTop { get; set; } = double.NaN;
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

    public SettingsStore()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile), Json) ?? new();
            // Joystick bindings from an earlier build are dropped: only keyboard keys are supported.
            foreach (var old in Current.Bindings.Where(b => b.Value.Contains(":B")).Select(b => b.Key).ToList()) Current.Bindings.Remove(old);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Write("settings load", e);
            try { File.Copy(AppPaths.SettingsFile, AppPaths.SettingsFile + ".bad", true); } catch (IOException) { }
        }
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

    /// <summary>Why each checklist came when it did. Stays on this PC; the pilot sends it if something was mistimed.</summary>
    public static void Flight(string line)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.Data);
                var info = new FileInfo(AppPaths.FlightLog);
                if (info.Exists && info.Length > 512 * 1024) File.Move(AppPaths.FlightLog, AppPaths.FlightLog + ".eski", true);
                File.AppendAllText(AppPaths.FlightLog, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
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
