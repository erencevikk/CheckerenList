using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>
/// Shown once after updating to a newer CheckerenList version.
/// </summary>
public sealed class WhatsNewWindow : Window
{
    public WhatsNewWindow(Window owner, IReadOnlyList<ReleaseNote> notes, string? language)
    {
        string L(string tr, string en) => I18n.T(language, tr, en);

        Owner = owner;
        Title = L("CheckerenList • Yenilikler", "CheckerenList • What's New");
        Width = 600;
        MaxHeight = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Segoe UI");
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(ForegroundProperty, "Text");

        var root = new DockPanel { Margin = new Thickness(22) };

        var closeBtn = new Button
        {
            Content = L("Tamam", "Got it"),
            Height = 38,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 14, 0, 0),
            IsDefault = true,
            IsCancel = true
        };
        closeBtn.SetResourceReference(Button.BackgroundProperty, "Accent");
        closeBtn.Foreground = new SolidColorBrush(Color.FromRgb(10, 16, 28));
        closeBtn.Click += (_, _) => Close();
        DockPanel.SetDock(closeBtn, Dock.Bottom);
        root.Children.Add(closeBtn);

        var header = new TextBlock
        {
            Text = L("CheckerenList güncellendi", "CheckerenList was updated"),
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var list = new StackPanel();
        foreach (var note in notes)
        {
            var ver = new TextBlock
            {
                Text = $"v{note.Version}",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 8, 0, 6)
            };
            list.Children.Add(ver);

            foreach (var line in note.Lines(language))
            {
                var item = new TextBlock
                {
                    Text = "• " + line,
                    FontSize = 13.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 0, 0, 6)
                };
                list.Children.Add(item);
            }
        }

        root.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = list
        });
        Content = root;
    }
}
