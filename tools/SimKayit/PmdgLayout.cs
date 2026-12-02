using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Field offsets of PMDG_NG3_Data, worked out at run time from the header installed with the aircraft, so PMDG's
/// file is not copied into this project. Uses the C compiler's default (natural) alignment.
/// </summary>
public sealed class PmdgLayout
{
    public sealed record Field(string Name, string Type, int Count, int Offset, int Size);

    public List<Field> Fields { get; } = [];
    public int Size { get; private set; }

    private static readonly Dictionary<string, int> Sizes = new()
    {
        ["bool"] = 1, ["char"] = 1, ["unsigned char"] = 1, ["short"] = 2, ["unsigned short"] = 2,
        ["int"] = 4, ["unsigned int"] = 4, ["float"] = 4, ["DWORD"] = 4, ["double"] = 8
    };

    public static PmdgLayout Parse(string header, string structName = "PMDG_NG3_Data", int pack = 8)
    {
        var text = Regex.Replace(header, @"/\*.*?\*/", "", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        text = Regex.Replace(text, @"//[^\r\n]*", "", RegexOptions.CultureInvariant);
        var body = Regex.Match(text, @"struct\s+" + structName + @"\s*\{(.*?)\}\s*;", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        if (!body.Success) throw new FormatException(structName + " not found");

        var layout = new PmdgLayout();
        int offset = 0, widest = 1;
        foreach (var raw in body.Groups[1].Value.Split(';'))
        {
            var line = Regex.Replace(raw, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
            if (line.Length == 0) continue;
            var m = Regex.Match(line, @"^((?:unsigned )?[0-9_a-zA-Z]+) ([0-9_a-zA-Z]+)(?: ?\[ ?(\d+) ?\])?$", RegexOptions.CultureInvariant);
            // An unknown line would shift every later field, so refuse rather than guess.
            if (!m.Success || !Sizes.TryGetValue(m.Groups[1].Value, out int size))
                throw new FormatException("unrecognised field: " + line);
            int count = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 1;
            int align = Math.Min(size, pack);
            offset = (offset + align - 1) / align * align;
            layout.Fields.Add(new(m.Groups[2].Value, m.Groups[1].Value, count, offset, size));
            offset += size * count;
            widest = Math.Max(widest, align);
        }
        layout.Size = (offset + widest - 1) / widest * widest;
        return layout;
    }

    /// <summary>Every value as text, one entry per array element; text arrays as one string.</summary>
    public IEnumerable<(string Name, string Value)> Decode(byte[] data)
    {
        foreach (var f in Fields)
        {
            if (f.Name.StartsWith("reserved")) continue;
            if (f.Type == "char")
            {
                yield return (f.Name, Encoding.Latin1.GetString(data, f.Offset, f.Count).Split('\0')[0]);
                continue;
            }
            for (int i = 0; i < f.Count; i++)
            {
                int at = f.Offset + i * f.Size;
                string value = f.Type switch
                {
                    "bool" or "unsigned char" => data[at].ToString(),
                    "short" => BitConverter.ToInt16(data, at).ToString(),
                    "unsigned short" => BitConverter.ToUInt16(data, at).ToString(),
                    "int" => BitConverter.ToInt32(data, at).ToString(),
                    // Whole numbers, or fuel and distance fields would flood the record.
                    "float" => Math.Round(BitConverter.ToSingle(data, at)).ToString(CultureInfo.InvariantCulture),
                    _ => BitConverter.ToUInt32(data, at).ToString()
                };
                yield return (f.Count > 1 ? $"{f.Name}[{i}]" : f.Name, value);
            }
        }
    }
}
