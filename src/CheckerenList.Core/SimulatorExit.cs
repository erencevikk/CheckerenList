using System.Diagnostics;

namespace CheckerenList.Core;

/// <summary>Which simulator, if any, the live telemetry link belongs to.</summary>
public enum SimLink { Down, Msfs, Other }

/// <summary>
/// Decides when a copy that the simulator started (EXE.xml, --msfs) should close itself:
/// once FlightSimulator or FlightSimulator2024 has been seen and then absent for 10 seconds.
/// The process list is read every 5 seconds whatever the link says (a crashed simulator can leave the
/// link "connected"). An unreadable process list is unknown and neither starts nor continues the count;
/// after PC sleep/resume the count starts anew. A link to X-Plane blocks the exit only while X-Plane
/// really sends data or its process exists. Work in progress and a foreground window delay the exit.
/// </summary>
public sealed class SimulatorExitGate
{
    public static readonly string[] ProcessNames = ["FlightSimulator", "FlightSimulator2024"];
    public static readonly string[] OtherProcessNames = ["X-Plane"];
    public static readonly TimeSpan MissingFor = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan ResumeGap = TimeSpan.FromSeconds(2);

    private readonly Func<IReadOnlyCollection<string>?> runningProcesses;
    private readonly TimeSpan missingFor;
    private readonly TimeSpan checkEvery;
    private readonly TimeSpan resumeGap;
    private bool seen;
    private DateTimeOffset lastSeen;
    private DateTimeOffset nextCheck = DateTimeOffset.MinValue;
    private DateTimeOffset? lastObserve;
    private bool otherProcessRunning;

    public SimulatorExitGate(Func<IReadOnlyCollection<string>?> runningProcesses, TimeSpan? missingFor = null,
        TimeSpan? checkEvery = null, TimeSpan? resumeGap = null)
    {
        this.runningProcesses = runningProcesses;
        this.missingFor = missingFor ?? MissingFor;
        this.checkEvery = checkEvery ?? CheckEvery;
        this.resumeGap = resumeGap ?? ResumeGap;
    }

    /// <summary>The simulator has been gone long enough; only work in progress or a foreground window may still delay it.</summary>
    public bool ExitRequested { get; private set; }
    /// <summary>Process-list checks actually performed (for tests and logs).</summary>
    public int ProcessChecks { get; private set; }
    public bool SeenSimulator => seen;

    public static SimLink LinkOf(Snapshot snapshot) =>
        !snapshot.Connected ? SimLink.Down
        : snapshot.Sim is SimKind.Msfs2020 or SimKind.Msfs2024 ? SimLink.Msfs
        : SimLink.Other;

    /// <summary>True when the snapshot is fresh enough to prove the linked simulator is really sending data.</summary>
    public static bool LinkSendingData(Snapshot snapshot, DateTimeOffset now) =>
        snapshot.Connected && snapshot.Time <= now + TimeSpan.FromSeconds(1) && now - snapshot.Time <= Snapshot.MaxAge;

    /// <summary>The real process list; null when it cannot be read (unknown).</summary>
    public static IReadOnlyCollection<string>? RunningProcesses() => RunningProcesses(name =>
    {
        var processes = Process.GetProcessesByName(name);
        int count = processes.Length;
        foreach (var process in processes) process.Dispose();
        return count > 0;
    });

    internal static IReadOnlyCollection<string>? RunningProcesses(Func<string, bool> exists)
    {
        var running = new List<string>();
        foreach (string name in ProcessNames.Concat(OtherProcessNames))
        {
            try
            {
                if (exists(name)) running.Add(name);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or NotSupportedException)
            {
                return null;
            }
        }
        return running;
    }

    public static bool HasSimulatorProcess(IEnumerable<string>? processNames) =>
        Matches(processNames, ProcessNames);

    public static bool HasOtherSimulatorProcess(IEnumerable<string>? processNames) =>
        Matches(processNames, OtherProcessNames);

    private static bool Matches(IEnumerable<string>? processNames, string[] wanted) =>
        processNames is not null && processNames.Any(name =>
            wanted.Contains(Path.GetFileNameWithoutExtension(name.Trim()), StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Called on every UI tick. Returns true only when the program should now take its normal exit path.
    /// </summary>
    public bool Observe(DateTimeOffset now, bool startedBySimulator, bool enabled, SimLink link,
        bool otherLinkSendingData, bool workInProgress, bool foregroundWindowOpen)
    {
        if (!startedBySimulator || !enabled)
        {
            seen = false;
            ExitRequested = false;
            nextCheck = DateTimeOffset.MinValue;
            otherProcessRunning = false;
            lastObserve = now;
            return false;
        }
        // After a sleep/resume the timer did not tick; the sleeping time is not absence.
        if (lastObserve is { } previous && now - previous > resumeGap)
        {
            ExitRequested = false;
            if (seen) lastSeen = now;
            nextCheck = now;
        }
        lastObserve = now;

        // A live MSFS link proves the simulator existed once, but the process list is still read
        // because a crashed simulator can leave the link "connected".
        if (link == SimLink.Msfs && !seen)
        {
            seen = true;
            lastSeen = now;
        }

        if (now >= nextCheck)
        {
            nextCheck = now + checkEvery;
            ProcessChecks++;
            if (runningProcesses() is { } running)
            {
                if (HasSimulatorProcess(running))
                {
                    seen = true;
                    lastSeen = now;
                    ExitRequested = false;
                }
                else if (seen && now - lastSeen >= missingFor)
                {
                    ExitRequested = true;
                }
                otherProcessRunning = HasOtherSimulatorProcess(running);
            }
            else
            {
                // Unknown process list: neither starts nor continues the 10 s count.
                otherProcessRunning = false;
                if (seen) lastSeen = now;
                ExitRequested = false;
            }
        }

        // A link to X-Plane blocks closing only while it really sends data or its process exists.
        if (link == SimLink.Other && (otherLinkSendingData || otherProcessRunning)) return false;
        if (!ExitRequested || workInProgress || foregroundWindowOpen) return false;
        return true;
    }
}
