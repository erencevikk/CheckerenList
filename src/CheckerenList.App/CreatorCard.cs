using CheckerenList.Core;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CheckerenList.App;

/// <summary>
/// The creator's card, shown on every start (adapted from the support window of PilotPing and Guardian).
/// The compact form is used when MSFS starts the app: bottom right, never takes focus, closes by itself.
/// </summary>
public sealed class CreatorCard : Window
{
    private const string YouTubeUrl = "https://www.youtube.com/@eren_cevik";
    private const string SubscribeUrl = "https://www.youtube.com/@eren_cevik?sub_confirmation=1";
    private const string InstagramUrl = "https://www.instagram.com/eren_cevik/";

    private readonly TextBlock update = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
    private readonly Button openRelease;
    private Uri? releasePage;

    public CreatorCard(bool compact, bool turkish, string version, Action? openMain = null)
        : this(compact, turkish ? "tr" : "en", version, openMain) { }

    public CreatorCard(bool compact, string? language, string version, Action? openMain = null)
    {
        string L(string tr, string en) => I18n.T(language, tr, en);
        Title = "CheckerenList";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Segoe UI");
        SetResourceReference(BackgroundProperty, "Surface");
        SetResourceReference(ForegroundProperty, "Text");
        openRelease = Link(L("Yeni sürümü indir", "Download update"), () => { if (releasePage is not null) Open(releasePage.AbsoluteUri); });
        openRelease.Visibility = Visibility.Collapsed;

        TextBlock Line(string text, double size, bool dim = false, bool bold = false, Thickness margin = default)
        {
            var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = margin, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal };
            if (dim) t.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
            return t;
        }
        Ellipse Photo(double size)
        {
            var picture = new BitmapImage(new Uri("pack://application:,,,/eren_cevik.jpg"));
            var circle = new Ellipse { Width = size, Height = size, StrokeThickness = 3, Fill = new ImageBrush(picture) { Stretch = Stretch.UniformToFill } };
            circle.SetResourceReference(Shape.StrokeProperty, "Accent");
            return circle;
        }

        var frame = new Border { BorderThickness = new Thickness(1) };
        frame.SetResourceReference(Border.BorderBrushProperty, "Accent");
        Content = frame;

