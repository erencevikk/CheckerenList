using System.Text;

namespace CheckerenList.Core;

public sealed record RecordingLine(string AudioId, string Text, string Kind, string Note)
{
    public string FileName => AudioId + ".wav";
}

/// <summary>Everything the copilot can say, once per audio id, in a sensible recording order.</summary>
public static class RecordingList
{
    private static readonly Dictionary<string, string> Pronunciation = new()
    {
        ["Beacon?"] = "BİİKın",
        ["Anti collision light?"] = "ANti kıLİjın layt",
        ["Ground spoilers?"] = "graund SPOYlırz",
        ["Weather radar?"] = "VEdır REYdar",
        ["Altimeters?"] = "ELtimiitırz (Amerikan: alTİmetırz)",
        ["Armed"] = "armd",
        ["Auto or on"] = "OOto or on",
        ["Auto or off"] = "OOto or of",
        ["Zero"] = "ZİRo",
        ["ADIRU?"] = "ey-di-ay-ar-YUU (veya a-Dİ-ru)",
        ["B T V"] = "bii tii vii",
        ["Nose wheel steering disconnect memo?"] = "noz viil STİİring diskoNEKT MEmo"
    };

    /// <param name="onlyProfile">Limit to one aircraft so the first session stays short.</param>
    public static List<RecordingLine> Build(IEnumerable<AircraftProfile> profiles, string? onlyProfile = null)
    {
        var lines = new List<RecordingLine>();
        var seen = new Dictionary<string, string>();
        void Add(SpeechLine line, string kind)
        {
            if (seen.TryGetValue(line.AudioId, out var text))
            {
                if (text != line.Text) throw new InvalidDataException($"Audio id {line.AudioId} used for '{text}' and '{line.Text}'");
                return;
            }
            seen[line.AudioId] = line.Text;
            lines.Add(new(line.AudioId, line.Text, kind, Pronunciation.GetValueOrDefault(line.Text, "")));
        }

        var chosen = profiles.Where(p => onlyProfile is null || p.Id == onlyProfile).ToList();
        foreach (var profile in chosen)
            foreach (var list in profile.Checklists)
            {
                Add(CopilotEngine.Phrases.Title(list), "başlık");
                foreach (var item in list.Items) Add(CopilotEngine.ChallengeLine(item), "soru");
            }
        foreach (var item in chosen.SelectMany(p => p.Checklists).SelectMany(c => c.Items))
        {
            Add(CopilotEngine.ResponseLine(item), "cevap");
            foreach (var option in item.Options) Add(CopilotEngine.ResponseLine(option), "cevap");
        }
        foreach (var line in CopilotEngine.Phrases.All) Add(line, "sistem");
        if (onlyProfile is null || chosen.Any(p => p.ElectronicChecklist is not null))
            foreach (var line in CopilotEngine.Phrases.EclAll) Add(line, "sistem");
        foreach (var list in chosen.SelectMany(p => p.Checklists)) Add(CopilotEngine.Phrases.Ready(list), "sistem");
        foreach (var list in chosen.SelectMany(p => p.Checklists)) Add(CopilotEngine.Phrases.Complete(list), "sistem");
        return lines;
    }

    public static string ToMarkdown(IReadOnlyList<RecordingLine> lines, string folder)
    {
        var b = new StringBuilder();
        b.AppendLine("# CheckerenList — kayıt listesi");
        b.AppendLine();
        b.AppendLine($"Toplam {lines.Count} cümle. Dosyaların bırakılacağı klasör: `{folder}`");
        b.AppendLine();
        b.AppendLine("**cevap** türündeki kayıtlar iki yerde çalar: yardımcı pilot kendisi cevap verdiğinde ve pilot tuş ya da düğmeyle onaylayıp “cevabı seslendir” seçeneğini açtığında. Aynı kayıt yeter, ikinci kez okuma.");
        b.AppendLine();
        b.AppendLine("| Sıra | Dosya adı | Söylenecek cümle | Tür | Telaffuz notu |");
        b.AppendLine("|---:|---|---|---|---|");
        for (int i = 0; i < lines.Count; i++)
            b.AppendLine($"| {i + 1} | `{lines[i].FileName}` | {lines[i].Text} | {lines[i].Kind} | {lines[i].Note} |");
        return b.ToString();
    }

    /// <summary>
    /// Maps numbered Audacity exports (1.wav, 2.wav … or any names ending in a number) to the list order.
    /// Returns the plan only; it refuses when the count or the numbering does not match exactly.
    /// </summary>
    public static List<(string Source, string TargetName)> PlanImport(IEnumerable<string> files, IReadOnlyList<RecordingLine> lines)
    {
        var numbered = files.Select(f =>
        {
            string name = Path.GetFileNameWithoutExtension(f);
            int start = name.Length;
            while (start > 0 && char.IsAsciiDigit(name[start - 1])) start--;
            return (File: f, Number: int.TryParse(name[start..], out int n) ? n : -1);
        }).OrderBy(x => x.Number).ToList();
        if (numbered.Count != lines.Count)
            throw new InvalidDataException($"{lines.Count} dosya bekleniyordu, {numbered.Count} bulundu.");
        for (int i = 0; i < numbered.Count; i++)
            if (numbered[i].Number != i + 1)
                throw new InvalidDataException($"Numaralar 1'den {lines.Count}'e kadar eksiksiz olmalı; sorun: {Path.GetFileName(numbered[i].File)}");
        return numbered.Select((x, i) => (x.File, lines[i].FileName)).ToList();
    }
}
