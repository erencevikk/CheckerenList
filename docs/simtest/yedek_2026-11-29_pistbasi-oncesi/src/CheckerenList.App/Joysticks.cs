using System.Runtime.InteropServices;
using CheckerenList.Core;
using Microsoft.Win32;

namespace CheckerenList.App;

/// <summary>
/// Reads controller buttons through the Windows joystick interface (winmm). It only asks for the current state:
/// nothing is acquired or hooked, nothing is sent to any program, and it works while the simulator has focus.
/// The simulator and other programs keep seeing the same button.
/// </summary>
public sealed class Joysticks
{
    private readonly object sync = new();
    private List<(int Id, ushort Vendor, ushort Product)> connected = [];
    private long nextScan;

    /// <summary>Looking for controllers is slow for empty slots, so the list is only refreshed now and then.</summary>
    private void Scan()
    {
        var found = new List<(int, ushort, ushort)>();
        int slots = (int)joyGetNumDevs();
        for (int id = 0; id < slots; id++)
        {
            if (!TryButtons(id, out _)) continue;
            var caps = new Caps();
            if (joyGetDevCaps((nuint)id, ref caps, (uint)Marshal.SizeOf<Caps>()) == 0) found.Add((id, caps.Mid, caps.Pid));
        }
        connected = found;
    }

    private static bool TryButtons(int id, out uint buttons)
    {
        var info = new Info { Size = (uint)Marshal.SizeOf<Info>(), Flags = ReturnButtons };
        bool ok = joyGetPosEx((uint)id, ref info) == 0;
        buttons = ok ? info.Buttons : 0;
        return ok;
    }

    private List<JoystickState> ReadConnected(Func<(int Id, ushort Vendor, ushort Product), bool> wanted)
    {
        var states = new List<JoystickState>();
        foreach (var device in connected.Where(wanted))
            if (TryButtons(device.Id, out uint buttons)) states.Add(new(device.Id, device.Vendor, device.Product, buttons));
            else nextScan = Math.Min(nextScan, Environment.TickCount64 + 1000); // unplugged
        return states;
    }

    /// <summary>Every connected controller; used while assigning.</summary>
    public List<JoystickState> ReadAll()
    {
        lock (sync)
        {
            Refresh(2000);
            return ReadConnected(_ => true);
        }
    }

    public bool IsDown(JoystickButton button)
    {
        lock (sync)
        {
            bool known = connected.Any(d => d.Vendor == button.Vendor && d.Product == button.Product);
            Refresh(known ? 30000 : 4000);
            return button.IsDown(ReadConnected(d => d.Vendor == button.Vendor && d.Product == button.Product));
        }
    }

    private void Refresh(int everyMilliseconds)
    {
        long now = Environment.TickCount64;
        if (now < nextScan) return;
        Scan();
        nextScan = now + everyMilliseconds;
    }

    /// <summary>The name Windows shows for the controller, or its USB identity.</summary>
    public static string Name(ushort vendor, ushort product)
    {
        string key = $@"System\CurrentControlSet\Control\MediaProperties\PrivateProperties\Joystick\OEM\VID_{vendor:X4}&PID_{product:X4}";
        try
        {
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using var entry = root.OpenSubKey(key);
                if (entry?.GetValue("OEMName") is string { Length: > 0 } name) return name;
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { }
        return $"{vendor:X4}:{product:X4}";
    }

    private const uint ReturnButtons = 0x00000080;

    [StructLayout(LayoutKind.Sequential)]
    private struct Info
    {
        public uint Size, Flags, X, Y, Z, R, U, V, Buttons, ButtonNumber, Pov, Reserved1, Reserved2;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Caps
    {
        public ushort Mid, Pid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string ProductName;
        public uint XMin, XMax, YMin, YMax, ZMin, ZMax, ButtonCount, PeriodMin, PeriodMax,
            RMin, RMax, UMin, UMax, VMin, VMax, Capabilities, MaxAxes, Axes, MaxButtons;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string RegistryKey;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string OemDriver;
    }

    [DllImport("winmm.dll")] private static extern uint joyGetNumDevs();
    [DllImport("winmm.dll")] private static extern uint joyGetPosEx(uint id, ref Info info);
    [DllImport("winmm.dll", EntryPoint = "joyGetDevCapsW", CharSet = CharSet.Unicode)]
    private static extern uint joyGetDevCaps(nuint id, ref Caps caps, uint size);
}
