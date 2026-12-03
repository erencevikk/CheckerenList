using CheckerenList.Core;

namespace CheckerenList.App;

public partial class MainWindow
{
    private HistoryEntry? miniConfirmation;
    private (string Context, string Words, DateTimeOffset Until) miniVoiceFeedback;

    private void ShowMiniVoiceFeedback(string words, string context)
    {
        if (context.Length > 0)
            miniVoiceFeedback = (context, words, DateTimeOffset.UtcNow.AddSeconds(5));
    }

    private string MiniFeedback(DateTimeOffset now)
    {
        if (session.Engine.State == RunState.Running && session.Engine.Current is { } run &&
            miniVoiceFeedback.Until > now && miniVoiceFeedback.Context == VoiceContext())
        {
            string words = miniVoiceFeedback.Words.Trim();
            words = words.Length > 22 ? words[..21] + "…" : words;
            string expected = run.Item.Options.Count > 0
                ? string.Join(" / ", run.Item.Options.Select(option => option.Response).Where(value => value.Length > 0).Distinct().Take(2))
                : run.Answer;
            if (string.IsNullOrWhiteSpace(expected)) expected = "checked";
            if (words.Length == 0) return L($"Anlaşılmadı · Beklenen {expected}", $"Unclear · Expected {expected}");
            return L($"Duyulan “{words}” · Beklenen {expected}", $"Heard “{words}” · Expected {expected}");
        }
        if (!Settings.MiniHudConfirmFeedback || miniConfirmation is not { } entry || now >= entry.Time.AddSeconds(3))
            return "";
        return entry.Status switch
        {
            "Verified" => L("Telemetri doğruladı", "Verified by telemetry"),
            _ when entry.Mismatch => L("Pilot onayı · telemetri uyuşmadı", "Pilot confirmed · telemetry disagreed"),
            _ when entry.NoData => L("Pilot onayı · telemetri yok", "Pilot confirmed · telemetry unavailable"),
            "PilotVoice" => L("Pilot onayı · ses", "Pilot confirmed · voice"),
            _ => L("Pilot onayı · manuel", "Pilot confirmed · manual")
        };
    }
}
