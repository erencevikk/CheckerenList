using System.Globalization;

namespace CheckerenList.Core;

internal static class SpokenNumbers
{
    private static readonly string[] Small =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
        "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"
    ];
    private static readonly string[] Tens = ["twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];
    private static readonly (string Word, int Factor)[] Scales = [("thousand", 1000), ("hundred", 100)];

    private static int Digit(string word) => word switch
    {
        "oh" => 0,
        "niner" => 9,
        _ => Array.IndexOf(Small, word, 0, 10)
    };

    public static bool TryRead(string text, out double value)
    {
        value = 0;
        bool negative = text.StartsWith("minus ", StringComparison.Ordinal);
        if (negative) text = text[6..];
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int point = Array.FindIndex(words, word => word is "point" or "decimal");
        if (!TryWhole(point < 0 ? words : words[..point], out int whole)) return false;
        value = whole;
        if (point >= 0)
        {
            var fractional = words[(point + 1)..];
            string digits = fractional.Length == 1 && fractional[0].All(char.IsAsciiDigit) ? fractional[0] :
                string.Concat(fractional.Select(word => Digit(word).ToString(CultureInfo.InvariantCulture)));
            if (digits.Length == 0 || !digits.All(char.IsAsciiDigit)) return false;
            value += int.Parse(digits, CultureInfo.InvariantCulture) / Math.Pow(10, digits.Length);
        }
        if (negative) value = -value;
        return true;
    }

    private static bool TryWhole(string[] words, out int value)
    {
        value = 0;
        if (words.Length == 0) return false;
        if (words.Length == 1 && int.TryParse(words[0], NumberStyles.None, CultureInfo.InvariantCulture, out value)) return true;
        if (words.All(word => Digit(word) >= 0))
        {
            foreach (string word in words) value = value * 10 + Digit(word);
            return true;
        }
        foreach (var (word, factor) in Scales)
        {
            int split = Array.IndexOf(words, word);
            if (split <= 0) continue;
            if (!TryWhole(words[..split], out int prefix)) return false;
            var rest = words[(split + 1)..];
            if (rest.FirstOrDefault() == "and") rest = rest[1..];
            int tail = 0;
            if (rest.Length > 0 && !TryWhole(rest, out tail)) return false;
            value = prefix * factor + tail;
            return true;
        }
        if (words.Length == 1 && (value = Array.IndexOf(Small, words[0])) >= 0) return true;
        int tens = Array.IndexOf(Tens, words[0]);
        if (tens >= 0 && words.Length <= 2 && (words.Length == 1 || Digit(words[1]) >= 0))
        {
            value = (tens + 2) * 10 + (words.Length == 2 ? Digit(words[1]) : 0);
            return true;
        }
        if (words.Length >= 2 && Digit(words[0]) >= 0 && TryWhole(words[1..], out int suffix) && suffix is >= 20 and < 100)
        {
            value = Digit(words[0]) * 100 + suffix;
            return true;
        }
        return false;
    }
}
