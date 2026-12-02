using System.Drawing;
using System.Runtime.InteropServices;
using Screen = System.Windows.Forms.Screen;

namespace CheckerenList.App;

internal sealed record NoticeDisplay(string DeviceName, string MonitorId, bool Primary, Rectangle Bounds, Rectangle WorkingArea)
{
    public string Key => MonitorId.Length == 0 ? DeviceName : MonitorId;

    public static NoticeDisplay[] Connected() => Screen.AllScreens.Select(screen => new NoticeDisplay(
        screen.DeviceName, MonitorInterface(screen.DeviceName), screen.Primary, screen.Bounds, screen.WorkingArea)).ToArray();

    public static NoticeDisplay? Find(string key, IReadOnlyList<NoticeDisplay> displays) =>
        key.Length == 0 ? null : displays.FirstOrDefault(d =>
            string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(d.DeviceName, key, StringComparison.OrdinalIgnoreCase));

    public static NoticeDisplay? Resolve(string key, IReadOnlyList<NoticeDisplay> displays) =>
        Find(key, displays) ?? displays.FirstOrDefault(d => d.Primary) ?? displays.FirstOrDefault();

    public static NoticeDisplay? ForWindow(nint handle) =>
        Find(Screen.FromHandle(handle).DeviceName, Connected());

    public static Rectangle? WindowBounds(nint handle) =>
        handle != 0 && GetWindowRect(handle, out var rect)
            ? Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom) : null;

    public static void SetWindowLocation(nint handle, int x, int y)
    {
        const uint NoSize = 0x0001, NoZOrder = 0x0004, NoActivate = 0x0010;
        SetWindowPos(handle, 0, x, y, 0, 0, NoSize | NoZOrder | NoActivate);
    }

    private static string MonitorInterface(string displayName)
    {
        DisplayDevice device = new() { Size = Marshal.SizeOf<DisplayDevice>() };
        const uint GetDeviceInterfaceName = 1;
        return EnumDisplayDevices(displayName, 0, ref device, GetDeviceInterfaceName) &&
            device.DeviceId is { Length: > 0 } id ? id : "";
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string adapter, uint index, ref DisplayDevice device, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out WindowRect rect);

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
}
