using System.Diagnostics;

namespace GameOptimizer.Core;

/// <summary>Mouse acceleration values (thresholds and speed) used by Windows.</summary>
public sealed record MouseSettings(int Threshold1, int Threshold2, int Acceleration);

/// <summary>One registry value Game Mode changed, kept so Restore can put it back.</summary>
public sealed record RegistryChange(string KeyPath, string ValueName, bool HadValue, string? PreviousValue, string NewValue);

/// <summary>A background process paused by Game Mode (for example a cloud sync app).</summary>
public sealed record SuspendedProcess(int Pid, string Name);

/// <summary>CPU affinity of a background app changed while Game Mode is active, kept so Restore can put it back.</summary>
public sealed record AffinityChange(int Pid, string Name, long PreviousMask);

/// <summary>Result of an on-demand cache clean.</summary>
public sealed record CacheCleanResult(
    int FilesDeleted,
    long BytesFreed,
    int FilesSkipped,
    IReadOnlyList<string> Locations,
    string? Error)
{
    public double MegabytesFreed => BytesFreed / (1024.0 * 1024.0);
}

/// <summary>Result of checking which drive a game's executable is on.</summary>
public sealed record DriveCheck(string ExeName, string? ExePath, string Drive, string Kind, string Message);

/// <summary>Result of a short ping test.</summary>
public sealed record PingResult(string Host, int Sent, int Received, int MinMs, int AvgMs, int MaxMs, string? Error)
{
    public int LossPercent => Sent <= 0 ? 100 : (int)Math.Round((Sent - Received) * 100.0 / Sent);

    public static PingResult Failed(string host, string error) => new(host, 0, 0, 0, 0, 0, error);
}

/// <summary>Average FPS, 1% low FPS and frame time for one captured session.</summary>
public sealed record FpsSummary(
    int ProcessId,
    string ProcessName,
    int Frames,
    double Seconds,
    double AverageFps,
    double OnePercentLowFps,
    double AverageFrameMs,
    double WorstFrameMs);

/// <summary>One second of captured frames.</summary>
public sealed record FpsBucket(int Second, int Frames, double Fps, double AvgFrameMs, double MaxFrameMs);

/// <summary>Everything an FPS capture produced.</summary>
public sealed record FpsCaptureResult(FpsSummary Summary, IReadOnlyList<FpsBucket> Buckets);

/// <summary>One entry of the Windows page file configuration.</summary>
public sealed class PageFileEntry
{
    public string Drive { get; set; } = string.Empty;
    public int InitialMb { get; set; }
    public int MaxMb { get; set; }
    public bool SystemManaged => InitialMb == 0 && MaxMb == 0;

    public string Describe()
    {
        return SystemManaged
            ? $"{Drive}: system managed"
            : $"{Drive}: {InitialMb:N0} to {MaxMb:N0} MB";
    }
}

/// <summary>An app or registry entry that starts with Windows.</summary>
public sealed class StartupEntry
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;

    /// <summary>hkcu-run, hklm-run, startup-user or startup-common.</summary>
    public string Kind { get; set; } = string.Empty;
}

/// <summary>Optional performance steps Game Mode applies in addition to power, services, apps and RAM.</summary>
public sealed class BoostOptions
{
    public IReadOnlyList<string> HelperApps { get; init; } = Array.Empty<string>();
    public bool PauseCloudSync { get; init; }
    public IReadOnlyList<string> CloudSyncApps { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> LowerPriorityApps { get; init; } = Array.Empty<string>();
    public bool BoostGameProcess { get; init; }

    /// <summary>Use Above Normal priority for games instead of High. Realtime is never used.</summary>
    public bool UseAboveNormalForGames { get; init; }

    /// <summary>Limit the game process to this CPU mask. Zero means all cores.</summary>
    public long GameCoreMask { get; init; }

    /// <summary>Move low-priority background apps off CPU core 0 while Game Mode is active.</summary>
    public bool KeepBackgroundOffCoreZero { get; init; }

    public bool MouseTweaks { get; init; }
    public bool PauseDefenderScans { get; init; }
    public bool PauseTelemetryTasks { get; init; }
    public bool ApplyGameGraphics { get; init; }
    public bool NetworkPriority { get; init; }

    /// <summary>Every optional extra off. Used by callers that only want the basic Game Mode steps.</summary>
    public static BoostOptions Disabled => new();
}

/// <summary>Known cloud sync tools that can be paused while a game runs.</summary>
public static class CloudSyncCatalog
{
    public static readonly string[] Apps =
    {
        "onedrive.exe",
        "dropbox.exe",
        "googledrivefs.exe",
        "icloudservices.exe",
    };
}

/// <summary>Known background helpers (updaters and crash reporters) that the user can pick for closing.</summary>
public static class HelperCatalog
{
    public static readonly (string Exe, string Description)[] Items =
    {
        ("googleupdate.exe", "Google Update"),
        ("googlecrashhandler.exe", "Google Crash Handler"),
        ("googlecrashhandler64.exe", "Google Crash Handler (64-bit)"),
        ("microsoftedgeupdate.exe", "Microsoft Edge Update"),
        ("microsoftedgeupdatecore.exe", "Microsoft Edge Update (core)"),
        ("opera_autoupdate.exe", "Opera auto-updater"),
        ("adobeupdateservice.exe", "Adobe Update Service"),
    };

