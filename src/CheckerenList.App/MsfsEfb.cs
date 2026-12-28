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
    public const string CommunityFolderName = "Community";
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

    /// <summary>
    /// A folder the user picked or UserCfg.opt pointed to must exist, be named Community (or Community2024)
    /// and not be a drive root.
    /// </summary>
    public static bool IsUsableCommunityFolder(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string full = Path.GetFullPath(path.Trim().TrimEnd('\\', '/'));
            if (!Directory.Exists(full)) return false;
            if (!IsCommunityFolderName(Path.GetFileName(full))) return false;
            string? root = Path.GetPathRoot(full);
            return root is not null && !string.Equals(full.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool IsCommunityFolderName(string? name) =>
        string.Equals(name, CommunityFolderName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, "Community2024", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the MSFS 2024 Community folder (manual choice, Store or Steam), or null when it cannot be found.
    /// A non-empty manual choice that has become invalid returns null instead of silently falling back.
    /// </summary>
    public static string? FindCommunityFolder(string? userCfgPath = null, string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
            return IsUsableCommunityFolder(overridePath) ? Path.GetFullPath(overridePath.Trim()) : null;
        IEnumerable<string> candidates = userCfgPath is not null ? [userCfgPath] : UserCfgCandidates();
        foreach (string cfg in candidates)
        {
            try
            {
                if (!File.Exists(cfg)) continue;
                string? packages = ParseInstalledPackagesPath(File.ReadAllText(cfg));
                if (packages is null) continue;
                foreach (string folderName in new[] { CommunityFolderName, "Community2024" })
                {
                    string community = Path.Combine(packages, folderName);
                    if (Directory.Exists(community)) return community;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return null;
    }

    public static int CompareVersions(string? left, string? right)
    {
        static (Version Version, bool PreRelease) Parse(string? value)
        {
            string clean = string.IsNullOrWhiteSpace(value) ? "0.0.0" : value.Trim();
            int dash = clean.IndexOf('-');
            bool pre = dash > 0;
            if (pre) clean = clean[..dash];
            string[] parts = clean.Split('.');
            int[] numbers = [0, 0, 0, 0];
            for (int i = 0; i < parts.Length && i < 4; i++)
            {
                int.TryParse(parts[i], out int part);
                numbers[i] = Math.Max(0, part);
            }
            return (new Version(numbers[0], numbers[1], numbers[2], numbers[3]), pre);
        }
        var a = Parse(left);
        var b = Parse(right);
        int compare = a.Version.CompareTo(b.Version);
        if (compare != 0) return compare;
        return a.PreRelease == b.PreRelease ? 0 : a.PreRelease ? -1 : 1;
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

    private static bool NonEmptyFile(string path)
    {
        try { return new FileInfo(path) is { Exists: true, Length: > 0 }; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>True when the installed package has its manifest, layout and main script (a partial copy is not enough).</summary>
    public static bool IsPackageComplete(string communityDir)
    {
        string dir = InstalledPackageDir(communityDir);
        return IsPackageDir(dir) &&
               NonEmptyFile(Path.Combine(dir, "layout.json")) &&
               NonEmptyFile(Path.Combine(dir, "html_ui", "efb_ui", "efb_apps", "CheckerenList", "CheckerenList.js"));
    }

    /// <summary>Missing/partial package or a newer bundled version; an older bundled version never downgrades.</summary>
    public static bool NeedsInstallOrUpdate(string communityDir, string bundledDir)
    {
        if (!IsPackageComplete(communityDir)) return true;
        string? bundled = ReadPackageVersion(bundledDir);
        string? installed = InstalledVersion(communityDir);
        if (bundled is null || installed is null) return installed is null && bundled is not null;
        return CompareVersions(bundled, installed) > 0;
    }

    private static bool IsReparsePoint(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch (IOException) { return false; } // FileNotFoundException / DirectoryNotFoundException
    }

    /// <summary>
    /// Copies the bundled package over the installed one (our own folder only). Never deletes other files.
    /// manifest.json is copied last, so a failed/partial copy keeps the old version visible and is retried.
    /// A linked (junction/symlink) target or sub-folder is refused.
    /// </summary>
    public static (bool Ok, string Error) Install(string bundledDir, string communityDir)
    {
        try
        {
            if (!IsUsableCommunityFolder(communityDir)) return (false, "Community folder not found.");
            if (!IsPackageDir(bundledDir)) return (false, "Bundled EFB package not found.");
            string target = InstalledPackageDir(Path.GetFullPath(communityDir.Trim()));
            if (IsReparsePoint(target)) return (false, "The Community package folder is a link.");
            Directory.CreateDirectory(target);
            var files = Directory.EnumerateFiles(bundledDir, "*", SearchOption.AllDirectories)
                .OrderBy(file => string.Equals(Path.GetFileName(file), "manifest.json", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ToArray();
            foreach (string file in files)
            {
                string relative = Path.GetRelativePath(bundledDir, file);
                string destination = Path.Combine(target, relative);
                string parent = Path.GetDirectoryName(destination)!;
                for (string? dir = parent; dir is not null && dir.Length >= target.Length; dir = Path.GetDirectoryName(dir))
                    if (IsReparsePoint(dir)) return (false, "The Community package folder is a link.");
                if (File.Exists(destination) && IsReparsePoint(destination))
                    return (false, "The Community package contains a linked file.");
                Directory.CreateDirectory(parent);
                // Write through a temporary file in the same folder, then replace atomically (never follows a link).
                string temp = destination + ".tmp-" + Guid.NewGuid().ToString("N");
                try
                {
                    File.Copy(file, temp, overwrite: false);
                    File.Move(temp, destination, overwrite: true);
                }
                finally
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                }
            }
            return (true, "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (false, e.Message);
        }
    }
}
