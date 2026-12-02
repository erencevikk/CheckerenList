using System.Runtime.InteropServices;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>Passive snapshots of Windows.Gaming.Input.RawGameController through the WinRT ABI.</summary>
internal static unsafe class RawControllers
{
    private const string ClassName = "Windows.Gaming.Input.RawGameController";
    private static readonly Guid StaticsId = new("eb8d0792-e95a-4b19-afc7-0a59f8bf759e");

    internal static List<JoystickState> Read()
    {
        List<JoystickState> states = [];
        int init = RoInitialize(0);
        if (init < 0 && init != unchecked((int)0x80010106)) return states; // an existing MTA can also call WGI
        nint name = 0, factory = 0, vector = 0;
        try
        {
            if (WindowsCreateString(ClassName, ClassName.Length, out name) < 0 ||
                RoGetActivationFactory(name, StaticsId, out factory) < 0 ||
                !ReadProperty(factory, 10, out vector) ||
                !ReadProperty(vector, 7, out uint count)) return states;

            // IVectorView.GetAt, following the six IInspectable slots.
            var getAt = (delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Slot(vector, 6);
            for (uint index = 0; index < count; index++)
            {
                nint controller = 0;
                if (getAt(vector, index, &controller) < 0 || controller == 0) continue;
                try
                {
                    if (ReadController(controller) is { } state) states.Add(state);
                }
                finally { Marshal.Release(controller); }
            }
        }
        finally
        {
            if (vector != 0) Marshal.Release(vector);
            if (factory != 0) Marshal.Release(factory);
            if (name != 0) WindowsDeleteString(name);
            if (init >= 0) RoUninitialize();
        }
        return states;
    }

    private static JoystickState? ReadController(nint controller)
    {
        // IRawGameController property and method order from the Windows metadata.
        if (!ReadProperty(controller, 6, out int axes) || !ReadProperty(controller, 7, out int count) ||
            !ReadProperty(controller, 9, out ushort product) || !ReadProperty(controller, 10, out ushort vendor) ||
            !ReadProperty(controller, 11, out int switches) || count is <= 0 or > 4096 ||
            axes is < 0 or > 4096 || switches is < 0 or > 4096) return null;
        Span<byte> buttons = stackalloc byte[count];
        Span<int> switchState = stackalloc int[switches];
        Span<double> axisState = stackalloc double[axes];
        var read = (delegate* unmanaged[Stdcall]<nint, uint, byte*, uint, int*, uint, double*, ulong*, int>)Slot(controller, 13);
        ulong timestamp;
        fixed (byte* b = buttons)
        fixed (int* s = switchState)
        fixed (double* a = axisState)
            if (read(controller, (uint)count, b, (uint)switches, s, (uint)axes, a, &timestamp) < 0) return null;
        UInt128 held = 0;
        for (int i = 0; i < Math.Min(count, JoystickButton.Count); i++)
            if (buttons[i] != 0) held |= (UInt128)1 << i;
        return new(-controller.ToInt64(), vendor, product, held);
    }

    private static nint Slot(nint instance, int index) => (*(nint**)instance)[index];

    private static bool ReadProperty<T>(nint instance, int index, out T value) where T : unmanaged
    {
        T result = default;
        if (instance == 0)
        {
            value = default;
            return false;
        }
        var read = (delegate* unmanaged[Stdcall]<nint, T*, int>)Slot(instance, index);
        bool ok = read(instance, &result) >= 0;
        value = result;
        return ok;
    }

    [DllImport("combase.dll")] private static extern int RoInitialize(uint mode);
    [DllImport("combase.dll")] private static extern void RoUninitialize();
    [DllImport("combase.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int WindowsCreateString(string source, int length, out nint value);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(nint value);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(nint classId, in Guid iid, out nint factory);
}
