using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CheckerenList.App;

/// <summary>
/// Manages CheckerenList's own MSFS 2024 EFB app package (Community\checkerenlist-efb). The package is a
/// static HTML/JS app that shows the local kneeboard page on 127.0.0.1 inside the in-cockpit EFB tablet.
/// Only this folder is ever written; no other Community package is touched.
/// </summary>
public static class MsfsEfb
{
    public const string PackageFolderName = "checkerenlist-efb";
    public const string BundledDirectoryName = "efb";

    private static readonly Regex InstalledPackagesPattern = new(
        @"^\s*InstalledPackagesPath\s+""([^""]+)""", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    /// <summary>MS Store MSFS 2024 user configuration that names the folder containing Community.</summary>
    public static string DefaultUserCfgPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Packages", "Microsoft.Limitless_8wekyb3d8bbwe", "LocalCache", "UserCfg.opt");

    /// <summary>Steam MSFS 2024 user configuration.</summary>
    public static string SteamUserCfgPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Microsoft Flight Simulator 2024", "UserCfg.opt");

    public static IReadOnlyList<string> UserCfgCandidates() => [DefaultUserCfgPath, SteamUserCfgPath];

    public static string? ParseInstalledPackagesPath(string? userCfgText)
    {
        if (string.IsNullOrEmpty(userCfgText)) return null;
        var match = InstalledPackagesPattern.Match(userCfgText);
        if (!match.Success) return null;
        string path = match.Groups[1].Value.Trim();
        return path.Length > 0 ? path : null;
    }

    /// <summary>Returns the MSFS 2024 Community folder (Store or Steam) from UserCfg.opt, or null when it cannot be found.</summary>
    public static string? FindCommunityFolder(string? userCfgPath = null)
    {
        IEnumerable<string> candidates = userCfgPath is not null ? [userCfgPath] : UserCfgCandidates();
        foreach (string cfg in candidates)
        {
            try
            {
                if (!File.Exists(cfg)) continue;
                string? packages = ParseInstalledPackagesPath(File.ReadAllText(cfg));
                if (packages is null) continue;
                string community = Path.Combine(packages, "Community");
                if (Directory.Exists(community)) return community;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return null;
    }

    /// <summary>Finds the bundled EFB package next to the app (release) or in the repository ("efb/").</summary>
    public static string? FindBundledPackageDir(string? baseDir = null)
    {
        var dir = new DirectoryInfo(baseDir ?? AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && dir is not null; depth++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, BundledDirectoryName, PackageFolderName);
            if (IsPackageDir(candidate)) return candidate;
        }
        return null;
    }

    public static bool IsPackageDir(string dir) =>
        File.Exists(Path.Combine(dir, "manifest.json")) &&
        Directory.Exists(Path.Combine(dir, "html_ui"));

    public static string? ReadPackageVersion(string packageDir)
    {
        try
        {
            string manifest = Path.Combine(packageDir, "manifest.json");
            if (!File.Exists(manifest)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
            if (doc.RootElement.TryGetProperty("package_version", out var version) && version.ValueKind == JsonValueKind.String)
            {
                string? value = version.GetString()?.Trim();
                return string.IsNullOrEmpty(value) ? null : value;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { }
        return null;
    }

    public static string InstalledPackageDir(string communityDir) => Path.Combine(communityDir, PackageFolderName);

    public static string? InstalledVersion(string communityDir) => ReadPackageVersion(InstalledPackageDir(communityDir));

    /// <summary>Copies the bundled package over the installed one (our own folder only). Never deletes other files.</summary>
    public static (bool Ok, string Error) Install(string bundledDir, string communityDir)
    {
        try
        {
            string target = InstalledPackageDir(communityDir);
            Directory.CreateDirectory(target);
            foreach (string file in Directory.EnumerateFiles(bundledDir, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(bundledDir, file);
                string destination = Path.Combine(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination, overwrite: true);
            }
            return (true, "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (false, e.Message);
        }
    }
}
