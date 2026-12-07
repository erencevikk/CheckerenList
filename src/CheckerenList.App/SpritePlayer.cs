using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CheckerenList.App;

internal enum SpriteAnimKind { Confirm, Complete, Warning }

/// <summary>
/// Plays pre-rendered Blender 3D sprite-sheet animations (horizontal 24-frame RGBA strips) inside WPF Image controls.
/// </summary>
internal sealed class SpritePlayer
{
    private const int FrameCount = 24;
    private static readonly Lazy<BitmapSource[]?> ConfirmFrames = new(() => LoadStrip("anim_confirm.png", 128, 128));
    private static readonly Lazy<BitmapSource[]?> CompleteFrames = new(() => LoadStrip("anim_complete.png", 160, 160));
    private static readonly Lazy<BitmapSource[]?> WarningFrames = new(() => LoadStrip("anim_warning.png", 128, 128));

    private readonly Image target;
    private readonly DispatcherTimer timer;
    private BitmapSource[]? active;
    private int index;

    public SpritePlayer(Image target, int fps = 32)
    {
        this.target = target;
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000.0 / fps) };
        timer.Tick += (_, _) => Step();
    }

    public bool Play(bool complete) => Play(complete ? SpriteAnimKind.Complete : SpriteAnimKind.Confirm);

    public bool Play(SpriteAnimKind kind)
    {
        var frames = (kind switch
        {
            SpriteAnimKind.Complete => CompleteFrames,
            SpriteAnimKind.Warning => WarningFrames,
            _ => ConfirmFrames
        }).Value;
        if (frames is null || frames.Length == 0) return false;
        timer.Stop();
        active = frames;
        index = 0;
        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = 1;
        target.Source = frames[0];
        timer.Start();
        return true;
    }

    public void Stop()
    {
        timer.Stop();
        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = 0;
    }

    private void Step()
    {
        if (active is null) { timer.Stop(); return; }
        index++;
        if (index < active.Length)
        {
            target.Source = active[index];
            return;
        }
        timer.Stop();
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220));
        target.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static BitmapSource[]? LoadStrip(string resourceName, int frameWidth, int frameHeight)
    {
        try
        {
            var sheet = new BitmapImage();
            sheet.BeginInit();
            sheet.UriSource = new Uri($"pack://application:,,,/{resourceName}");
            sheet.CacheOption = BitmapCacheOption.OnLoad;
            sheet.EndInit();
            sheet.Freeze();
            if (sheet.PixelWidth < frameWidth * FrameCount || sheet.PixelHeight < frameHeight) return null;
            var frames = new BitmapSource[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                var crop = new CroppedBitmap(sheet, new Int32Rect(i * frameWidth, 0, frameWidth, frameHeight));
                crop.Freeze();
                frames[i] = crop;
            }
            return frames;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>Plays subtle embedded EFB/cockpit confirmation and completion chimes.</summary>
internal static class CockpitChime
{
    private static readonly Lazy<byte[]?> TickBytes = new(() => LoadBytes("sfx_tick.wav"));
    private static readonly Lazy<byte[]?> CompleteBytes = new(() => LoadBytes("sfx_complete.wav"));

    public static void Play(bool complete)
    {
        var bytes = (complete ? CompleteBytes : TickBytes).Value;
        if (bytes is null) return;
        try
        {
            var stream = new MemoryStream(bytes, writable: false);
            using var player = new SoundPlayer(stream);
            player.Play();
        }
        catch { }
    }

    private static byte[]? LoadBytes(string resourceName)
    {
        try
        {
            var info = Application.GetResourceStream(new Uri($"pack://application:,,,/{resourceName}"));
            if (info is null) return null;
            using var ms = new MemoryStream();
            info.Stream.CopyTo(ms);
            return ms.ToArray();
        }
        catch
        {
            return null;
        }
    }
}
