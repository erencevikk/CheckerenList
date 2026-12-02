using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace CheckerenList.App;

/// <summary>The words of one notification, already in the pilot's language.</summary>
public sealed record NoticeText(string Header, string ReadLabel, string Read, string SayLabel, string Say, string Note, bool Warning);

/// <summary>
/// The corner notification, meant for pilots with one screen: it slides in at the top right when there is something
/// to read or answer and leaves when there is not. It never takes focus and every click goes through to what is
/// behind it, so it cannot get in the way of the cockpit. It is an ordinary window: nothing is injected into the
/// sim, so it cannot appear over exclusive full screen or in VR.
/// </summary>
public sealed class NoticeWindow : Window
{
    private const double PanelWidth = 440, Gap = 18;
    private readonly TextBlock header = new() { FontSize = 12, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock readLabel = new() { FontSize = 11, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock read = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock sayLabel = new() { FontSize = 11, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock say = new() { FontSize = 24, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock note = new() { FontSize = 12, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly Border panel;
    private readonly TranslateTransform slide = new();
    private NoticeText? shown;

    public NoticeWindow()
    {
        Title = "CheckerenList bildirim";
        Width = PanelWidth;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;
        FontFamily = new FontFamily("Segoe UI");
        SetResourceReference(ForegroundProperty, "Text");
        header.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        readLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        sayLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        say.SetResourceReference(TextBlock.ForegroundProperty, "Accent");

        var stack = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };
        foreach (var block in new[] { header, readLabel, read, sayLabel, say, note }) stack.Children.Add(block);
        panel = new Border
        {
            Child = stack, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1, 1, 1, 1),
            Opacity = 0.96, RenderTransform = slide
        };
        panel.SetResourceReference(Border.BackgroundProperty, "Surface");
        panel.SetResourceReference(Border.BorderBrushProperty, "Accent");
        Content = panel;

        SourceInitialized += (_, _) =>
        {
            nint handle = new WindowInteropHelper(this).Handle;
            const int ExtendedStyle = -20;
            const nint ClickThrough = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
            SetWindowLongPtr(handle, ExtendedStyle, GetWindowLongPtr(handle, ExtendedStyle) | ClickThrough | ToolWindow | NoActivate);
        };
        SizeChanged += (_, _) => Place();
    }

    /// <summary>Shows or changes the notification; null takes it away.</summary>
    public void Present(NoticeText? text)
    {
        if (text == shown) return;
        shown = text;
        if (text is null)
        {
            Hide();
            return;
        }
        header.Text = text.Header;
        Set(readLabel, text.ReadLabel);
        Set(read, text.Read);
        Set(sayLabel, text.SayLabel);
        Set(say, text.Say);
        Set(note, text.Note);
        note.SetResourceReference(TextBlock.ForegroundProperty, text.Warning ? "Warn" : "TextDim");
        panel.SetResourceReference(Border.BorderBrushProperty, text.Warning ? "Warn" : "Accent");
        if (!IsVisible)
        {
            Show();
            Place();
            var time = new Duration(TimeSpan.FromMilliseconds(220));
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(PanelWidth * 0.35, 0, time) { EasingFunction = new CubicEase() });
            panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.96, time));
        }
        // Another program may have put itself above in the meantime.
        Topmost = false;
        Topmost = true;
    }

    private static void Set(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Top right of the main screen, which is the only screen for those this is meant for.</summary>
    private void Place()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - Width - Gap;
        Top = area.Top + Gap;
    }

    public bool SaveScreenshot(string path)
    {
        if (!IsVisible) return false;
        slide.BeginAnimation(TranslateTransform.XProperty, null);
        panel.BeginAnimation(OpacityProperty, null);
        UpdateLayout();
        int width = (int)Math.Ceiling(panel.ActualWidth), height = (int)Math.Ceiling(panel.ActualHeight);
        if (width < 1 || height < 1) return false;
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            d.DrawRectangle(Theme.Brush("Bg"), null, new Rect(0, 0, width, height));
            d.DrawRectangle(new VisualBrush(panel), null, new Rect(0, 0, width, height));
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return true;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
}
