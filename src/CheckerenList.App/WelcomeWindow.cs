using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>
/// First-run setup dialog allowing global users to pick their language, theme, microphone,
/// and basic flight copilot preferences before starting.
/// </summary>
public sealed class WelcomeWindow : Window
{
    public WelcomeWindow(AppSettings settings, bool allowMsfsStartup)
    {
        Title = "CheckerenList • First-run Setup";
        Width = 640;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(ForegroundProperty, "Text");

        var root = new StackPanel { Margin = new Thickness(24) };

        var title = new TextBlock { Text = "CHECKERENLIST", FontSize = 24, FontWeight = FontWeights.Bold };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var subtitle = new TextBlock { FontSize = 13, Margin = new Thickness(0, 2, 0, 16) };
        subtitle.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");

        var sec1 = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 6) };
        sec1.SetResourceReference(TextBlock.ForegroundProperty, "Accent");

        var langBox = new ComboBox { Margin = new Thickness(0, 0, 0, 10) };
        foreach (var (code, native) in I18n.Languages)
            langBox.Items.Add(new ComboBoxItem { Content = native, Tag = code });
        langBox.SelectedIndex = Math.Max(0, Array.FindIndex(I18n.Languages, l => l.Code == I18n.Normalize(settings.Language)));

        var themeRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var themeLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Width = 180 };
        var themeBox = new ComboBox();
        themeRow.Children.Add(themeLabel);
        themeRow.Children.Add(themeBox);

        var sec2 = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 6) };
        sec2.SetResourceReference(TextBlock.ForegroundProperty, "Accent");

        var micRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var micLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Width = 180 };
        var micBox = new ComboBox();
        micRow.Children.Add(micLabel);
        micRow.Children.Add(micBox);

        var pttCheck = new CheckBox { IsChecked = settings.PushToTalk, Margin = new Thickness(0, 4, 0, 6) };
        var msfsCheck = new CheckBox
        {
            IsChecked = allowMsfsStartup && LaunchControl.EnabledFiles().Count > 0,
            IsEnabled = allowMsfsStartup,
            Margin = new Thickness(0, 2, 0, 12)
        };

        var noteText = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 16) };
        noteText.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");

        var startBtn = new Button { Height = 42, FontSize = 14, FontWeight = FontWeights.Bold };
        startBtn.SetResourceReference(Button.BackgroundProperty, "Accent");
        startBtn.Foreground = new SolidColorBrush(Color.FromRgb(10, 16, 28));

        root.Children.Add(title);
        root.Children.Add(subtitle);
        root.Children.Add(sec1);
        root.Children.Add(langBox);
        root.Children.Add(themeRow);
        root.Children.Add(sec2);
        root.Children.Add(micRow);
        root.Children.Add(pttCheck);
        root.Children.Add(msfsCheck);
        root.Children.Add(noteText);
        root.Children.Add(startBtn);
        Content = root;

        bool filling = false;
        void RefreshTexts()
        {
            filling = true;
            string lang = settings.Language;
            string L(string tr, string en) => I18n.T(lang, tr, en);

            Title = "CheckerenList • " + L("İlk Kurulum", "First-run Setup");
            subtitle.Text = L("Uçuş simülasyonu için sesli checklist yardımcısı", "Voice checklist copilot for flight simulation");
            sec1.Text = L("1. Dil ve Görünüm", "1. Language & Appearance");
            themeLabel.Text = L("Tema", "Theme");
            int themeIdx = settings.DayTheme ? 1 : 0;
            themeBox.Items.Clear();
            themeBox.Items.Add(new ComboBoxItem { Content = L("Gece", "Night"), Tag = "night" });
            themeBox.Items.Add(new ComboBoxItem { Content = L("Gündüz", "Day"), Tag = "day" });
            themeBox.SelectedIndex = themeIdx;

            sec2.Text = L("2. Ses ve Başlangıç", "2. Voice & Startup");
            micLabel.Text = L("Mikrofon", "Microphone");
            micBox.Items.Clear();
            micBox.Items.Add(new ComboBoxItem { Content = L("Windows varsayılanı", "Windows default"), Tag = "" });
            foreach (var (_, devName) in VoiceInput.Devices())
            {
                var item = new ComboBoxItem { Content = devName, Tag = devName };
                micBox.Items.Add(item);
                if (devName == settings.InputDevice) micBox.SelectedItem = item;
            }
            if (micBox.SelectedIndex < 0) micBox.SelectedIndex = 0;

            pttCheck.Content = L("Bas-konuş (ATC/telsiz konuşması onay sayılmaz)", "Push-to-talk (recommended)");
            msfsCheck.Content = L("MSFS açılınca CheckerenList de açılsın (2020 ve 2024)", "Start CheckerenList with MSFS (2020 and 2024)");
            noteText.Text = L(
                "İpucu: Checklist metinleri ve sesli yanıtlar havacılık standardı olarak İngilizcedir (ör. “checked”). Tüm ayarları daha sonra Ayarlar sekmesinden değiştirebilirsin.",
                "Tip: Checklist phrasing and voice answers are in English per aviation standard (e.g. “checked”). You can change all options later in Settings.");
            startBtn.Content = L("CheckerenList'i Başlat", "Start CheckerenList");
            filling = false;
        }

        langBox.SelectionChanged += (_, _) =>
        {
            if (filling || langBox.SelectedItem is not ComboBoxItem { Tag: string code }) return;
            settings.Language = I18n.Normalize(code);
            RefreshTexts();
        };
        themeBox.SelectionChanged += (_, _) =>
        {
            if (filling || themeBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
            settings.DayTheme = t == "day";
            Theme.Apply(settings.DayTheme);
        };
        micBox.SelectionChanged += (_, _) =>
        {
            if (filling || micBox.SelectedItem is not ComboBoxItem { Tag: string m }) return;
            settings.InputDevice = m;
        };
        pttCheck.Click += (_, _) => settings.PushToTalk = pttCheck.IsChecked == true;
        startBtn.Click += (_, _) =>
        {
            if (allowMsfsStartup && msfsCheck.IsChecked == true)
                MsfsStartup.ApplyFiles(MsfsStartup.DiscoverFiles(), LaunchControl.Executable, true);
            DialogResult = true;
            Close();
        };

        RefreshTexts();
    }
}
