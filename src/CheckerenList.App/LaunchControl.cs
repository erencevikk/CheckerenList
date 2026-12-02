using System.Diagnostics;
using System.IO;
using System.Reflection;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>Makes sure the newest CheckerenList is the one that opens, also when MSFS starts an old copy.</summary>
public static class LaunchControl
{
    public static string Executable => Environment.ProcessPath!;
    public static AppVersion Version { get; } = AppVersion.Parse(typeof(LaunchControl).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion)
        ?? throw new InvalidOperationException("Invalid CheckerenList version.");
    private static string LatestFile => Path.Combine(AppPaths.Data, "latest.txt");

    /// <summary>A copy run straight from a build folder never takes over the MSFS entry.</summary>
    public static bool IsBuildOutput => Executable.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase);

    private static string? Recorded()
    {
        try { return File.Exists(LatestFile) ? File.ReadAllText(LatestFile).Trim() : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Starts a newer known copy with the same arguments. True when this one should exit.</summary>
    public static bool HandOffToNewer(string[] args)
    {
        if (args.Contains("--handoff") || IsBuildOutput) return false;
        try
        {
            var candidates = MsfsStartup.DiscoverFiles().Select(MsfsStartup.LaunchTarget).Prepend(Recorded());
            if (MsfsStartup.NewerExecutable(Executable, Version, candidates, MsfsStartup.VersionOf) is not { } newer) return false;
            var start = new ProcessStartInfo(newer) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(newer)! };
            foreach (string argument in args) start.ArgumentList.Add(argument);
            start.ArgumentList.Add("--handoff");
            Process.Start(start);
            return true;
        }
        catch (Exception e)
        {
            Log.Write("hand-off to newer copy", e);
            return false;
        }
    }

    /// <summary>Remembers this copy and repoints an older or same-version MSFS entry at it.</summary>
    public static void Register()
    {
        if (IsBuildOutput) return;
        try
        {
            if (MsfsStartup.CanReplace(MsfsStartup.VersionOf(Recorded()), Version))
            {
                Directory.CreateDirectory(AppPaths.Data);
                File.WriteAllText(LatestFile, Executable);
            }
            var stale = MsfsStartup.DiscoverFiles()
                .Where(f => MsfsStartup.ShouldRetarget(MsfsStartup.LaunchTarget(f), Executable, Version, MsfsStartup.VersionOf)).ToList();
            if (stale.Count > 0)
                foreach (var error in MsfsStartup.ApplyFiles(stale, Executable, true).Errors) Log.Write("msfs startup " + error);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("register copy", e); }
    }

    /// <summary>Simulators whose EXE.xml currently starts CheckerenList.</summary>
    public static List<string> EnabledFiles() => MsfsStartup.DiscoverFiles().Where(f => MsfsStartup.LaunchTarget(f) is not null).ToList();

    public static string SimulatorName(string exeXml) =>
        exeXml.Contains("Limitless", StringComparison.OrdinalIgnoreCase) || exeXml.Contains("2024", StringComparison.Ordinal) ? "MSFS 2024" : "MSFS 2020";
}
