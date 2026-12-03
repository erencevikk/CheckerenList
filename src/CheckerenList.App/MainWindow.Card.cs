using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>
/// Every checklist of an aircraft on one page, laid out like the paper card.
/// </summary>
public partial class MainWindow
{
    /// <summary>Null: follow the aircraft in the simulator.</summary>
    private string? cardProfileId;
    private bool cardPhrases, cardFilling;
    private string cardShown = "";
    private readonly Dictionary<string, FrameworkElement> cardBlocks = [];

    private AircraftProfile? CardProfile =>
        session.Profiles.FirstOrDefault(p => p.Id == cardProfileId) ?? session.Profile ??
        session.Profiles.FirstOrDefault(p => p.Id == "fenix-a320") ?? session.Profiles.FirstOrDefault();

    private void WireCard()
    {
        CardAircraft.SelectionChanged += (_, _) =>
        {
            if (cardFilling || CardAircraft.SelectedItem is not ComboBoxItem item) return;
            cardProfileId = (string)item.Tag == "" ? null : (string)item.Tag;
            CardScroll.ScrollToTop();
            rendering = true;
        };
        CardShowPhrases.Click += (_, _) =>
        {
            cardPhrases = CardShowPhrases.IsChecked == true;
            if (cardPhrases) PrepareVoiceGuide();
            rendering = true;
        };
    }

    private void RenderCard()
    {
        if (!ReferenceEquals(Tabs.SelectedItem, TabCard)) return;
        var profile = CardProfile;
        var engine = session.Engine;
        bool live = profile is not null && ReferenceEquals(profile, session.Profile);
        // Rebuilt only when something on it has changed, so reading and scrolling are not disturbed.
        string now = string.Join("|", Settings.Language, Settings.DayTheme, profile?.Id, cardProfileId, cardPhrases, cardPhrases ? voice.LoadedModel : "", live, session.Profiles.Count,
            live ? string.Join(",", profile!.Checklists.Select(l => $"{session.Scheduler.State(l.Id)}{session.Scheduler.Done(l.Id)}{session.Scheduler.CompletedIds.Contains(l.Id)}")) : "",
            live ? $"{engine.Checklist?.Id}{engine.State}{engine.Index}{session.Offer?.Id}" + string.Join("", engine.Items.Select(i => $"{(int)i.Status}{i.Mismatch}{i.NoData}")) : "");
        if (now == cardShown) return;
        cardShown = now;

        cardFilling = true;
        CardAircraft.Items.Clear();
        CardAircraft.Items.Add(new ComboBoxItem { Tag = "", Content = L("Simdeki uçak (otomatik)", "Aircraft in the sim (automatic)") });
        foreach (var other in session.Profiles) CardAircraft.Items.Add(new ComboBoxItem { Tag = other.Id, Content = other.Name });
        CardAircraft.SelectedItem = CardAircraft.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == (cardProfileId ?? ""));
        cardFilling = false;
        CardShowPhrases.Content = L("Sesle söylenebilecek sözleri göster", "Show the phrases you can say");
        CardShowPhrases.IsChecked = cardPhrases;

        CardIndex.Children.Clear();
        CardLeft.Children.Clear();
        CardRight.Children.Clear();
        cardBlocks.Clear();
        if (profile is null) return;
        CardTitle.Text = profile.Name;

