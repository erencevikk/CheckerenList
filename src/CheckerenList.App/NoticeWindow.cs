using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace CheckerenList.App;

/// <summary>The words of one notification, already in the pilot's language.</summary>
public sealed record NoticeText(string Header, string ReadLabel, string Read, string SayLabel, string Say, string Note, bool Warning,
    double Progress = 0, bool Completed = false);

/// <summary>
/// The corner notification slides in at the top right of the selected monitor when there is something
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
    private readonly Border panel, progressTrack, progressFill, sweepOverlay;
    private readonly StackPanel stack;
    private readonly TranslateTransform slide = new(), contentSlide = new(), sweepSlide = new(-PanelWidth, 0);
    private readonly ScaleTransform progressScale = new(0, 1), panelPulse = new(1, 1), checkScale = new(0.5, 0.5), voiceScale = new(1, 1);
    private readonly Grid checkBadge;
    private readonly System.Windows.Shapes.Path checkPath;
    private readonly System.Windows.Shapes.Ellipse voiceRing;
    private readonly Image sprite3D;
    private readonly SpritePlayer spritePlayer;
    private NoticeText? shown;
    private string monitor = "", lastRead = "";
    private double lastProgress = -1;
    private bool placing, dragging, hiding, wasCompleted;
    public event Action<string>? DisplayMoved;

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

        stack = new StackPanel { Margin = new Thickness(16, 8, 16, 14), RenderTransform = contentSlide };
        foreach (var block in new[] { header, readLabel, read, sayLabel, say, note }) stack.Children.Add(block);

        progressFill = new Border { CornerRadius = new CornerRadius(1.5), RenderTransformOrigin = new Point(0, 0.5), RenderTransform = progressScale };
        progressFill.SetResourceReference(Border.BackgroundProperty, "Accent");
        progressTrack = new Border { Height = 3, Margin = new Thickness(16, 10, 16, 0), CornerRadius = new CornerRadius(1.5), ClipToBounds = true, Child = progressFill };
        progressTrack.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");

        // Sweep shimmer overlay (runs left-to-right on confirm)
        var sweepBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5),
            GradientStops =
            [
                new GradientStop(Color.FromArgb(0, 16, 185, 129), 0.0),
                new GradientStop(Color.FromArgb(64, 16, 185, 129), 0.5),
                new GradientStop(Color.FromArgb(0, 16, 185, 129), 1.0)
            ]
        };
        sweepOverlay = new Border
        {
            Width = PanelWidth * 0.55, IsHitTestVisible = false, Opacity = 0,
            Background = sweepBrush, RenderTransform = sweepSlide,
            HorizontalAlignment = HorizontalAlignment.Left
        };

        // Top-right badge host: voice listening ring + animated SVG checkmark
        voiceRing = new System.Windows.Shapes.Ellipse
        {
            Width = 18, Height = 18, StrokeThickness = 2.2, Opacity = 0,
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = voiceScale
        };
        voiceRing.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");

        var checkCircle = new System.Windows.Shapes.Ellipse { Width = 26, Height = 26 };
        checkCircle.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Ok");
        checkPath = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 7,13.5 L 11,17.5 L 19,9"),
            Stroke = Brushes.White, StrokeThickness = 2.6,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeDashArray = new DoubleCollection([24]),
            StrokeDashOffset = 24
        };
        checkBadge = new Grid
        {
            Width = 26, Height = 26, Opacity = 0, IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = checkScale
        };
        checkBadge.Children.Add(checkCircle);
        checkBadge.Children.Add(checkPath);

        var badgeHost = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 16, 16, 0), IsHitTestVisible = false
        };
        badgeHost.Children.Add(voiceRing);
        badgeHost.Children.Add(checkBadge);

        sprite3D = new Image
        {
            Width = 58, Height = 58, Opacity = 0, IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 8, 0)
        };
        RenderOptions.SetBitmapScalingMode(sprite3D, BitmapScalingMode.HighQuality);
        spritePlayer = new SpritePlayer(sprite3D, fps: 34);

        var layout = new Grid { ClipToBounds = true };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(progressTrack, 0);
        Grid.SetRow(stack, 1);
        layout.Children.Add(progressTrack);
        layout.Children.Add(stack);
        layout.Children.Add(sweepOverlay);
        Grid.SetRowSpan(sweepOverlay, 2);
        layout.Children.Add(badgeHost);
        Grid.SetRowSpan(badgeHost, 2);
        layout.Children.Add(sprite3D);
        Grid.SetRowSpan(sprite3D, 2);

        var panelTransforms = new TransformGroup();
        panelTransforms.Children.Add(panelPulse);
        panelTransforms.Children.Add(slide);

        panel = new Border
        {
            Child = layout, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1, 1, 1, 1),
            Opacity = 0.96, ClipToBounds = true, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = panelTransforms
        };
        panel.SetResourceReference(Border.BackgroundProperty, "Surface");
        panel.SetResourceReference(Border.BorderBrushProperty, "Accent");
        Content = panel;

        SourceInitialized += (_, _) =>
        {
            nint handle = new WindowInteropHelper(this).Handle;
            ApplyInputStyle(handle);
            Place();
        };
        SizeChanged += (_, _) => Place();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(new Action(Place));
        MouseLeftButtonDown += (_, e) =>
        {
            if (!placing || e.ButtonState != MouseButtonState.Pressed) return;
            dragging = true;
            try
            {
                DragMove();
                nint handle = new WindowInteropHelper(this).Handle;
                if (handle != 0 && NoticeDisplay.ForWindow(handle) is { } display)
                {
                    monitor = display.Key;
                    DisplayMoved?.Invoke(display.Key);
                }
            }
            finally
            {
                dragging = false;
                Place();
            }
        };
    }

    public void SetPlacement(bool enabled)
    {
        if (placing == enabled) return;
        placing = enabled;
        IsHitTestVisible = enabled;
        Cursor = enabled ? Cursors.SizeAll : Cursors.Arrow;
        ApplyInputStyle(new WindowInteropHelper(this).Handle);
    }

    private void ApplyInputStyle(nint handle)
    {
        if (handle == 0) return;
        const int ExtendedStyle = -20;
        const nint ClickThrough = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
        nint style = GetWindowLongPtr(handle, ExtendedStyle) | ToolWindow | NoActivate;
        SetWindowLongPtr(handle, ExtendedStyle, placing ? style & ~ClickThrough : style | ClickThrough);
    }

    public void SetMonitor(string deviceName)
    {
        if (monitor == deviceName) return;
        monitor = deviceName;
        RefreshMonitor();
    }

    public void RefreshMonitor()
    {
        if (IsVisible) Place();
    }

    /// <summary>Shows or changes the notification; null takes it away.</summary>
    public void Present(NoticeText? text)
    {
        if (dragging && text is null) return;
        if (text == shown) return;
        shown = text;
        if (text is null)
        {
            if (IsVisible && !hiding)
            {
                hiding = true;
                var hideTime = new Duration(TimeSpan.FromMilliseconds(220));
                var outAnim = new DoubleAnimation(0, PanelWidth * 0.4, hideTime) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
                outAnim.Completed += (_, _) => { if (hiding) { hiding = false; Hide(); } };
                slide.BeginAnimation(TranslateTransform.XProperty, outAnim);
                panel.BeginAnimation(OpacityProperty, new DoubleAnimation(panel.Opacity, 0, hideTime));
            }
            return;
        }
        hiding = false;
        header.Text = text.Header;
        Set(readLabel, text.ReadLabel);
        Set(read, text.Read);
        Set(sayLabel, text.SayLabel);
        Set(say, text.Say);
        Set(note, text.Note);
        note.SetResourceReference(TextBlock.ForegroundProperty, text.Warning ? "Warn" : "TextDim");
        panel.SetResourceReference(Border.BorderBrushProperty, text.Warning ? "Warn" : "Accent");
        progressTrack.Visibility = text.Progress > 0 || text.Completed ? Visibility.Visible : Visibility.Collapsed;
        progressFill.SetResourceReference(Border.BackgroundProperty, text.Completed ? "Ok" : "Accent");
        if (Math.Abs(text.Progress - lastProgress) > 0.001)
        {
            lastProgress = text.Progress;
            progressScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(text.Progress, TimeSpan.FromMilliseconds(240))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        }
        if (text.Completed && !wasCompleted)
        {
            wasCompleted = true;
            PlayCompletePulse();
        }
        else if (!text.Completed) wasCompleted = false;

        if (!IsVisible)
        {
            lastRead = text.Read;
            Show();
            Place();
            var time = new Duration(TimeSpan.FromMilliseconds(220));
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(PanelWidth * 0.35, 0, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.96, time));
        }
        else
        {
            // Cancel any pending fade-out if a new item arrives mid-hide
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
            panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(120)));
            if (text.Read != lastRead)
            {
                lastRead = text.Read;
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                contentSlide.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
                stack.BeginAnimation(OpacityProperty,
                    new DoubleAnimation(0.35, 1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            }
        }
        // Another program may have put itself above in the meantime.
        Topmost = false;
        Topmost = true;
    }

    internal void SetVoiceState(bool listening, float level)
    {
        if (!IsVisible || hiding) return;
        double targetOpacity = listening ? 0.9 : 0;
        if (Math.Abs(voiceRing.Opacity - targetOpacity) > 0.05)
            voiceRing.BeginAnimation(OpacityProperty, new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(110)));
        if (listening)
        {
            double s = 0.85 + Math.Clamp(level, 0f, 1f) * 0.55;
            voiceScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(s, TimeSpan.FromMilliseconds(70)));
            voiceScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(s, TimeSpan.FromMilliseconds(70)));
        }
    }

    private void PlayCompletePulse()
    {
        var pulse = new DoubleAnimation(1.0, 1.03, TimeSpan.FromMilliseconds(180))
        {
            AutoReverse = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        panelPulse.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
        panelPulse.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
        sprite3D.Width = 74;
        sprite3D.Height = 74;
        spritePlayer.Play(complete: true);
    }

    internal void FlashConfirm()
    {
        if (!IsVisible || hiding) return;
        var okBrush = Theme.Brush("Ok") as SolidColorBrush;
        var accentBrush = Theme.Brush("Accent") as SolidColorBrush;
        if (okBrush is null || accentBrush is null) return;

        // 1. Border glow
        var animated = new SolidColorBrush(okBrush.Color);
        panel.BorderBrush = animated;
        var borderAnim = new ColorAnimation(okBrush.Color, accentBrush.Color, TimeSpan.FromMilliseconds(450))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        borderAnim.Completed += (_, _) => panel.SetResourceReference(Border.BorderBrushProperty, shown?.Warning == true ? "Warn" : "Accent");
        animated.BeginAnimation(SolidColorBrush.ColorProperty, borderAnim);

        // 2. Radar / Shimmer sweep across the card
        sweepOverlay.Opacity = 1;
        var sweepAnim = new DoubleAnimation(-PanelWidth * 0.55, PanelWidth, TimeSpan.FromMilliseconds(340))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        sweepAnim.Completed += (_, _) => sweepOverlay.Opacity = 0;
        sweepSlide.BeginAnimation(TranslateTransform.XProperty, sweepAnim);

        // 3. Blender 3D badge (falls back to vector checkmark if resource unavailable)
        voiceRing.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(60)));
        sprite3D.Width = 56;
        sprite3D.Height = 56;
        if (spritePlayer.Play(complete: false)) return;

        checkBadge.BeginAnimation(OpacityProperty, null);
        checkBadge.Opacity = 1;
        var pop = new DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut }
        };
        checkScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        checkScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        checkPath.StrokeDashOffset = 24;
        var draw = new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(230))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        checkPath.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, draw);

        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(240))
        {
            BeginTime = TimeSpan.FromMilliseconds(620)
        };
        checkBadge.BeginAnimation(OpacityProperty, fadeOut);
    }

    internal void FlashWarning()
    {
        if (!IsVisible || hiding) return;
        var warnBrush = Theme.Brush("Warn") as SolidColorBrush;
        var accentBrush = Theme.Brush("Accent") as SolidColorBrush;
        if (warnBrush is not null && accentBrush is not null)
        {
            var animated = new SolidColorBrush(warnBrush.Color);
            panel.BorderBrush = animated;
            var borderAnim = new ColorAnimation(warnBrush.Color, accentBrush.Color, TimeSpan.FromMilliseconds(550))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            borderAnim.Completed += (_, _) => panel.SetResourceReference(Border.BorderBrushProperty, shown?.Warning == true ? "Warn" : "Accent");
            animated.BeginAnimation(SolidColorBrush.ColorProperty, borderAnim);
        }
        sprite3D.Width = 56;
        sprite3D.Height = 56;
        spritePlayer.Play(SpriteAnimKind.Warning);
    }

    private static void Set(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Place()
    {
        if (dragging) return;
        nint handle = new WindowInteropHelper(this).Handle;
        if (NoticeDisplay.WindowBounds(handle) is not { } rect) return;
        var screen = NoticeDisplay.Resolve(monitor, NoticeDisplay.Connected());
        if (screen is null) return;

        // The work area and HWND positions are both in Win32 screen coordinates, including negative offsets.
        int gap = (int)Math.Round(Gap * VisualTreeHelper.GetDpi(this).DpiScaleX);
        var (x, y) = CornerPosition(screen.WorkingArea, rect.Width, gap);
        if (x == rect.Left && y == rect.Top) return;
        NoticeDisplay.SetWindowLocation(handle, x, y);
    }

    internal static (int X, int Y) CornerPosition(System.Drawing.Rectangle workArea, int windowWidth, int gap) =>
        (Math.Max(workArea.Left, workArea.Right - windowWidth - gap), workArea.Top + gap);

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
