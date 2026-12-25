using System.Runtime.InteropServices;
using CheckerenList.Core;

namespace CheckerenList.App;

public partial class MainWindow
{
    private SimulatorExitGate? simulatorExit;
    private bool silentClose;

    private bool TickSimulatorExit(DateTimeOffset now)
    {
        if (simulatorExit is null || closed) return false;
        if (!simulatorExit.Observe(now, options.FromMsfs, Settings.CloseWithSimulator, SimulatorExitGate.LinkOf(latest),
                SimulatorExitGate.LinkSendingData(latest, now), WorkInProgress, ForegroundWindowOpen()))
            return false;
        Log.Flight("--- simulator closed: exiting");
        silentClose = true;
        Quit();
        return true;
    }

    /// <summary>Speech being said and the flight log/journal write still running finish before the exit.</summary>
    private bool WorkInProgress => speech.Busy || journalWriteTask is { IsCompleted: false };

    /// <summary>A visible, non-minimised window of this program is in the foreground.</summary>
    private static bool ForegroundWindowOpen()
    {
        nint foreground = GetForegroundWindow();
        if (foreground == 0) return false;
        _ = GetWindowThreadProcessId(foreground, out uint processId);
        return processId == (uint)Environment.ProcessId && IsWindowVisible(foreground) && !IsIconic(foreground);
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
}
