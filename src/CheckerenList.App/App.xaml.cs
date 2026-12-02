using System.IO;
using System.Threading;
using System.Windows;

namespace CheckerenList.App;

public partial class App : Application
{
    private Mutex? single;
    private EventWaitHandle? showRequest;
    private const string ShowEventName = @"Local\CheckerenList.Desktop.Show";

    internal static bool ParseStartupValue(string value, bool isolated)
    {
        if (isolated) throw new ArgumentException("--msfs-startup cannot be used with --data-dir");
        if (value.Equals("on", StringComparison.OrdinalIgnoreCase)) return true;
        if (value.Equals("off", StringComparison.OrdinalIgnoreCase)) return false;
        throw new ArgumentException("--msfs-startup expects on or off");
    }

    private static bool AskRunningCopyToShow()
    {
        if (!EventWaitHandle.TryOpenExisting(ShowEventName, out var running)) return false;
        using (running) return running.Set();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string? Argument(string name)
        {
            int at = Array.IndexOf(e.Args, name);
            return at >= 0 && at + 1 < e.Args.Length ? e.Args[at + 1] : null;
        }
        // "--msfs-startup on|off": set or remove the MSFS auto start without opening the window.
        bool isolated = e.Args.Contains("--data-dir");
        if (Argument("--data-dir") is { } dataDir) AppPaths.Data = Path.GetFullPath(dataDir);
        if (e.Args.Contains("--msfs-startup"))
        {
            string startup = Argument("--msfs-startup") ?? "";
            bool enable;
            try { enable = ParseStartupValue(startup, isolated); }
            catch (ArgumentException ex)
            {
                if (!isolated || Argument("--data-dir") is not null) Log.Write(ex.Message);
                Shutdown(2);
                return;
            }
            var result = CheckerenList.Core.MsfsStartup.ApplyFiles(CheckerenList.Core.MsfsStartup.DiscoverFiles(), LaunchControl.Executable, enable);
            Log.Write($"msfs startup {startup}: updated {string.Join(" | ", result.Updated)}; skipped {result.Skipped.Count}; errors {string.Join(" | ", result.Errors)}");
            Shutdown(result.Errors.Count == 0 && result.Updated.Count > 0 ? 0 : 1);
            return;
        }
        bool fromMsfs = e.Args.Contains(CheckerenList.Core.MsfsStartup.LaunchArgument);
        if (isolated && Argument("--data-dir") is null) { Shutdown(2); return; }
        if (!isolated)
        {
            if (LaunchControl.HandOffToNewer(e.Args)) { Shutdown(); return; }
            single = new Mutex(true, @"Local\CheckerenList.Desktop.v1", out bool created);
            if (!created)
            {
                // Opening it again brings the running copy back from the tray. MSFS starting it a second time
                // must not put anything over the simulator.
                if (!fromMsfs && !AskRunningCopyToShow())
                    MessageBox.Show("CheckerenList zaten çalışıyor. / CheckerenList is already running.", "CheckerenList");
                Shutdown();
                return;
            }
            LaunchControl.Register();
        }
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Write("ui", args.Exception);
            MessageBox.Show("CheckerenList: " + args.Exception.Message + "\n" + AppPaths.Log, "CheckerenList");
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Write("unhandled " + args.ExceptionObject);

        var window = new MainWindow(new StartOptions(
            Argument("--replay"),
            Argument("--screenshot"),
            double.TryParse(Argument("--after"), System.Globalization.CultureInfo.InvariantCulture, out double after) ? after : 12,
            Argument("--tab"),
            e.Args.Contains("--muted"),
            e.Args.Contains("--auto-accept"),
            fromMsfs,
            !isolated || e.Args.Contains("--card"),
            !isolated || e.Args.Contains("--check-updates"),
            e.Args.Contains("--card-phrases"),
            isolated));
        MainWindow = window;
        if (!isolated)
        {
            showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            ThreadPool.RegisterWaitForSingleObject(showRequest, (_, _) => Dispatcher.BeginInvoke(window.ShowFromTray), null, Timeout.Infinite, false);
        }
        // Closing the last window ends the program; hiding it in the tray does not.
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        SessionEnding += (_, _) => window.Quit();
        if (fromMsfs)
        {
            window.ShowActivated = false;
            window.WindowState = WindowState.Minimized;
        }
        window.Show();
    }
}

/// <summary>Command line used for example runs and for checking the screen without a simulator.</summary>
public sealed record StartOptions(string? Replay, string? Screenshot, double AfterSeconds, string? Tab, bool Muted, bool AutoAccept,
    bool FromMsfs, bool Card, bool CheckUpdates, bool CardPhrases = false, bool Isolated = false);
