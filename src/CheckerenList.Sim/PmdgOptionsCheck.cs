using CheckerenList.Core;

namespace CheckerenList.Sim;

public enum PmdgBroadcastState
{
    NotApplicable,
    AllEnabled,
    MissingBroadcast,
    NoIniFound
}

public sealed record PmdgBroadcastReport(
    PmdgBroadcastState State,
    string ExpectedFileName,
    IReadOnlyList<string> EnabledFiles,
    IReadOnlyList<string> MissingFiles);

public sealed record PmdgEnableResult(
    IReadOnlyList<string> UpdatedFiles,
    IReadOnlyList<string> Errors);

/// <summary>
/// Inspector and explicit user-triggered 1-click enabler for PMDG's 737_Options.ini and 777_Options.ini
/// [SDK] EnableDataBroadcast=1 setting across MSFS 2020 and MSFS 2024 Store/Steam WASM work folders.
/// Inspect() is 100% read-only; EnableBroadcast() runs ONLY when the user clicks "Otomatik Aç" in the UI
/// and always saves a .bak backup first.
/// </summary>
public static class PmdgOptionsCheck
{
    public static PmdgBroadcastReport Inspect(
        string? profileId,
        SimKind sim = SimKind.Unknown,
        string? aircraftPath = null,
        IEnumerable<string>? rootsOverride = null,
        IEnumerable<string>? packageRootsOverride = null)
    {
        string? iniName = profileId switch
        {
            "pmdg-737" => "737_Options.ini",
            "pmdg-777" => "777_Options.ini",
            _ => null
        };
        if (iniName is null) return new(PmdgBroadcastState.NotApplicable, "", [], []);

        var candidates = DiscoverIniFiles(iniName, sim, rootsOverride);
        if (rootsOverride is null || packageRootsOverride is not null)
            candidates = FilterByInstalledPackages(candidates, sim, packageRootsOverride);

        string? variantHint = VariantFolderHint(profileId!, aircraftPath);
        if (variantHint is not null)
        {
            var narrowed = candidates.Where(path =>
            {
                string pkg = PackageFolderName(path);
                return pkg.Equals(variantHint, StringComparison.OrdinalIgnoreCase)
                    || pkg.StartsWith(variantHint + "-", StringComparison.OrdinalIgnoreCase);
            }).ToList();
            if (narrowed.Count > 0) candidates = narrowed;
        }

        if (candidates.Count == 0) return new(PmdgBroadcastState.NoIniFound, iniName, [], []);

        var enabled = new List<string>();
        var missing = new List<string>();
        foreach (var file in candidates)
        {
            try
            {
                if (IsBroadcastEnabled(File.ReadAllText(file))) enabled.Add(file);
                else missing.Add(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }

        if (missing.Count > 0) return new(PmdgBroadcastState.MissingBroadcast, iniName, enabled, missing);
        return enabled.Count > 0
            ? new(PmdgBroadcastState.AllEnabled, iniName, enabled, [])
            : new(PmdgBroadcastState.NoIniFound, iniName, [], []);
    }

    public static string PackageFolderName(string iniPath) =>
        Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(iniPath)) ?? "") ?? "";

