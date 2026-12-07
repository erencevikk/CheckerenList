using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CheckerenList.Core;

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
    private readonly TextBlock feedback = new() { FontSize = 12, FontWeight = FontWeights.SemiBold,
        TextTrimming = TextTrimming.CharacterEllipsis, Visibility = Visibility.Collapsed };
    private readonly Button confirm, skip, repeat, hold;
    private readonly Border panel, progressTrack, progressFill;
    private readonly ScaleTransform progressScale = new(0, 1);
    private readonly TranslateTransform textSlide = new(0, 0);
    private readonly StackPanel buttons, textPanel;
    private readonly AppSettings settings;
    private bool dragging;
    private bool relevant, hovering, wasConnected;
    private RunState previousState = RunState.Stopped;
    private string lastLine = "";
    private double lastProgress = -1;
    private DateTimeOffset attentionUntil;

    public MiniWindow(AppSettings settings, Action<string> command, Action save)
    {
        this.settings = settings;
        Title = "CheckerenList mini";
        Width = 570;
        Height = 124;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        FontFamily = new FontFamily("Segoe UI");
        SetResourceReference(ForegroundProperty, "Text");
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        detail.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        feedback.SetResourceReference(TextBlock.ForegroundProperty, "Text");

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

        buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(hold);
        buttons.Children.Add(confirm);
        buttons.Children.Add(repeat);
        buttons.Children.Add(skip);
        buttons.Children.Add(close);
        textPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, RenderTransform = textSlide };
        textPanel.Children.Add(title);
        textPanel.Children.Add(line);
        textPanel.Children.Add(detail);
        textPanel.Children.Add(feedback);
        var dock = new DockPanel { Margin = new Thickness(12, 6, 10, 8) };
        DockPanel.SetDock(buttons, Dock.Right);
        dock.Children.Add(buttons);
        dock.Children.Add(textPanel);

        progressFill = new Border { CornerRadius = new CornerRadius(1.5), RenderTransformOrigin = new Point(0, 0.5), RenderTransform = progressScale };
        progressFill.SetResourceReference(Border.BackgroundProperty, "Accent");
        progressTrack = new Border { Height = 3, Margin = new Thickness(12, 6, 10, 0), CornerRadius = new CornerRadius(1.5), ClipToBounds = true, Child = progressFill };
        progressTrack.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(progressTrack, 0);
        Grid.SetRow(dock, 1);
        layout.Children.Add(progressTrack);
        layout.Children.Add(dock);

        panel = new Border { BorderThickness = new Thickness(1), Child = layout };
        panel.SetResourceReference(Border.BorderBrushProperty, "Accent");
        Content = panel;
        MouseEnter += (_, _) => { hovering = true; RefreshAppearance(); };
        MouseLeave += (_, _) => { hovering = false; RefreshAppearance(); };

        var area = SystemParameters.WorkArea;
        Left = double.IsFinite(settings.MiniLeft) ? Math.Clamp(settings.MiniLeft, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width) : area.Right - Width - 20;
        Top = double.IsFinite(settings.MiniTop) ? Math.Clamp(settings.MiniTop, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - Height) : 40;
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            dragging = true;
            try { DragMove(); }
            finally { dragging = false; }
            var handle = new WindowInteropHelper(this).Handle;
            if (NoticeDisplay.WindowBounds(handle) is not { } rect || NoticeDisplay.ForWindow(handle) is not { } screen) return;
            var work = screen.WorkingArea;
            settings.MiniLeft = Left;
            settings.MiniTop = Top;
            settings.MiniMonitor = screen.Key;
            settings.MiniRelativeX = Relative(rect.Left, work.Left, work.Width - rect.Width);
            settings.MiniRelativeY = Relative(rect.Top, work.Top, work.Height - rect.Height);
            save();
        };
        SourceInitialized += (_, _) =>
        {
            nint handle = new WindowInteropHelper(this).Handle;
            const int ExtendedStyle = -20;
            const nint NoActivate = 0x08000000, ToolWindow = 0x80;
            SetWindowLongPtr(handle, ExtendedStyle, GetWindowLongPtr(handle, ExtendedStyle) | NoActivate | ToolWindow);
        };
        Loaded += (_, _) => RefreshDisplay();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(RefreshDisplay);
    }

    internal void RefreshDisplay()
    {
        if (dragging || settings.MiniMonitor.Length == 0) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (NoticeDisplay.WindowBounds(handle) is not { } rect ||
            NoticeDisplay.Resolve(settings.MiniMonitor, NoticeDisplay.Connected()) is not { } display) return;
        var work = display.WorkingArea;
        int x = work.Left + (int)Math.Round(Math.Max(0, work.Width - rect.Width) * Fraction(settings.MiniRelativeX));
        int y = work.Top + (int)Math.Round(Math.Max(0, work.Height - rect.Height) * Fraction(settings.MiniRelativeY));
        if (x != rect.Left || y != rect.Top) NoticeDisplay.SetWindowLocation(handle, x, y);
    }

    private static double Fraction(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
    private static double Relative(int position, int origin, int available) =>
        available <= 0 ? 0 : Fraction((double)(position - origin) / available);

    private const string PauseSign = "❚❚", ResumeSign = "▶";

    internal void Update(string header, string current, string reading, string feedbackText, bool canConfirm, RunState state,
        bool connected, bool offerOrWarning, DateTimeOffset now, double progress = 0)
    {
        bool holding = state == RunState.Holding;
        bool active = state is RunState.Running or RunState.Holding;
        if ((state is RunState.Completed or RunState.AllSkipped && state != previousState) || (wasConnected && !connected))
            attentionUntil = now.AddSeconds(4);
        previousState = state;
        wasConnected = connected;
        relevant = active || offerOrWarning || feedbackText.Length > 0 || now < attentionUntil;
        // Holding is silent, so this button is how the pilot sees that the copilot is waiting.
        hold.IsEnabled = active;
        hold.Content = holding ? ResumeSign : PauseSign;
        if (holding) hold.SetResourceReference(Control.BorderBrushProperty, "Accent");
        else hold.ClearValue(Control.BorderBrushProperty);
        hold.BorderThickness = new Thickness(holding ? 2 : 1);
        title.Text = header;
        line.Text = current;
        detail.Text = reading;
        feedback.Text = feedbackText;
        feedback.Visibility = feedbackText.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        feedback.ToolTip = feedbackText.Length > 0 ? feedbackText : null;
        confirm.IsEnabled = canConfirm;
        skip.IsEnabled = repeat.IsEnabled = active;
        UpdateAnimations(current, state == RunState.Completed, progress);
        RefreshAppearance();
    }

    private void UpdateAnimations(string current, bool completed, double progress)
    {
        progressFill.SetResourceReference(Border.BackgroundProperty, completed ? "Ok" : "Accent");
        if (Math.Abs(progress - lastProgress) > 0.001)
        {
            lastProgress = progress;
            progressScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new System.Windows.Media.Animation.DoubleAnimation(progress, TimeSpan.FromMilliseconds(240))
                {
                    EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                });
        }
        if (current != lastLine)
        {
            lastLine = current;
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            textSlide.BeginAnimation(TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
            textPanel.BeginAnimation(OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0.4, 1.0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        }
    }

    internal void FlashConfirm()
    {
        var okBrush = Theme.Brush("Ok") as SolidColorBrush;
        var accentBrush = Theme.Brush("Accent") as SolidColorBrush;
        if (okBrush is null || accentBrush is null) return;
        var animated = new SolidColorBrush(okBrush.Color);
        panel.BorderBrush = animated;
        var anim = new System.Windows.Media.Animation.ColorAnimation(okBrush.Color, accentBrush.Color, TimeSpan.FromMilliseconds(420))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
        };
        anim.Completed += (_, _) => panel.SetResourceReference(Border.BorderBrushProperty, "Accent");
        animated.BeginAnimation(SolidColorBrush.ColorProperty, anim);
    }

    private void RefreshAppearance()
    {
        var look = MiniHudAppearance.Evaluate(settings.MiniHudMode, settings.MiniHudOpacity, relevant, hovering);
        var surface = (SolidColorBrush)Theme.Brush("Surface");
        if (panel.Background is not SolidColorBrush brush || brush.Color != surface.Color || brush.Opacity != look.BackgroundOpacity)
            panel.Background = new SolidColorBrush(surface.Color) { Opacity = look.BackgroundOpacity };
        buttons.Opacity = look.ControlsOpacity;
        if (!look.Visible && IsVisible && !dragging) Hide();
        else if (look.Visible && !IsVisible) Show();
    }

    public void SaveScreenshot(string path)
    {
        var root = (FrameworkElement)Content;
        var bitmap = new RenderTargetBitmap((int)Width, (int)Height, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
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
