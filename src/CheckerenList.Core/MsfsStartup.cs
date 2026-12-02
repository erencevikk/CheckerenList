using System.Diagnostics;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CheckerenList.Core;

/// <summary>
/// Adds or removes CheckerenList's own entry in MSFS EXE.xml and keeps it pointing at the newest copy.
/// Adapted from PilotPing's MsfsStartup.cs: every other add-on entry is left as it is, a backup is written
/// before any change and unrelated or broken files are not touched.
/// </summary>
public static class MsfsStartup
{
    public const string EntryName = "CheckerenList";
    public const string LaunchArgument = "--msfs";

    public sealed record ApplyResult(IReadOnlyList<string> Updated, IReadOnlyList<string> Skipped, IReadOnlyList<string> Errors);

    public static ApplyResult ApplyFiles(IEnumerable<string> paths, string executable, bool enabled)
    {
        List<string> updated = [], skipped = [], errors = [];
        foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                UpdateFile(path, executable, enabled);
                updated.Add(path);
            }
            catch (InvalidDataException e) when (e.Message == "INVALID_LAUNCH_XML") { skipped.Add(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or XmlException or InvalidOperationException or InvalidDataException)
            {
                errors.Add(path + " — " + e.Message);
            }
        }
        return new(updated, skipped, errors);
    }

    /// <summary>EXE.xml locations of the installed simulators (Store and Steam).</summary>
    public static IEnumerable<string> DiscoverFiles()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach (string folder in new[]
        {
            Path.Combine(local, "Packages", "Microsoft.FlightSimulator_8wekyb3d8bbwe", "LocalCache"),
            Path.Combine(local, "Packages", "Microsoft.Limitless_8wekyb3d8bbwe", "LocalCache"),
            Path.Combine(roaming, "Microsoft Flight Simulator"),
            Path.Combine(roaming, "Microsoft Flight Simulator 2024")
        })
            if (Directory.Exists(folder) && (File.Exists(Path.Combine(folder, "UserCfg.opt")) || File.Exists(Path.Combine(folder, "EXE.xml"))))
                yield return Path.Combine(folder, "EXE.xml");
    }

    private static XmlReader Reader(string xml) => XmlReader.Create(new StringReader(xml),
        new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1024 * 1024 });

    public static XDocument Merge(string? xml, string executable, bool enabled)
    {
        XDocument document;
        if (string.IsNullOrWhiteSpace(xml))
            document = new(new XDeclaration("1.0", "utf-8", null), new XElement("SimBase.Document",
                new XAttribute("Type", "Launch"), new XAttribute("version", "1,0"), new XElement("Descr", "Launch"),
                new XElement("Filename", "EXE.xml"), new XElement("Disabled", "False"), new XElement("Launch.ManualLoad", "False")));
        else
        {
            using var reader = Reader(xml);
            document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        var root = document.Root;
        if (root?.Name != "SimBase.Document" || (string?)root.Attribute("Type") != "Launch") throw new InvalidDataException("INVALID_LAUNCH_XML");
        if (enabled && string.Equals(root.Element("Disabled")?.Value, "True", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("LAUNCH_XML_DISABLED");
        var mine = root.Elements("Launch.Addon").Where(x => (string?)x.Element("Name") == EntryName).ToArray();
        var wanted = enabled
            ? new XElement("Launch.Addon", new XElement("Name", EntryName), new XElement("Disabled", "False"),
                new XElement("ManualLoad", "False"), new XElement("Path", executable),
                new XElement("CommandLine", LaunchArgument), new XElement("NewConsole", "False"))
            : null;
        if (wanted is not null && (!Path.IsPathFullyQualified(executable) || !File.Exists(executable)))
            throw new FileNotFoundException("CHECKERENLIST_EXE_NOT_FOUND");
        // An entry that is already right is left alone, so the file is not rewritten on every start.
        if (wanted is not null && mine.Length == 1 && mine[0].Element("Path")?.Value == executable &&
            mine[0].Element("CommandLine")?.Value == LaunchArgument &&
            string.Equals(mine[0].Element("Disabled")?.Value, "False", StringComparison.OrdinalIgnoreCase))
            return document;
        foreach (var entry in mine) entry.Remove();
        if (wanted is not null) root.Add(wanted);
        return document;
    }

    public static void UpdateFile(string path, string executable, bool enabled)
    {
        path = Path.GetFullPath(path);
        if (!Path.GetFileName(path).Equals("EXE.xml", StringComparison.OrdinalIgnoreCase) || !Directory.Exists(Path.GetDirectoryName(path)))
            throw new InvalidDataException("INVALID_EXE_XML_PATH");
        if (!enabled && !File.Exists(path)) return;
        string? original = File.Exists(path) ? File.ReadAllText(path) : null;
        var document = Merge(original, executable, enabled);
        if (original is not null && XNode.DeepEquals(XDocument.Parse(original, LoadOptions.PreserveWhitespace), document)) return;
        string temporary = path + ".CheckerenList." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = XmlWriter.Create(temporary, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
                document.Save(writer);
            if (File.Exists(path))
            {
                if (File.ReadAllText(path) != original) throw new IOException("EXE_XML_CHANGED_RETRY");
                File.Copy(path, path + ".CheckerenList." + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak", false);
            }
            else if (original is not null) throw new IOException("EXE_XML_CHANGED_RETRY");
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>The executable an EXE.xml currently launches for CheckerenList, or null.</summary>
    public static string? LaunchTarget(string exeXmlPath)
    {
        try
        {
            if (!File.Exists(exeXmlPath)) return null;
            using var reader = Reader(File.ReadAllText(exeXmlPath));
            var root = XDocument.Load(reader).Root;
            if (root?.Name != "SimBase.Document") return null;
            return root.Elements("Launch.Addon").Where(x => (string?)x.Element("Name") == EntryName)
                .Select(x => (string?)x.Element("Path")).LastOrDefault(x => !string.IsNullOrWhiteSpace(x));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or XmlException) { return null; }
    }

    /// <summary>Version of a CheckerenList.exe, read from the CheckerenList.dll next to it.</summary>
    public static AppVersion? VersionOf(string? executable)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable)) return null;
            string dll = Path.Combine(Path.GetDirectoryName(executable)!, "CheckerenList.dll");
            if (!File.Exists(dll)) return null;
            var v = System.Reflection.AssemblyName.GetAssemblyName(dll).Version;
            return AppVersion.Parse(FileVersionInfo.GetVersionInfo(dll).ProductVersion) ??
                (v is null ? null : new AppVersion(v.Major, v.Minor, Math.Max(0, v.Build)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or BadImageFormatException or ArgumentException) { return null; }
    }

    /// <summary>The newest copy among the candidates, or null when the running copy is already the newest.</summary>
    public static string? NewerExecutable(string self, AppVersion selfVersion, IEnumerable<string?> candidates, Func<string?, AppVersion?> versionOf)
    {
        string? best = null;
        AppVersion bestVersion = selfVersion;
        foreach (var candidate in candidates.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.Equals(Path.GetFullPath(candidate!), Path.GetFullPath(self), StringComparison.OrdinalIgnoreCase)) continue;
            if (versionOf(candidate) is { } v && v.CompareTo(bestVersion) > 0) { best = candidate; bestVersion = v; }
        }
        return best;
    }

    /// <summary>
    /// Whether an entry should be pointed at the running copy: yes when it points at another copy that is
    /// missing, unreadable, older, or the same version (the copy just opened wins). A newer one stays.
    /// </summary>
    public static bool ShouldRetarget(string? target, string self, AppVersion selfVersion, Func<string?, AppVersion?> versionOf)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        if (string.Equals(Path.GetFullPath(target), Path.GetFullPath(self), StringComparison.OrdinalIgnoreCase)) return false;
        return CanReplace(versionOf(target), selfVersion);
    }

    public static bool CanReplace(AppVersion? existing, AppVersion current) =>
        current.CompareTo(existing) >= 0;
}
