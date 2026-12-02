using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CheckerenList.App;

/// <summary>
/// Optional always-on-top checklist strip. It never takes keyboard focus, so clicking it does not pull focus
/// away from the simulator. It is an ordinary window: nothing is injected into the sim.
/// </summary>
public sealed class MiniWindow : Window
{
    private readonly TextBlock title = new() { FontSize = 12 };
    private readonly TextBlock line = new() { FontSize = 17, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxHeight = 50, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock detail = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button confirm, skip, repeat, hold;

    public MiniWindow(AppSettings settings, Action<string> command)
    {
        Title = "CheckerenList mini";
        Width = 570;
        Height = 124;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        FontFamily = new FontFamily("Segoe UI");
        SetResourceReference(BackgroundProperty, "Surface");
        SetResourceReference(ForegroundProperty, "Text");
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        detail.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");

        Button Make(string text, string action)
        {
            var b = new Button { Content = text, Width = 44, MinHeight = 32, Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0), Focusable = false };
            b.Click += (_, _) => command(action);
            return b;
        }
        confirm = Make("✓", "confirm");
        repeat = Make("↻", "repeat");
        skip = Make("»", "skip");
        hold = Make(PauseSign, "hold");
        var close = Make("✕", "");
        close.Click += (_, _) => Close();

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(hold);
        buttons.Children.Add(confirm);
        buttons.Children.Add(repeat);
        buttons.Children.Add(skip);
        buttons.Children.Add(close);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(line);
        text.Children.Add(detail);
        var dock = new DockPanel { Margin = new Thickness(12, 8, 10, 8) };
        DockPanel.SetDock(buttons, Dock.Right);
        dock.Children.Add(buttons);
        dock.Children.Add(text);
        var border = new Border { BorderThickness = new Thickness(1), Child = dock };
        border.SetResourceReference(Border.BorderBrushProperty, "Accent");
        Content = border;

        var area = SystemParameters.WorkArea;
        Left = double.IsFinite(settings.MiniLeft) ? Math.Clamp(settings.MiniLeft, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width) : area.Right - Width - 20;
        Top = double.IsFinite(settings.MiniTop) ? Math.Clamp(settings.MiniTop, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - Height) : 40;
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        LocationChanged += (_, _) => { settings.MiniLeft = Left; settings.MiniTop = Top; };
        SourceInitialized += (_, _) =>
        {
            nint handle = new WindowInteropHelper(this).Handle;
            const int ExtendedStyle = -20;
            const nint NoActivate = 0x08000000, ToolWindow = 0x80;
            SetWindowLongPtr(handle, ExtendedStyle, GetWindowLongPtr(handle, ExtendedStyle) | NoActivate | ToolWindow);
        };
    }

    private const string PauseSign = "❚❚", ResumeSign = "▶";

    public void Update(string header, string current, string reading, bool canConfirm, bool canHold, bool holding)
    {
        // Holding is silent, so this button is how the pilot sees that the copilot is waiting.
        hold.IsEnabled = canHold;
        hold.Content = holding ? ResumeSign : PauseSign;
        if (holding) hold.SetResourceReference(Control.BorderBrushProperty, "Accent");
        else hold.ClearValue(Control.BorderBrushProperty);
        hold.BorderThickness = new Thickness(holding ? 2 : 1);
        title.Text = header;
        line.Text = current;
        detail.Text = reading;
        confirm.IsEnabled = canConfirm;
    }

    public void SaveScreenshot(string path)
    {
        var root = (FrameworkElement)Content;
        var bitmap = new RenderTargetBitmap((int)Width, (int)Height, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            d.DrawRectangle(Theme.Brush("Surface"), null, new Rect(0, 0, Width, Height));
            d.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
}