    /// <summary>
    /// Updates the specified PMDG *_Options.ini files on explicit user action, creating a .bak backup first.
    /// </summary>
    public static PmdgEnableResult EnableBroadcast(IEnumerable<string> iniFiles)
    {
        var updated = new List<string>();
        var errors = new List<string>();
        foreach (var file in iniFiles.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!File.Exists(file)) continue;
                string original = File.ReadAllText(file);
                if (IsBroadcastEnabled(original)) continue;

                string backup = file + ".bak";
                if (!File.Exists(backup))
                    File.Copy(file, backup, overwrite: false);

                string updatedText = EnableBroadcastInText(original);
                File.WriteAllText(file, updatedText);
                updated.Add(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(file)}: {e.Message}");
            }
        }
        return new(updated, errors);
    }

    /// <summary>
    /// Pure text transform that sets EnableDataBroadcast=1 inside [SDK] without disturbing any other setting.
    /// </summary>
    public static string EnableBroadcastInText(string iniContent)
    {
        string text = iniContent ?? "";
        if (IsBroadcastEnabled(text)) return text;

        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n"
            : text.Contains('\n') ? "\n" : "\r\n";
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();

        int sdkHeaderIndex = -1;
        int sdkEndIndex = lines.Count;
        int existingKeyIndex = -1;

        for (int i = 0; i < lines.Count; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.Length == 0 || trimmed[0] is ';' or '#') continue;
            int commentAt = trimmed.IndexOf(';');
            if (commentAt >= 0) trimmed = trimmed[..commentAt].Trim();

            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                bool isSdk = trimmed[1..^1].Trim().Equals("SDK", StringComparison.OrdinalIgnoreCase);
                if (sdkHeaderIndex >= 0 && !isSdk)
                {
                    sdkEndIndex = i;
                    break;
                }
                if (isSdk) sdkHeaderIndex = i;
                continue;
            }

            if (sdkHeaderIndex >= 0)
            {
                int eq = trimmed.IndexOf('=');
                if (eq > 0 && trimmed[..eq].Trim().Equals("EnableDataBroadcast", StringComparison.OrdinalIgnoreCase))
                    existingKeyIndex = i;
            }
        }

        if (existingKeyIndex >= 0)
        {
            lines[existingKeyIndex] = "EnableDataBroadcast=1";
        }
        else if (sdkHeaderIndex >= 0)
        {
            int insertAt = sdkEndIndex;
            while (insertAt > sdkHeaderIndex + 1 && string.IsNullOrWhiteSpace(lines[insertAt - 1]))
                insertAt--;
            lines.Insert(insertAt, "EnableDataBroadcast=1");
        }
        else
        {
            while (lines.Count > 0 && lines[^1].Length == 0)
                lines.RemoveAt(lines.Count - 1);
            if (lines.Count > 0) lines.Add("");
            lines.Add("[SDK]");
            lines.Add("EnableDataBroadcast=1");
            lines.Add("");
        }

        return string.Join(newline, lines);
    }

    public static bool IsBroadcastEnabled(string iniContent)
    {
        bool inSdkSection = false;
        using var reader = new StringReader(iniContent ?? "");
        while (reader.ReadLine() is { } rawLine)
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            int commentAt = line.IndexOf(';');
            if (commentAt >= 0) line = line[..commentAt].Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inSdkSection = line[1..^1].Trim().Equals("SDK", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inSdkSection) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line[..eq].Trim();
            string val = line[(eq + 1)..].Trim();
            if (key.Equals("EnableDataBroadcast", StringComparison.OrdinalIgnoreCase))
                return val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    private static string? VariantFolderHint(string profileId, string? aircraftPath)
    {
        if (string.IsNullOrWhiteSpace(aircraftPath)) return null;
        string p = aircraftPath.Replace('/', '\\');
        if (profileId == "pmdg-737")
        {
            if (p.Contains("PMDG 737-600", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-736";
            if (p.Contains("PMDG 737-700", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-737";
            if (p.Contains("PMDG 737-800", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-738";
            if (p.Contains("PMDG 737-900", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-739";
        }
        else if (profileId == "pmdg-777")
        {
            if (p.Contains("PMDG 777F", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-77f";
            if (p.Contains("PMDG 777-200LR", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-77l";
            if (p.Contains("PMDG 777-200ER", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-772";
            if (p.Contains("PMDG 777-300ER", StringComparison.OrdinalIgnoreCase)) return "pmdg-aircraft-77w";
        }
        return null;
    }

    private static List<string> DiscoverIniFiles(string iniName, SimKind sim, IEnumerable<string>? rootsOverride)
    {
        var roots = rootsOverride?.ToList() ?? DefaultRoots(sim);
        var found = new List<string>();
        foreach (var root in roots.Where(Directory.Exists))
        {
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(root, "pmdg-aircraft-*", SearchOption.AllDirectories))
                {
                    string candidate = Path.Combine(dir, "work", iniName);
                    if (File.Exists(candidate)) found.Add(Path.GetFullPath(candidate));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return found.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> DefaultRoots(SimKind sim)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var roots2024 = new[]
        {
            Path.Combine(local, "Packages", "Microsoft.Limitless_8wekyb3d8bbwe", "LocalState", "WASM"),
            Path.Combine(roaming, "Microsoft Flight Simulator 2024", "WASM")
        };
        var roots2020 = new[]
        {
            Path.Combine(local, "Packages", "Microsoft.FlightSimulator_8wekyb3d8bbwe", "LocalState", "WASM"),
            Path.Combine(local, "Packages", "Microsoft.FlightSimulator_8wekyb3d8bbwe", "LocalState", "packages"),
            Path.Combine(roaming, "Microsoft Flight Simulator", "Packages")
        };
        return sim switch
        {
            SimKind.Msfs2024 => [.. roots2024],
            SimKind.Msfs2020 => [.. roots2020],
            _ => [.. roots2024, .. roots2020]
        };
    }

    /// <summary>
    /// Drops leftover WASM work folders from uninstalled PMDG packages (e.g. pmdg-aircraft-77w-2024 left behind
    /// after uninstalling while pmdg-aircraft-77w is active) whenever we can see installed Community/Official packages.
    /// </summary>
    private static List<string> FilterByInstalledPackages(List<string> candidates, SimKind sim, IEnumerable<string>? packageRootsOverride)
    {
        if (candidates.Count == 0) return candidates;
        var pkgRoots = (packageRootsOverride?.ToList() ?? DiscoverInstalledPackageRoots(sim))
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (pkgRoots.Count == 0) return candidates;

        var installedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in pkgRoots)
        {
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(root, "pmdg-aircraft-*", SearchOption.TopDirectoryOnly))
                    installedNames.Add(Path.GetFileName(dir));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }

        // Only filter if we positively found at least one installed pmdg-aircraft-* package (avoids breaking custom Addons Linker setups).
        if (installedNames.Count == 0) return candidates;
        var active = candidates.Where(c => installedNames.Contains(PackageFolderName(c))).ToList();
        return active.Count > 0 ? active : candidates;
    }

    private static List<string> DiscoverInstalledPackageRoots(SimKind sim)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var cfgFiles2024 = new[]
        {
            Path.Combine(local, "Packages", "Microsoft.Limitless_8wekyb3d8bbwe", "LocalCache", "UserCfg.opt"),
            Path.Combine(roaming, "Microsoft Flight Simulator 2024", "UserCfg.opt")
        };
        var cfgFiles2020 = new[]
        {
            Path.Combine(local, "Packages", "Microsoft.FlightSimulator_8wekyb3d8bbwe", "LocalCache", "UserCfg.opt"),
            Path.Combine(roaming, "Microsoft Flight Simulator", "UserCfg.opt")
        };
        var selectedCfgs = sim switch
        {
            SimKind.Msfs2024 => cfgFiles2024,
            SimKind.Msfs2020 => cfgFiles2020,
            _ => [.. cfgFiles2024, .. cfgFiles2020]
        };

        var roots = new List<string>();
        foreach (var cfg in selectedCfgs.Where(File.Exists))
        {
            try
            {
                foreach (var raw in File.ReadLines(cfg))
                {
                    string line = raw.Trim();
                    if (!line.StartsWith("InstalledPackagesPath", StringComparison.OrdinalIgnoreCase)) continue;
                    int firstQuote = line.IndexOf('"');
                    int lastQuote = line.LastIndexOf('"');
                    if (firstQuote >= 0 && lastQuote > firstQuote)
                    {
                        string baseDir = line[(firstQuote + 1)..lastQuote];
                        roots.Add(Path.Combine(baseDir, "Community"));
                        roots.Add(Path.Combine(baseDir, "Community2024"));
                        roots.Add(Path.Combine(baseDir, "Official", "OneStore"));
                        roots.Add(Path.Combine(baseDir, "Official", "Steam"));
                        roots.Add(Path.Combine(baseDir, "Official2020", "OneStore"));
                        roots.Add(Path.Combine(baseDir, "Official2020", "Steam"));
                        roots.Add(Path.Combine(baseDir, "Official2024", "OneStore"));
                        roots.Add(Path.Combine(baseDir, "Official2024", "Steam"));
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }

        // Standard default fallbacks
        roots.Add(Path.Combine(local, "Packages", "Microsoft.Limitless_8wekyb3d8bbwe", "LocalCache", "Packages", "Community"));
        roots.Add(Path.Combine(local, "Packages", "Microsoft.FlightSimulator_8wekyb3d8bbwe", "LocalCache", "Packages", "Community"));
        return roots;
    }
}