        // Two columns read down the left one, then the right one, like the paper card.
        int total = profile.Checklists.Sum(l => l.Items.Count + 2), used = 0;
        foreach (var list in profile.Checklists)
        {
            var block = CardList(list, live);
            cardBlocks[list.Id] = block;
            (used < total / 2 ? CardLeft : CardRight).Children.Add(block);
            used += list.Items.Count + 2;
            var jump = new Button { Content = list.Title, FontSize = 12, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 6) };
            jump.Click += (_, _) => cardBlocks.GetValueOrDefault(list.Id)?.BringIntoView();
            CardIndex.Children.Add(jump);
        }
    }

    private (string Text, string Brush)? CardBadge(ChecklistDefinition list)
    {
        var engine = session.Engine;
        if (ReferenceEquals(engine.Checklist, list) && engine.State == RunState.Holding) return (L("BEKLEMEDE", "HOLDING"), "Warn");
        if (ReferenceEquals(engine.Checklist, list) && engine.Active) return ($"{L("OKUNUYOR", "READING")} {engine.Index + 1}/{engine.Items.Count}", "Accent");
        if (ReferenceEquals(session.Offer, list)) return (L("HAZIR", "READY"), "Accent");
        if (ReferenceEquals(engine.Checklist, list) && engine.State == RunState.AllSkipped) return (AllSkippedText(), "Warn");
        if (session.Scheduler.CompletedIds.Contains(list.Id))
            return ReferenceEquals(engine.Checklist, list) && engine.Items.Any(i => i.Status == ItemStatus.Skipped)
                ? (L("ATLANANLA BİTTİ", "DONE WITH SKIPS"), "Warn") : (L("TAMAM", "DONE"), "Ok");
        if (session.Scheduler.Done(list.Id)) return (L("YARIM KALDI", "NOT FINISHED"), "Warn");
        return session.Scheduler.State(list.Id) == OfferState.Passed ? (L("ZAMANI GEÇTİ", "PASSED"), "Warn") : null;
    }

    private FrameworkElement CardList(ChecklistDefinition list, bool live)
    {
        var rows = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        if (live && session.CanStartFromCard(list))
        {
            var start = new Button { Content = L("Başlat", "Start"), Margin = new Thickness(6, 0, 0, 0) };
            start.Click += (_, _) =>
            {
                if (!session.StartFromCard(list, current => MessageBox.Show(this,
                    L($"{current.Title} açık. Onu kapatıp {list.Title} listesini başlatmak istiyor musun?",
                        $"{current.Title} is open. Close it and start {list.Title}?"),
                    "CheckerenList", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)) return;
                if (session.Capture() is { } flight) flightStore.Save(flight);
                rendering = true;
            };
            DockPanel.SetDock(start, Dock.Right);
            header.Children.Add(start);
        }
        if (live && CardBadge(list) is { } badge)
        {
            var state = Text(badge.Text, 12, false, FontWeights.Bold);
            state.SetResourceReference(TextBlock.ForegroundProperty, badge.Brush);
            state.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(state, Dock.Right);
            header.Children.Add(state);
        }
        var title = Text(list.Title.ToUpperInvariant() + (Settings.Language == "tr" && list.TitleTr.Length > 0 ? "  ·  " + list.TitleTr : ""), 14, false, FontWeights.Bold);
        title.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        header.Children.Add(title);
        rows.Children.Add(header);

        var engine = session.Engine;
        bool open = live && ReferenceEquals(engine.Checklist, list) && engine.State != RunState.Stopped;
        for (int i = 0; i < list.Items.Count; i++)
        {
            var run = open && i < engine.Items.Count ? engine.Items[i] : null;
            rows.Children.Add(CardLine(list.Items[i], run, open && engine.Active && i == engine.Index));
        }
        var box = new Border { Child = rows, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 10) };
        box.SetResourceReference(Border.BackgroundProperty, "Surface");
        box.SetResourceReference(Border.BorderBrushProperty, open && engine.Active ? "Accent" : "Border");
        return box;
    }

    private FrameworkElement CardLine(ChecklistItem item, ItemRun? run, bool current)
    {
        // The note carries who answers, e.g. "(BOTH: iki pilot)", and whether the paper leaves the value blank.
        var role = Regex.Match(item.Note, @"\((BOTH[^)]*|ALL|PM|PF|F/O|C)\)");
        bool blank = item.Note.Contains("kâğıtta boş", StringComparison.OrdinalIgnoreCase);
        string rest = role.Success ? item.Note.Remove(role.Index, role.Length) : item.Note;
        if (blank) rest = Regex.Replace(rest, @"^.*?onayla(r)?\.\s*", "");
        rest = rest.Trim(' ', '·');

        var (mark, brush) = run is null || !run.Done ? (current ? "▶" : "", "Accent")
            : run.Mismatch || run.NoData ? ("⚠", "Warn")
            : run.Status == ItemStatus.Skipped ? ("↷", "Warn")
            : run.Status == ItemStatus.ReadAloud ? ("•", "TextDim") : ("✓", "Ok");

        string answer = item.Options.Count > 0 ? CardOptions(item) : blank ? "________" : item.Response;
        if (blank && rest.Length > 0 && rest.Length <= 12) { answer += " " + rest.Trim('(', ')'); rest = ""; }
        if (role.Success) answer += "  (" + role.Groups[1].Value.Split(':')[0] + ")";

        var line = new Grid();
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 14 });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var sign = Text(mark, 13, false, FontWeights.Bold);
        sign.SetResourceReference(TextBlock.ForegroundProperty, brush);
        var question = Text(item.Challenge.TrimEnd('?').ToUpperInvariant(), 13, false, current ? FontWeights.Bold : FontWeights.Normal);
        question.MaxWidth = 215;
        var dots = new Line { X2 = 1, Stretch = Stretch.Fill, StrokeThickness = 1, StrokeDashArray = [1, 3], VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 4, 4) };
        dots.SetResourceReference(Shape.StrokeProperty, "TextDim");
        var reply = Text(answer.ToUpperInvariant(), 13, false, FontWeights.SemiBold);
        reply.MaxWidth = 190;
        reply.TextAlignment = TextAlignment.Right;
        reply.VerticalAlignment = VerticalAlignment.Bottom;
        Grid.SetColumn(question, 1);
        Grid.SetColumn(dots, 2);
        Grid.SetColumn(reply, 3);
        line.Children.Add(sign);
        line.Children.Add(question);
        line.Children.Add(dots);
        line.Children.Add(reply);

        var stack = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
        stack.Children.Add(line);
        void Small(string text, string colour = "TextDim")
        {
            var block = Text(text, 11);
            block.SetResourceReference(TextBlock.ForegroundProperty, colour);
            block.Margin = new Thickness(18, 1, 0, 0);
            stack.Children.Add(block);
        }
        if (rest.Length > 0) Small(rest);
        if (run is { Mismatch: true }) Small(L("telemetri uyuşmadı: ", "telemetry disagreed: ") + run.Reading, "Warn");
        if (run is { NoData: true }) Small(L("veri yoktu, kontrol edilemedi", "no data, could not be checked"), "Warn");
        if (cardPhrases && voice.LoadedModel.Length > 0)
            foreach (var phrase in CardPhraseLines(item)) Small(phrase, "Accent");

        var holder = new Border { Child = stack, BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Brushes.Transparent, CornerRadius = new CornerRadius(3), Padding = new Thickness(3, 0, 0, 0) };
        if (current)
        {
            holder.SetResourceReference(Border.BackgroundProperty, "ActiveRow");
            holder.SetResourceReference(Border.BorderBrushProperty, "Accent");
        }
        return holder;
    }

    /// <summary>The positions as short as on paper: the spoken forms ("Config two", "T A R A") make a line unreadable.</summary>
    private static string CardOptions(ChecklistItem item)
    {
        var all = item.Options.Select(o => o.Response).ToList();
        if (all.All(r => r.StartsWith("Config ", StringComparison.OrdinalIgnoreCase)))
            return "Conf " + string.Join(" / ", all.Select(r => r[7..].Replace("one plus F", "1+F").Replace("two", "2").Replace("three", "3")));
        string question = item.Challenge.TrimEnd('?') + " ";
        return string.Join(" / ", all.Select(r => r.StartsWith(question, StringComparison.OrdinalIgnoreCase) ? r[question.Length..]
            : r.StartsWith("Auto brake ", StringComparison.OrdinalIgnoreCase) ? r["Auto brake ".Length..]   // asked as "Autobrake?" on the 737
            : r.Replace("T A R A", "TA/RA").Replace("T A", "TA")));
    }

    private bool PrepareVoiceGuide()
    {
        try { return voice.LoadModel() is not null; }
        catch (Exception e)
        {
            Log.Write("voice vocabulary", e);
            return false;
        }
    }

    private IEnumerable<string> CardPhraseLines(ChecklistItem item)
    {
        string Say(IEnumerable<string> phrases)
        {
            var available = voice.SayablePhrases(phrases);
            return available.Length > 0 ? string.Join("  ·  ", available) : L("Onayla düğmesini kullan", "Use Confirm");
        }
        if (item.Options.Count > 0)
        {
            foreach (var option in item.Options)
                yield return $"{option.Response} → {Say(option.Accept.Prepend(option.Response))}";
            yield break;
        }
        yield return L("Söyle · ", "Say · ") + Say(VoiceCommands.AcceptedFor(item));
        if (NumericReadbacks.Example(item.Readback) is { } example)
            yield return L("Örnek · ", "Example · ") + example;
    }
}
