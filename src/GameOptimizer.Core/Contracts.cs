namespace GameOptimizer.Core;

/// <summary>A Windows power plan (scheme).</summary>
public sealed record PowerPlan(Guid Id, string Name);

public enum ServiceStopOutcome
{
    /// <summary>The service is now stopped and must be started again on restore.</summary>
    Stopped,

    /// <summary>The service was already stopped. Nothing to restore.</summary>
    AlreadyStopped,

    /// <summary>The service does not exist on this machine.</summary>
    NotFound,

    /// <summary>The service could not be stopped.</summary>
    Failed,
}

public sealed record ServiceStopResult(ServiceStopOutcome Outcome, string DisplayName, string? Message = null);

public enum ServiceStartOutcome
{
    Started,
    AlreadyRunning,
    NotFound,
    Failed,
}

public sealed record ServiceStartResult(ServiceStartOutcome Outcome, string? Message = null);

public sealed record ServiceInfo(string Name, string DisplayName);

/// <summary>A running process in the current Windows session.</summary>
public sealed record ProcessSnapshot(int Pid, string Name, double RamMb, double CpuPercent);

/// <summary>Result of closing one application (all running instances of one executable name).</summary>
public sealed record CloseResult(
    string ExeName,
    string DisplayName,
    int InstancesClosed,
    double RamMbFreed,
    bool Success,
    string? Message = null);

public sealed record MemoryCleanResult(long BeforeFreeMb, long AfterFreeMb, long FreedMb, int ProcessesTrimmed, long StandbyFreedMb = 0);

/// <summary>Reads and changes the active power plan.</summary>
public interface IPowerPlanService
{
    PowerPlan? GetActivePlan();

    /// <summary>Returns Ultimate Performance when present, otherwise High Performance, otherwise null.</summary>
    PowerPlan? FindBoostPlan();

    PowerPlan? FindPlan(Guid id);

    bool TrySetActive(Guid planId, out string? error);
}

/// <summary>Stops and restarts the non-critical services that Game Mode pauses.</summary>
public interface IServiceManager
{
    /// <summary>Service names Game Mode is allowed to pause (conservative, non-critical set).</summary>
    IReadOnlyList<string> TargetServiceNames { get; }

    /// <summary>Returns the target services that are currently running.</summary>
    IReadOnlyList<ServiceInfo> GetRunningTargets();

    ServiceStopResult Stop(string serviceName);

    ServiceStartResult Start(string serviceName);
}

/// <summary>Closes user-selected applications, gracefully first.</summary>
public interface IProcessCloser
{
    CloseResult Close(string exeName, IReadOnlyList<int> pids);
}

/// <summary>Trims working sets of background processes.</summary>
public interface IMemoryCleaner
{
    /// <summary>Counts processes that can be trimmed without changing anything.</summary>
    int CountTrimmable(Func<int, string, bool> shouldSkip);

    MemoryCleanResult Clean(Func<int, string, bool> shouldSkip);
}

/// <summary>Lists running user processes for Game Mode planning.</summary>
public interface IProcessCatalog
{
    IReadOnlyList<ProcessSnapshot> GetUserProcesses();
}

public sealed record ActivationResult(
    bool Started,
    bool PowerPlanSwitched,
    string? PowerPlanName,
    int ServicesPaused,
    int AppsClosed,
    double AppRamMbFreed,
    MemoryCleanResult RamTrim);

public sealed record RestoreResult(
    bool FullyRestored,
    int ServicesResumed,
    int ServicesFailed,
    bool PowerPlanRestored,
    int ItemsLeft);

public sealed record PreviewService(string Name, string DisplayName);

public sealed record PreviewApp(string ExeName, int Instances, double RamMb);

public sealed record PreviewPlan(
    string CurrentPowerPlanName,
    string? TargetPowerPlanName,
    bool PowerPlanWillSwitch,
    IReadOnlyList<PreviewService> ServicesToPause,
    IReadOnlyList<PreviewApp> AppsToClose,
    IReadOnlyList<string> ProtectedSkippedApps,
    int ProcessesToTrim);
