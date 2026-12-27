namespace GameOptimizer.Core;

/// <summary>
/// Orchestrates Game Mode. Every step is wrapped so one failure (for example "access denied")
/// never stops the rest. All changes that need reverting are written to state.json before they are made.
/// </summary>
public sealed class GameOptimizerEngine
{
    private readonly IPowerPlanService _power;
    private readonly IServiceManager _services;
    private readonly IProcessCloser _closer;
    private readonly IMemoryCleaner _memory;
    private readonly IProcessCatalog _catalog;
    private readonly StateStore _stateStore;
    private readonly object _gate = new();
    private StateBackup _state;

    /// <summary>Raised for every engine action. May be raised from a background thread.</summary>
    public event Action<LogEntry>? Log;

    public GameOptimizerEngine(
        IPowerPlanService power,
        IServiceManager services,
        IProcessCloser closer,
        IMemoryCleaner memory,
        IProcessCatalog catalog,
        StateStore stateStore,
        StateBackup initialState)
    {
        _power = power;
        _services = services;
        _closer = closer;
        _memory = memory;
        _catalog = catalog;
        _stateStore = stateStore;
        _state = initialState.Clone();
    }

    public StateBackup GetState()
    {
        lock (_gate)
        {
            return _state.Clone();
        }
    }

    public bool IsActive
    {
        get
        {
            lock (_gate)
            {
                return _state.IsActive;
            }
        }
    }

    public bool HasPendingRestore
    {
        get
        {
            lock (_gate)
            {
                return _state.HasPendingRestore;
            }
        }
    }

