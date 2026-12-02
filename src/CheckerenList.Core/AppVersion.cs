using System.Text.RegularExpressions;

namespace CheckerenList.Core;

/// <summary>Version precedence for local installations. Build metadata does not affect precedence.</summary>
public sealed record AppVersion(Version Core, string Prerelease = "") : IComparable<AppVersion>
{
    private static readonly Regex Tag = new(@"\A(?<core>(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*))(?:-(?<pre>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z");

    public AppVersion(int major, int minor, int patch) : this(new Version(major, minor, patch)) { }

    public static AppVersion? Parse(string? label)
    {
        if (label is null) return null;
        var match = Tag.Match(label);
        if (!match.Success || !Version.TryParse(match.Groups["core"].Value, out var core)) return null;
        var prerelease = match.Groups["pre"].Value;
        if (prerelease.Split('.').Any(id => id.Length > 1 && id[0] == '0' && Numeric(id))) return null;
        return new(core, prerelease);
    }

    private static bool Numeric(string identifier) => identifier.All(char.IsAsciiDigit);

    public int CompareTo(AppVersion? other)
    {
        if (other is null) return 1;
        int coreOrder = Core.CompareTo(other.Core);
        if (coreOrder != 0) return coreOrder;
        if (Prerelease.Length == 0 || other.Prerelease.Length == 0)
            return (Prerelease.Length == 0).CompareTo(other.Prerelease.Length == 0);

        string[] left = Prerelease.Split('.'), right = other.Prerelease.Split('.');
        for (int i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            bool leftNumeric = Numeric(left[i]), rightNumeric = Numeric(right[i]);
            if (leftNumeric != rightNumeric) return leftNumeric ? -1 : 1;
            if (leftNumeric && left[i].Length != right[i].Length) return left[i].Length.CompareTo(right[i].Length);
            int order = string.CompareOrdinal(left[i], right[i]);
            if (order != 0) return order;
        }
        return left.Length.CompareTo(right.Length);
    }

    public override string ToString() => Prerelease.Length == 0 ? Core.ToString(3) : $"{Core.ToString(3)}-{Prerelease}";
}
