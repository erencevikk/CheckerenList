using System.Globalization;

namespace CheckerenList.Core;

/// <summary>What one connected controller reports. <paramref name="Buttons"/> has one bit per held button.</summary>
public readonly record struct JoystickState(int Id, ushort Vendor, ushort Product, uint Buttons);

/// <summary>
/// One controller button used for push-to-talk. The controller is remembered by its USB identity, not by the
/// order Windows lists it in, which changes when something is plugged in.
/// </summary>
public readonly record struct JoystickButton(ushort Vendor, ushort Product, int Button)
{
    /// <summary>The Windows joystick interface reports the first 32 buttons of a controller.</summary>
    public const int Count = 32;

    public override string ToString() => FormattableString.Invariant($"JOY:{Vendor:X4}:{Product:X4}:{Button}");

    public static JoystickButton? Parse(string? text)
    {
        var parts = text?.Split(':');
        if (parts is not ["JOY", var vendor, var product, var button]) return null;
        if (!ushort.TryParse(vendor, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ||
            !ushort.TryParse(product, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var p) ||
            !int.TryParse(button, NumberStyles.None, CultureInfo.InvariantCulture, out var b) || b < 1 || b > Count) return null;
        return new(v, p, b);
    }

    public bool Matches(JoystickState state) => state.Vendor == Vendor && state.Product == Product;

    /// <summary>Held on any connected controller of this kind (two identical ones both count).</summary>
    public bool IsDown(IEnumerable<JoystickState> states)
    {
        foreach (var state in states)
            if (Matches(state) && (state.Buttons & (1u << (Button - 1))) != 0) return true;
        return false;
    }
}

/// <summary>
/// Waits for the button the pilot presses while assigning. Throttle quadrants and switch panels report some
/// buttons as held all the time, so only a button that goes from released to pressed counts.
/// </summary>
public sealed class JoystickCapture
{
    private readonly Dictionary<int, uint> before = [];

    public JoystickButton? Observe(IEnumerable<JoystickState> states)
    {
        JoystickButton? found = null;
        foreach (var state in states)
        {
            // A controller seen for the first time only sets the baseline.
            if (before.TryGetValue(state.Id, out uint old))
            {
                uint pressed = state.Buttons & ~old;
                for (int i = 0; found is null && i < JoystickButton.Count; i++)
                    if ((pressed & (1u << i)) != 0) found = new(state.Vendor, state.Product, i + 1);
            }
            before[state.Id] = state.Buttons;
        }
        return found;
    }
}
