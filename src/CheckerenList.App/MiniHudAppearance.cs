namespace CheckerenList.App;

public enum MiniHudMode { Smart, Fixed, WhenNeeded }

internal readonly record struct MiniHudAppearance(bool Visible, double BackgroundOpacity, double ControlsOpacity)
{
    internal static double ClampOpacity(double opacity) => double.IsFinite(opacity) ? Math.Clamp(opacity, 0.2, 1) : 0.9;

    internal static MiniHudAppearance Evaluate(MiniHudMode mode, double opacity, bool relevant, bool hover)
    {
        opacity = ClampOpacity(opacity);
        return mode switch
        {
            MiniHudMode.Fixed => new(true, opacity, 1),
            MiniHudMode.WhenNeeded => new(relevant, opacity, 1),
            _ when relevant || hover => new(true, opacity, 1),
            _ => new(true, Math.Min(opacity, 0.28), 0.45)
        };
    }
}