    public static readonly string[] Defaults = Items.Select(i => i.Exe).ToArray();

    public static bool IsKnown(string exeName)
    {
        var name = ProcessNameRules.Normalize(exeName);
        return name != null && Items.Any(i => string.Equals(i.Exe, name, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Frees cached Windows file data from RAM (the standby list). Needs administrator rights.</summary>
public interface IStandbyListCleaner
{
    bool TryClear(out long freedMb, out string? error);
}

/// <summary>Process priority, game boost, suspend/resume and executable path helpers.</summary>
public interface IProcessTweaker
{
    bool TrySetPriority(int pid, ProcessPriorityClass priority, out string? error);

    /// <summary>
    /// Raises a game process for play: High priority (or Above Normal when highPriority is false),
    /// raises threads to Above Normal on High, turns off power throttling and sets a CPU mask when it is above zero.
    /// </summary>
    bool TryBoostGame(int pid, bool highPriority, long affinityMask, out string? error);

    /// <summary>Reads the CPU affinity mask of one process.</summary>
    bool TryGetAffinity(int pid, out long mask, out string? error);

    /// <summary>Sets the CPU affinity mask of one process.</summary>
    bool TrySetAffinity(int pid, long mask, out string? error);

    bool TrySuspend(int pid, out string? error);

    bool TryResume(int pid, out string? error);

    string? TryGetExecutablePath(int pid);
}

/// <summary>Mouse acceleration, timer resolution and Defender scheduled scan tasks.</summary>
public interface ISystemTweaker
{
    IReadOnlyList<string> DefenderTaskNames { get; }

    /// <summary>Telemetry and tips tasks, each written as "TaskPath|TaskName".</summary>
    IReadOnlyList<string> TelemetryTaskNames { get; }

    bool TryDisableMouseAcceleration(out MouseSettings previous, out string? error);

    bool TryRestoreMouseAcceleration(MouseSettings previous, out string? error);

    bool TryRaiseTimerResolution(out string? error);

    bool TryRestoreTimerResolution(out string? error);

    /// <summary>Disables the Defender scheduled scan tasks that were not already disabled. Returns the task names that changed.</summary>
    bool TryDisableDefenderTasks(out IReadOnlyList<string> disabled, out string? error);

    bool TryEnableDefenderTask(string taskName, out string? error);

    /// <summary>Disables Windows tips and telemetry tasks that were not already disabled. Returns the task keys that changed.</summary>
    bool TryDisableTelemetryTasks(out IReadOnlyList<string> disabled, out string? error);

    bool TryEnableTelemetryTask(string taskKey, out string? error);
}

/// <summary>Per-game registry settings and the GPU hardware scheduling switch.</summary>
public interface IRegistryTweaker
{
    /// <summary>Works out which registry values must change for a game. Changes nothing.</summary>
    IReadOnlyList<RegistryChange> PlanGameGraphics(string exeFullPath, bool highPerformanceGpu, bool disableFullscreenOptimizations);

    bool TryApply(RegistryChange change, out string? error);

    bool TryRestore(RegistryChange change, out string? error);

    /// <summary>True when Hardware-Accelerated GPU Scheduling is on. Null when it cannot be read.</summary>
    bool? IsHardwareSchedulingOn();

    bool TrySetHardwareScheduling(bool on, out string? error);
}

/// <summary>Deletes stale GPU shader caches and old temporary files on demand. Never throws.</summary>
public interface ICacheCleaner
{
    CacheCleanResult Clean(bool includeTemp);
}

/// <summary>Marks a game's network traffic with high priority (DSCP 46) while Game Mode is active.</summary>
public interface IQosPolicyService
{
    bool TryAdd(string exeName, out string? error);

    bool TryRemove(string exeName, out string? error);
}

/// <summary>Reads and changes the Windows page file setting.</summary>
public interface IPageFileService
{
    IReadOnlyList<PageFileEntry> GetEntries();

    /// <summary>Raw registry text, one entry per line. Null when it cannot be read.</summary>
    string? ReadRaw();

    bool TryApplyRaw(string raw, out string? error);
}

public interface IPingService
{
    Task<PingResult> MeasureAsync(string host, int count, CancellationToken cancellationToken = default);
}

/// <summary>Tells whether a running game is installed on an SSD or a hard disk.</summary>
public interface IStorageAdvisor
{
    DriveCheck Check(string exeName);
}

/// <summary>Lists, turns off and turns back on apps that start with Windows.</summary>
public interface IStartupManager
{
    IReadOnlyList<StartupEntry> GetEnabled();

    IReadOnlyList<StartupEntry> GetDisabled();

    bool TryDisable(StartupEntry entry, out string? error);

    bool TryEnable(StartupEntry entry, out string? error);
}

/// <summary>Records frame presents of running games (average FPS, 1% low FPS and frame time).</summary>
public interface IFpsCapture : IDisposable
{
    bool TryStart(IReadOnlyDictionary<int, string> targets, out string? error);

    FpsCaptureResult? Stop();
}
