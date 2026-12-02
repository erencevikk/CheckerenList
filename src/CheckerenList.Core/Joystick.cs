using System.Globalization;

namespace CheckerenList.Core;

/// <summary>What one connected controller reports. <paramref name="Buttons"/> has one bit per held button.</summary>
public readonly record struct JoystickState(long Id, ushort Vendor, ushort Product, UInt128 Buttons);

/// <summary>
/// One controller button used for push-to-talk. The controller is remembered by its USB identity, not by the
/// order Windows lists it in, which changes when something is plugged in.
/// </summary>
public readonly record struct JoystickButton(ushort Vendor, ushort Product, int Button)
{
    public const int Count = 128;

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
        if (Button is < 1 or > Count) return false;
        foreach (var state in states)
            if (Matches(state) && (state.Buttons & ((UInt128)1 << (Button - 1))) != 0) return true;
        return false;
    }
}

/// <summary>
/// Waits for the button the pilot presses while assigning. Throttle quadrants and switch panels report some
/// buttons as held all the time, so only a button that goes from released to pressed counts.
/// </summary>
public sealed class JoystickCapture
{
    private Dictionary<(long Id, ushort Vendor, ushort Product), UInt128> before = [];

    public JoystickButton? Observe(IEnumerable<JoystickState> states)
    {
        JoystickButton? found = null;
        var current = new Dictionary<(long, ushort, ushort), UInt128>();
        foreach (var state in states)
        {
            var identity = (state.Id, state.Vendor, state.Product);
            // A newly seen or reconnected controller only establishes a baseline.
            if (before.TryGetValue(identity, out var old))
            {
                var pressed = state.Buttons & ~old;
                if (found is null && pressed != 0)
                    found = new(state.Vendor, state.Product, (int)UInt128.TrailingZeroCount(pressed) + 1);
            }
            current[identity] = state.Buttons;
        }
        before = current;
        return found;
    }
}