    /// <summary>Reads the active power plan for the stats header. Returns null when unavailable.</summary>
    public PowerPlan? GetActivePowerPlan()
    {
        try
        {
            return _power.GetActivePlan();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Builds a dry-run preview. Changes nothing.</summary>
    public PreviewPlan BuildPreview(
        IReadOnlyList<string> closeApps,
        IReadOnlyCollection<string> userWhitelist,
        IReadOnlyCollection<string> monitoredGames)
    {
        var currentName = "Unknown";
        string? targetName = null;
        var willSwitch = false;
        try
        {
            var current = _power.GetActivePlan();
            if (current != null)
            {
                currentName = current.Name;
            }

            var target = _power.FindBoostPlan();
            if (target != null)
            {
                targetName = target.Name;
                willSwitch = current == null || current.Id != target.Id;
            }
        }
        catch
        {
            // Preview shows "Unknown" instead of failing.
        }

        var services = new List<PreviewService>();
        try
        {
            foreach (var service in _services.GetRunningTargets())
            {
                services.Add(new PreviewService(service.Name, service.DisplayName));
            }
        }
        catch
        {
            // Nothing listed when services cannot be queried.
        }

        var protection = WhitelistPolicy.CreateContext(userWhitelist, monitoredGames);
        var apps = new List<PreviewApp>();
        var skipped = new List<string>();
        List<ProcessSnapshot> running;
        try
        {
            running = _catalog.GetUserProcesses().ToList();
        }
        catch
        {
            running = new List<ProcessSnapshot>();
        }

        foreach (var name in SettingsStore.NormalizeList(closeApps))
        {
            var matches = running.Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (protection.IsProtected(name))
            {
                if (matches.Count > 0)
                {
                    skipped.Add(name);
                }

                continue;
            }

            if (matches.Count > 0)
            {
                apps.Add(new PreviewApp(name, matches.Count, matches.Sum(p => p.RamMb)));
            }
        }

        var trimCount = 0;
        try
        {
            trimCount = _memory.CountTrimmable(BuildTrimSkip(protection));
        }
        catch
        {
            // Preview reports zero when counting is not possible.
        }

        return new PreviewPlan(currentName, targetName, willSwitch, services, apps, skipped, trimCount);
    }

    /// <summary>
    /// Applies Game Mode: power plan, pauses non-critical services, closes selected apps, trims RAM.
    /// </summary>
    public ActivationResult Activate(
        IReadOnlyList<string> closeApps,
        IReadOnlyCollection<string> userWhitelist,
        IReadOnlyCollection<string> monitoredGames,
        bool autoStarted = false,
        string? autoStartedBy = null)
    {
        if (HasPendingRestore)
        {
            LogInfo("Finishing an earlier restore before starting Game Mode.");
            var unfinished = RestoreCore(emergency: false);
            if (!unfinished.FullyRestored)
            {
                // Never cover up an unfinished restore: the old backup stays active for another retry.
                LogError("Game Mode was not started because the earlier restore could not finish. Fix the items above, then use Restore again.");
                return new ActivationResult(false, false, null, 0, 0, 0, new MemoryCleanResult(0, 0, 0, 0));
            }
        }

        // Record that Game Mode is active before any change is made.
        Update(s =>
        {
            s.IsActive = true;
            s.AutoStarted = autoStarted;
            s.AutoStartedBy = autoStartedBy;
            s.ActivatedAt = DateTimeOffset.Now;
            s.PausedServices.Clear();
            s.PreviousPowerPlanGuid = null;
            s.PreviousPowerPlanName = null;
            s.AppliedPowerPlanGuid = null;
            s.AppliedPowerPlanName = null;
        });

        var (planSwitched, planName) = ApplyPowerPlan();
        var servicesPaused = PauseServices();
        var (appsClosed, appRamFreed) = CloseSelectedApps(closeApps, userWhitelist, monitoredGames);

        var trim = new MemoryCleanResult(0, 0, 0, 0);
        try
        {
            var protection = WhitelistPolicy.CreateContext(userWhitelist, monitoredGames);
            trim = _memory.Clean(BuildTrimSkip(protection));
            LogInfo($"Trimmed working sets of {trim.ProcessesTrimmed} background processes. Free RAM: {trim.BeforeFreeMb:N0} MB \u2192 {trim.AfterFreeMb:N0} MB.");
        }
        catch (Exception ex)
        {
            LogWarning($"RAM trim failed: {ex.Message}");
        }

        LogSuccess(autoStarted && !string.IsNullOrEmpty(autoStartedBy)
            ? $"Game Mode enabled automatically because {autoStartedBy} started."
            : "Game Mode enabled.");

        return new ActivationResult(true, planSwitched, planName, servicesPaused, appsClosed, appRamFreed, trim);
    }

    /// <summary>Reverts everything that can be reverted: restarts paused services and restores the previous power plan.</summary>
    public RestoreResult Restore(bool emergency = false)
    {
        return RestoreCore(emergency);
    }

    /// <summary>Trims working sets of background processes and reports free RAM before and after.</summary>
    public MemoryCleanResult CleanMemory(IReadOnlyCollection<string> userWhitelist, IReadOnlyCollection<string> monitoredGames)
    {
        try
        {
            var protection = WhitelistPolicy.CreateContext(userWhitelist, monitoredGames);
            var result = _memory.Clean(BuildTrimSkip(protection));
            var sign = result.FreedMb >= 0 ? "+" : string.Empty;
            LogSuccess($"RAM cleaned: {result.BeforeFreeMb:N0} MB \u2192 {result.AfterFreeMb:N0} MB free ({sign}{result.FreedMb:N0} MB, {result.ProcessesTrimmed} processes trimmed).");
            return result;
        }
        catch (Exception ex)
        {
            LogError($"RAM clean failed: {ex.Message}");
            return new MemoryCleanResult(0, 0, 0, 0);
        }
    }

    private (bool Switched, string? PlanName) ApplyPowerPlan()
    {
        try
        {
            var current = _power.GetActivePlan();
            if (current == null)
            {
                LogWarning("Could not read the active power plan. The power plan was not changed.");
                return (false, null);
            }

            var target = _power.FindBoostPlan();
            if (target == null)
            {
                LogWarning($"No High Performance or Ultimate Performance plan is available. Keeping {current.Name}.");
                return (false, current.Name);
            }

            if (target.Id == current.Id)
            {
                LogInfo($"Power plan is already set to {target.Name}.");
                return (false, target.Name);
            }

            // Save the previous plan before switching so a crash can still restore it.
            Update(s =>
            {
                s.PreviousPowerPlanGuid = current.Id;
                s.PreviousPowerPlanName = current.Name;
                s.AppliedPowerPlanGuid = target.Id;
                s.AppliedPowerPlanName = target.Name;
            });

            if (_power.TrySetActive(target.Id, out var error))
            {
                LogSuccess($"Power plan: {current.Name} \u2192 {target.Name}.");
                return (true, target.Name);
            }

            Update(s =>
            {
                s.PreviousPowerPlanGuid = null;
                s.PreviousPowerPlanName = null;
                s.AppliedPowerPlanGuid = null;
                s.AppliedPowerPlanName = null;
            });
            LogWarning($"Could not switch the power plan to {target.Name}: {error ?? "unknown error"}. Keeping {current.Name}.");
            return (false, current.Name);
        }
        catch (Exception ex)
        {
            LogWarning($"Power plan step failed: {ex.Message}");
            return (false, null);
        }
    }

    private int PauseServices()
    {
        var paused = 0;
        foreach (var name in _services.TargetServiceNames)
        {
            try
            {
                // Record intent first. A service that is not actually stopped is removed below.
                Update(s =>
                {
                    if (!s.PausedServices.Contains(name, StringComparer.OrdinalIgnoreCase))
                    {
                        s.PausedServices.Add(name);
                    }
                });

                var result = _services.Stop(name);
                if (result.Outcome == ServiceStopOutcome.Stopped)
                {
                    paused++;
                    LogSuccess($"Paused service: {result.DisplayName} ({name}).");
                    continue;
                }

                RemovePausedService(name);
                if (result.Outcome == ServiceStopOutcome.Failed)
                {
                    LogWarning($"Could not pause service {name}: {result.Message ?? "access denied or not stoppable"}.");
                }
            }
            catch (Exception ex)
            {
                RemovePausedService(name);
                LogWarning($"Could not pause service {name}: {ex.Message}");
            }
        }

        return paused;
    }

    private (int AppsClosed, double RamFreedMb) CloseSelectedApps(
        IReadOnlyList<string> closeApps,
        IReadOnlyCollection<string> userWhitelist,
        IReadOnlyCollection<string> monitoredGames)
    {
        var protection = WhitelistPolicy.CreateContext(userWhitelist, monitoredGames);
        List<ProcessSnapshot> running;
        try
        {
            running = _catalog.GetUserProcesses().ToList();
        }
        catch (Exception ex)
        {
            LogWarning($"Could not list running processes: {ex.Message}");
            return (0, 0);
        }

        var appsClosed = 0;
        double ramFreed = 0;
        foreach (var name in SettingsStore.NormalizeList(closeApps))
        {
            if (protection.IsProtected(name))
            {
                LogInfo($"{name} is protected and was not closed.");
                continue;
            }

            var matches = running
                .Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Pid)
                .ToList();
            if (matches.Count == 0)
            {
                continue;
            }

            try
            {
                var result = _closer.Close(name, matches);
                if (result.InstancesClosed > 0)
                {
                    appsClosed += result.InstancesClosed;
                    ramFreed += result.RamMbFreed;
                    LogSuccess($"Closed {result.DisplayName} ({result.RamMbFreed:N0} MB freed).");
                }

                if (!result.Success)
                {
                    LogWarning($"Could not close {result.DisplayName}: {result.Message ?? "access denied"}.");
                }
                else if (result.InstancesClosed == 0)
                {
                    LogInfo($"{result.DisplayName} had already closed.");
                }
            }
            catch (Exception ex)
            {
                LogWarning($"Could not close {name}: {ex.Message}");
            }
        }

        return (appsClosed, ramFreed);
    }

    private RestoreResult RestoreCore(bool emergency)
    {
        var state = GetState();
        if (!state.HasPendingRestore)
        {
            LogInfo("Nothing to restore. Windows is already in its previous state.");
            return new RestoreResult(true, 0, 0, true, 0);
        }

        var resumed = 0;
        var failedServices = 0;
        foreach (var name in state.PausedServices.ToList())
        {
            try
            {
                var result = _services.Start(name);
                switch (result.Outcome)
                {
                    case ServiceStartOutcome.Started:
                        RemovePausedService(name);
                        resumed++;
                        LogSuccess($"Resumed service: {name}.");
                        break;
                    case ServiceStartOutcome.AlreadyRunning:
                        RemovePausedService(name);
                        LogInfo($"Service {name} was already running.");
                        break;
                    case ServiceStartOutcome.NotFound:
                        RemovePausedService(name);
                        LogWarning($"Service {name} no longer exists. Nothing to resume.");
                        break;
                    default:
                        failedServices++;
                        LogError($"Could not resume service {name}: {result.Message ?? "unknown error"}.");
                        break;
                }
            }
            catch (Exception ex)
            {
                failedServices++;
                LogError($"Could not resume service {name}: {ex.Message}");
            }
        }

        var planRestored = true;
        if (state.PreviousPowerPlanGuid is Guid previousId)
        {
            planRestored = false;
            try
            {
                var previous = _power.FindPlan(previousId);
                if (previous == null)
                {
                    ClearSavedPowerPlan();
                    planRestored = true;
                    LogWarning($"Previous power plan '{state.PreviousPowerPlanName ?? previousId.ToString()}' is no longer available. The current plan was kept.");
                }
                else if (_power.TrySetActive(previousId, out var error))
                {
                    ClearSavedPowerPlan();
                    planRestored = true;
                    LogSuccess($"Power plan restored: {previous.Name}.");
                }
                else
                {
                    failedServices++;
                    LogError($"Could not restore power plan '{previous.Name}': {error ?? "unknown error"}.");
                }
            }
            catch (Exception ex)
            {
                failedServices++;
                LogError($"Could not restore the power plan: {ex.Message}");
            }
        }

        Update(s =>
        {
            s.IsActive = false;
            s.AutoStarted = false;
            s.AutoStartedBy = null;
            s.AppliedPowerPlanGuid = null;
            s.AppliedPowerPlanName = null;
            s.LastRestoredAt = DateTimeOffset.Now;
        });

        var final = GetState();
        var itemsLeft = final.PausedServices.Count + (final.PreviousPowerPlanGuid.HasValue ? 1 : 0);
        var fullyRestored = itemsLeft == 0;
        if (fullyRestored)
        {
            LogSuccess(emergency
                ? "Emergency restore complete. Windows is back to its previous state."
                : "Windows restored to its previous state.");
        }
        else
        {
            LogWarning($"Restore is incomplete: {itemsLeft} item(s) still need attention. Use Restore to try again.");
        }

        return new RestoreResult(fullyRestored, resumed, failedServices, planRestored, itemsLeft);
    }

    private static Func<int, string, bool> BuildTrimSkip(ProtectionContext protection)
    {
        return (pid, name) =>
        {
            if (pid <= 4)
            {
                return true;
            }

            var info = protection.Evaluate(name);
            // Never trim Windows core, anti-cheat, GPU/audio drivers, this app, or a running game from your game list.
            return info.Kind is ProtectionKind.SystemCritical or ProtectionKind.AntiCheat or ProtectionKind.GpuDriver or ProtectionKind.Self or ProtectionKind.Game;
        };
    }

    private void RemovePausedService(string name)
    {
        Update(s => s.PausedServices.RemoveAll(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)));
    }

    private void ClearSavedPowerPlan()
    {
        Update(s =>
        {
            s.PreviousPowerPlanGuid = null;
            s.PreviousPowerPlanName = null;
            s.AppliedPowerPlanGuid = null;
            s.AppliedPowerPlanName = null;
        });
    }

    private void Update(Action<StateBackup> change)
    {
        StateBackup snapshot;
        lock (_gate)
        {
            change(_state);
            snapshot = _state.Clone();
        }

        if (!_stateStore.Save(snapshot, out var error) && error != null)
        {
            LogWarning($"Could not write the state backup: {error}");
        }
    }

    private void LogInfo(string message) => Log?.Invoke(new LogEntry(DateTime.Now, LogLevel.Info, message));

    private void LogSuccess(string message) => Log?.Invoke(new LogEntry(DateTime.Now, LogLevel.Success, message));

    private void LogWarning(string message) => Log?.Invoke(new LogEntry(DateTime.Now, LogLevel.Warning, message));

    private void LogError(string message) => Log?.Invoke(new LogEntry(DateTime.Now, LogLevel.Error, message));
}
