using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace CheckerenList.Core;

/// <summary>
/// Lightweight embedded-JSON localization engine supporting Turkish, English, German, Spanish,
/// French, Portuguese (Brazil), Italian, Polish, Russian, and Simplified Chinese.
/// </summary>
public static class I18n
{
    public static readonly (string Code, string NativeName)[] Languages =
    [
        ("tr", "Türkçe"),
        ("en", "English"),
        ("de", "Deutsch"),
        ("es", "Español"),
        ("fr", "Français"),
        ("pt-BR", "Português (Brasil)"),
        ("it", "Italiano"),
        ("pl", "Polski"),
        ("ru", "Русский"),
        ("zh-CN", "简体中文")
    ];

    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static string Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "en";
        foreach (var (c, _) in Languages)
            if (string.Equals(c, code.Trim(), StringComparison.OrdinalIgnoreCase))
                return c;
        return "en";
    }

    public static string NativeName(string? code)
    {
        string norm = Normalize(code);
        foreach (var (c, name) in Languages)
            if (c == norm) return name;
        return "English";
    }

    public static string CodeFromNative(string? native)
    {
        if (!string.IsNullOrWhiteSpace(native))
            foreach (var (c, name) in Languages)
                if (string.Equals(name, native.Trim(), StringComparison.OrdinalIgnoreCase))
                    return c;
        return "en";
    }

    public static CultureInfo Culture(string? language) => Normalize(language) switch
    {
        "tr" => CultureInfo.GetCultureInfo("tr-TR"),
        "de" => CultureInfo.GetCultureInfo("de-DE"),
        "es" => CultureInfo.GetCultureInfo("es-ES"),
        "fr" => CultureInfo.GetCultureInfo("fr-FR"),
        "pt-BR" => CultureInfo.GetCultureInfo("pt-BR"),
        "it" => CultureInfo.GetCultureInfo("it-IT"),
        "pl" => CultureInfo.GetCultureInfo("pl-PL"),
        "ru" => CultureInfo.GetCultureInfo("ru-RU"),
        "zh-CN" => CultureInfo.GetCultureInfo("zh-CN"),
        _ => CultureInfo.GetCultureInfo("en-US")
    };

    public static string T(string? language, string turkish, string english)
    {
        string lang = Normalize(language);
        if (lang == "tr") return turkish;
        if (lang == "en") return english;
        var dict = Cache.GetOrAdd(lang, LoadLocale);
        return dict.TryGetValue(english, out var translated) && !string.IsNullOrEmpty(translated)
            ? translated
            : english;
    }

    public static string F(string? language, string turkishFormat, string englishFormat, params object?[] args) =>
        string.Format(Culture(language), T(language, turkishFormat, englishFormat), args);

    private static IReadOnlyDictionary<string, string> LoadLocale(string lang)
    {
        try
        {
            using var stream = typeof(I18n).Assembly.GetManifestResourceStream($"CheckerenList.Core.locales.{lang}.json");
            if (stream is null) return new Dictionary<string, string>();
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
            return map ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }
}