        if (compact)
        {
            Width = 380;
            Height = 128;
            Topmost = true;
            ShowActivated = false;
            Cursor = Cursors.Hand;
            var text = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Line("Eren Çevik", 17, bold: true));
            text.Children.Add(Line("@eren_cevik", 13, dim: true));
            text.Children.Add(Line(I18n.F(language, "CheckerenList v{0} çalışıyor", "CheckerenList v{0} is running", version), 13, margin: new Thickness(0, 4, 0, 2)));
            text.Children.Add(update);
            var row = new DockPanel { Margin = new Thickness(16, 10, 14, 10) };
            var photo = Photo(78);
            DockPanel.SetDock(photo, Dock.Left);
            row.Children.Add(photo);
            row.Children.Add(text);
            frame.Child = row;
            var area = SystemParameters.WorkArea;
            Left = area.Right - Width - 20;
            Top = area.Bottom - Height - 20;
            var life = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
            life.Tick += (_, _) => Close();
            Loaded += (_, _) => life.Start();
            Closed += (_, _) => life.Stop();
            MouseLeftButtonUp += (_, _) => { openMain?.Invoke(); Close(); };
            SourceInitialized += (_, _) =>
            {
                nint handle = new WindowInteropHelper(this).Handle;
                const nint NoActivate = 0x08000000, ToolWindow = 0x80;
                SetWindowLongPtr(handle, -20, GetWindowLongPtr(handle, -20) | NoActivate | ToolWindow);
            };
            return;
        }

        Width = 840;
        Height = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        KeyDown += (_, e) => { if (e.Key is Key.Escape or Key.Enter) Close(); };

        var left = new StackPanel { Width = 220, Margin = new Thickness(0, 10, 20, 0) };
        left.Children.Add(Photo(180));
        var name = Line("Eren Çevik", 22, bold: true, margin: new Thickness(0, 14, 0, 0));
        name.HorizontalAlignment = HorizontalAlignment.Center;
        left.Children.Add(name);
        var handleText = Line("@eren_cevik", 15, bold: true);
        handleText.HorizontalAlignment = HorizontalAlignment.Center;
        handleText.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        left.Children.Add(handleText);
        var role = Line(L("CheckerenList Geliştiricisi\nHavacılık & Simülasyon", "Creator of CheckerenList\nAviation & Flight Sim"), 13, dim: true, margin: new Thickness(0, 6, 0, 0));
        role.TextAlignment = TextAlignment.Center;
        left.Children.Add(role);

        var right = new StackPanel();
        var heading = Line(L("CheckerenList'e Hoş Geldin Kaptan! ✈", "Welcome to CheckerenList, Captain! ✈"), 22, bold: true);
        heading.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        right.Children.Add(heading);
        right.Children.Add(Line(L(
            "Merhaba Kaptan! Yanında oturan bir yardımcı pilot gibi checklistini okusun diye geliştirdiğim CheckerenList'i ücretsiz olarak paylaşıyorum.\n\n" +
            "Bu projenin gelişimine ve yeni havacılık içeriklerine destek olmak istersen YouTube kanalıma abone olabilir, kanalımıza 'Katıl' üyesi olabilir veya bağışla (Donate / Süper Teşekkür) katkıda bulunabilirsin. Instagram'dan da takip edebilirsin.\n\n" +
            "Desteğin benim için çok değerli. Emniyetli uçuşlar ve iyi inişler!",
            "Hello Captain! I share CheckerenList, a copilot that reads your checklist beside you, free of charge.\n\n" +
            "To support the project and new aviation videos, you can subscribe to my YouTube channel, become a member ('Join') or send a Super Thanks. You can also follow me on Instagram.\n\n" +
            "Your support means a lot. Safe flights and happy landings!"), 14.5, margin: new Thickness(0, 12, 0, 14)));
        right.Children.Add(Link("▶  YouTube:  " + YouTubeUrl, () => Open(YouTubeUrl)));
        right.Children.Add(Link("♦  Instagram:  " + InstagramUrl, () => Open(InstagramUrl)));
        var updates = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        updates.Children.Add(update);
        updates.Children.Add(openRelease);
        right.Children.Add(updates);

        var buttons = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 12, 0, 0) };
        Button Colored(string text, string? colour, Action action)
        {
            var b = new Button { Content = text, Height = 44, FontWeight = FontWeights.Bold, Margin = new Thickness(4, 0, 4, 0) };
            if (colour is not null)
            {
                b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
                b.Foreground = Brushes.White;
            }
            b.Click += (_, _) => action();
            return b;
        }
        buttons.Children.Add(Colored(L("▶ YouTube Abone Ol", "▶ Subscribe"), "#D22630", () => Open(SubscribeUrl)));
        buttons.Children.Add(Colored(L("★ Katıl / Donate", "★ Join / Donate"), "#2676A5", () => Open(YouTubeUrl)));
        buttons.Children.Add(Colored("♦ Instagram", "#A23488", () => Open(InstagramUrl)));
        buttons.Children.Add(Colored(L("Uygulamaya Geç →", "Continue →"), null, Close));

        var body = new DockPanel { Margin = new Thickness(22, 20, 22, 18) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(left, Dock.Left);
        body.Children.Add(buttons);
        body.Children.Add(left);
        body.Children.Add(right);
        frame.Child = body;
    }

    public void ShowUpdate(string text, Uri? page)
    {
        update.Text = text;
        releasePage = page;
        openRelease.Visibility = page is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static Button Link(string text, Action action)
    {
        var button = new Button { Content = text, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
        button.Click += (_, _) => action();
        return button;
    }

    public void SaveScreenshot(string path)
    {
        var root = (FrameworkElement)Content;
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            d.DrawRectangle(Theme.Brush("Surface"), null, new Rect(0, 0, Width, Height));
            d.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        var bitmap = new RenderTargetBitmap((int)Width, (int)Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = System.IO.File.Create(path);
        encoder.Save(stream);
    }

    private static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Log.Write("open link", e); }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
}
