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
    private readonly IStandbyListCleaner? _standby;
    private readonly IProcessTweaker? _tweaker;
    private readonly ISystemTweaker? _system;
    private readonly IRegistryTweaker? _registry;
    private readonly IQosPolicyService? _qos;
    private readonly object _gate = new();
    private readonly Dictionary<int, string> _boostedGames = new();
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
        StateBackup initialState,
        IStandbyListCleaner? standby = null,
        IProcessTweaker? tweaker = null,
        ISystemTweaker? system = null,
        IRegistryTweaker? registry = null,
        IQosPolicyService? qos = null)
    {
        _power = power;
        _services = services;
        _closer = closer;
        _memory = memory;
        _catalog = catalog;
        _stateStore = stateStore;
        _state = initialState.Clone();
        _standby = standby;
        _tweaker = tweaker;
        _system = system;
        _registry = registry;
        _qos = qos;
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

    /// <summary>True while one or more game processes are boosted by this session.</summary>
    public bool HasBoostedGames
    {
        get
        {
            lock (_gate)
            {
                return _boostedGames.Count > 0;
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
        string? autoStartedBy = null,
        BoostOptions? boostOptions = null)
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

        lock (_gate)
        {
            _boostedGames.Clear();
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
            s.SuspendedProcesses.Clear();
            s.LoweredPriorityApps.Clear();
            s.LoweredAffinity.Clear();
            s.DefenderTasksPaused.Clear();
            s.TelemetryTasksPaused.Clear();
            s.RegistryChanges.Clear();
            s.QosPolicies.Clear();
            s.MouseTweaksApplied = false;
            s.PreviousMouseThreshold1 = null;
            s.PreviousMouseThreshold2 = null;
            s.PreviousMouseAcceleration = null;
            s.TimerResolutionRaised = false;
        });

        var boost = boostOptions ?? BoostOptions.Disabled;
        var (planSwitched, planName) = ApplyPowerPlan();
        var servicesPaused = PauseServices();
        var suspendedNames = PauseCloudSync(boost);
        PauseDefenderTasks(boost);
        PauseTelemetryTasks(boost);
        BoostRunningGames(boost, monitoredGames);
        ApplyMouseTweaks(boost);
        RaiseTimerResolution(boost);
        ApplyGameGraphics(boost, monitoredGames);
        ApplyNetworkPriority(boost, monitoredGames);

        var closeList = closeApps.Concat(boost.HelperApps).ToList();
        var (appsClosed, appRamFreed) = CloseSelectedApps(closeList, userWhitelist, monitoredGames, suspendedNames);
        LowerAppPriorities(boost, userWhitelist, monitoredGames, suspendedNames);

        var trim = new MemoryCleanResult(0, 0, 0, 0);
        try
        {
            var protection = WhitelistPolicy.CreateContext(userWhitelist, monitoredGames);
            trim = TrimMemory(protection);
            LogInfo($"Trimmed working sets of {trim.ProcessesTrimmed} background processes. Free RAM: {trim.BeforeFreeMb:N0} MB \u2192 {trim.AfterFreeMb:N0} MB.");
            if (trim.StandbyFreedMb > 0)
            {
                LogSuccess($"Standby memory cleared: {trim.StandbyFreedMb:N0} MB of cached data freed.");
            }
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

    /// <summary>Trims background working sets, clears the standby memory list and reports free RAM before and after.</summary>
    public MemoryCleanResult CleanMemory(
        IReadOnlyCollection<string> userWhitelist,
        IReadOnlyCollection<string> monitoredGames,
        bool automatic = false)
    {
        try
        {
            var protection = WhitelistPolicy.CreateContext(userWhitelist, monitoredGames);
            var result = TrimMemory(protection);
            var sign = result.FreedMb >= 0 ? "+" : string.Empty;
            var standby = result.StandbyFreedMb > 0 ? $" Standby memory cleared: {result.StandbyFreedMb:N0} MB." : string.Empty;
            if (automatic)
            {
                LogInfo($"Auto RAM clean: free RAM {result.BeforeFreeMb:N0} MB \u2192 {result.AfterFreeMb:N0} MB ({sign}{result.FreedMb:N0} MB, {result.ProcessesTrimmed} processes trimmed).");
            }
            else
            {
                LogSuccess($"RAM cleaned: {result.BeforeFreeMb:N0} MB \u2192 {result.AfterFreeMb:N0} MB free ({sign}{result.FreedMb:N0} MB, {result.ProcessesTrimmed} processes trimmed).{standby}");
            }

            return result;
        }
        catch (Exception ex)
        {
            LogError($"RAM clean failed: {ex.Message}");
            return new MemoryCleanResult(0, 0, 0, 0);
        }
    }

    private MemoryCleanResult TrimMemory(ProtectionContext protection)
    {
        var trim = _memory.Clean(BuildTrimSkip(protection));
        var standbyFreed = 0L;
        if (_standby != null)
        {
            try
            {
                if (_standby.TryClear(out var freed, out var error))
                {
                    standbyFreed = Math.Max(0, freed);
                }
                else if (!string.IsNullOrEmpty(error))
                {
                    LogWarning($"Standby memory could not be cleared: {error}");
                }
            }
            catch (Exception ex)
            {
                LogWarning($"Standby memory could not be cleared: {ex.Message}");
            }
        }

        return standbyFreed > 0
            ? new MemoryCleanResult(trim.BeforeFreeMb, trim.AfterFreeMb + standbyFreed, trim.FreedMb + standbyFreed, trim.ProcessesTrimmed, standbyFreed)
            : trim;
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
        IReadOnlyCollection<string> monitoredGames,
        IReadOnlyCollection<string>? pausedNames = null)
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

            if (pausedNames != null && pausedNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                LogInfo($"{name} is paused for cloud sync, so it was not closed. It resumes when Game Mode ends.");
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

    private List<ProcessSnapshot> RunningProcesses()
    {
        try
        {
            return _catalog.GetUserProcesses().ToList();
        }
        catch (Exception ex)
        {
            LogWarning($"Could not list running processes: {ex.Message}");
            return new List<ProcessSnapshot>();
        }
    }

    private List<ProcessSnapshot> RunningGames(IReadOnlyCollection<string> monitoredGames)
    {
        var games = SettingsStore.NormalizeList(monitoredGames);
        if (games.Count == 0)
        {
            return new List<ProcessSnapshot>();
        }

        var set = new HashSet<string>(games, StringComparer.Ordinal);
        return RunningProcesses().Where(p => set.Contains(p.Name)).ToList();
    }

    private HashSet<string> PauseCloudSync(BoostOptions boost)
    {
        var paused = new HashSet<string>(StringComparer.Ordinal);
        if (!boost.PauseCloudSync || _tweaker == null || boost.CloudSyncApps.Count == 0)
        {
            return paused;
        }

        var running = RunningProcesses();
        foreach (var app in SettingsStore.NormalizeList(boost.CloudSyncApps))
        {
            var matches = running.Where(p => string.Equals(p.Name, app, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                continue;
            }

            var any = false;
            foreach (var process in matches)
            {
                try
                {
                    if (_tweaker.TrySuspend(process.Pid, out var error))
                    {
                        AddSuspended(process.Pid, process.Name);
                        any = true;
                    }
                    else if (error != null)
                    {
                        LogWarning($"Could not pause cloud sync app {app}: {error}");
                    }
                }
                catch (Exception ex)
                {
                    LogWarning($"Could not pause cloud sync app {app}: {ex.Message}");
                }
            }

            if (any)
            {
                paused.Add(app);
                LogSuccess($"Paused cloud sync: {app}. It resumes when Game Mode ends.");
            }
        }

        return paused;
    }

    private void AddSuspended(int pid, string name)
    {
        Update(s =>
        {
            if (!s.SuspendedProcesses.Any(p => p.Pid == pid))
            {
                s.SuspendedProcesses.Add(new SuspendedProcess(pid, name));
            }
        });
    }

    private void RemoveSuspended(int pid)
    {
        Update(s => s.SuspendedProcesses.RemoveAll(p => p.Pid == pid));
    }

    private void PauseDefenderTasks(BoostOptions boost)
    {
        if (!boost.PauseDefenderScans || _system == null)
        {
            return;
        }

        var names = _system.DefenderTaskNames.ToList();
        if (names.Count == 0)
        {
            return;
        }

        // Record intent first, then keep only the tasks that were really disabled.
        Update(s =>
        {
            foreach (var name in names)
            {
                if (!s.DefenderTasksPaused.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    s.DefenderTasksPaused.Add(name);
                }
            }
        });

        IReadOnlyList<string> disabled;
        try
        {
            if (!_system.TryDisableDefenderTasks(out disabled, out var error))
            {
                Update(s => s.DefenderTasksPaused.RemoveAll(n => names.Contains(n, StringComparer.OrdinalIgnoreCase)));
                if (!string.IsNullOrEmpty(error))
                {
                    LogWarning($"Windows Defender scheduled scans were not paused: {error}");
                }

                return;
            }
        }
        catch (Exception ex)
        {
            Update(s => s.DefenderTasksPaused.RemoveAll(n => names.Contains(n, StringComparer.OrdinalIgnoreCase)));
            LogWarning($"Windows Defender scheduled scans were not paused: {ex.Message}");
            return;
        }

        var changed = new HashSet<string>(disabled, StringComparer.OrdinalIgnoreCase);
        Update(s => s.DefenderTasksPaused.RemoveAll(n => !changed.Contains(n)));
        if (disabled.Count > 0)
        {
            LogSuccess($"Paused Windows Defender scheduled scans ({string.Join(", ", disabled)}). They are enabled again on restore.");
        }
    }

    private void BoostRunningGames(BoostOptions boost, IReadOnlyCollection<string> monitoredGames)
    {
        if (!boost.BoostGameProcess || _tweaker == null)
        {
            return;
        }

        foreach (var game in RunningGames(monitoredGames))
        {
            TryBoostGameNow(game, boost);
        }
    }

    /// <summary>
    /// Boosts a running game that Game Mode has not boosted yet. Records the process so the session can report
    /// when it closes and can put its priority back.
    /// </summary>
    private bool TryBoostGameNow(ProcessSnapshot game, BoostOptions boost)
    {
        if (_tweaker == null)
        {
            return false;
        }

        lock (_gate)
        {
            if (_boostedGames.ContainsKey(game.Pid))
            {
                return false;
            }
        }

        try
        {
            if (_tweaker.TryBoostGame(game.Pid, highPriority: !boost.UseAboveNormalForGames, affinityMask: boost.GameCoreMask, out var error))
            {
                lock (_gate)
                {
                    _boostedGames[game.Pid] = game.Name;
                }

                var priority = boost.UseAboveNormalForGames ? "Above Normal" : "High";
                var mask = boost.GameCoreMask > 0 ? $" on CPU mask 0x{boost.GameCoreMask:X}" : string.Empty;
                LogSuccess($"Game boost: {game.Name} set to {priority} priority{mask} with no power throttling. It returns to Normal when the game closes.");
                return true;
            }

            if (error != null)
            {
                LogWarning($"Game boost could not be fully applied to {game.Name}: {error}");
            }
        }
        catch (Exception ex)
        {
            LogWarning($"Game boost failed for {game.Name}: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// Called while Game Mode is active: boosts games that start later, and reports when a boosted game closes.
    /// A closed process needs no priority change because Windows removes it.
    /// </summary>
    public void RefreshRunningGames(BoostOptions boost, IReadOnlyCollection<string> monitoredGames)
    {
        if (_tweaker == null)
        {
            return;
        }

        var running = RunningProcesses();
        List<KeyValuePair<int, string>> tracked;
        lock (_gate)
        {
            tracked = _boostedGames.ToList();
        }

        foreach (var pair in tracked)
        {
            if (running.Any(p => p.Pid == pair.Key))
            {
                continue;
            }

            lock (_gate)
            {
                _boostedGames.Remove(pair.Key);
            }

            LogInfo($"Game closed: {pair.Value}. Its priority is back to Normal.");
        }

        if (!boost.BoostGameProcess)
        {
            return;
        }

        var games = SettingsStore.NormalizeList(monitoredGames);
        if (games.Count == 0)
        {
            return;
        }

        var set = new HashSet<string>(games, StringComparer.Ordinal);
        foreach (var game in running.Where(p => set.Contains(p.Name)))
        {
            TryBoostGameNow(game, boost);
        }
    }

    private void RestoreBoostedGames()
    {
        List<KeyValuePair<int, string>> tracked;
        lock (_gate)
        {
            tracked = _boostedGames.ToList();
            _boostedGames.Clear();
        }

        if (tracked.Count == 0 || _tweaker == null)
        {
            return;
        }

        var running = RunningProcesses();
        foreach (var pair in tracked)
        {
            if (!running.Any(p => p.Pid == pair.Key))
            {
                continue;
            }

            try
            {
                if (_tweaker.TrySetPriority(pair.Key, System.Diagnostics.ProcessPriorityClass.Normal, out var error))
                {
                    LogInfo($"Normal priority restored for {pair.Value}.");
                }
                else if (!string.IsNullOrEmpty(error))
                {
                    LogWarning($"Could not restore normal priority for {pair.Value}: {error}");
                }
            }
            catch (Exception ex)
            {
                LogWarning($"Could not restore normal priority for {pair.Value}: {ex.Message}");
            }
        }
    }

    private void ApplyMouseTweaks(BoostOptions boost)
    {
        if (!boost.MouseTweaks || _system == null)
        {
            return;
        }

        try
        {
            if (_system.TryDisableMouseAcceleration(out var previous, out var error))
            {
                Update(s =>
                {
                    s.MouseTweaksApplied = true;
                    s.PreviousMouseThreshold1 = previous.Threshold1;
                    s.PreviousMouseThreshold2 = previous.Threshold2;
                    s.PreviousMouseAcceleration = previous.Acceleration;
                });
                LogSuccess("Mouse acceleration turned off for Game Mode.");
            }
            else if (!string.IsNullOrEmpty(error))
            {
                LogWarning($"Mouse acceleration was not changed: {error}");
            }
        }
        catch (Exception ex)
        {
            LogWarning($"Mouse acceleration was not changed: {ex.Message}");
        }
    }

    private void RaiseTimerResolution(BoostOptions boost)
    {
        if (!boost.BoostGameProcess || _system == null)
        {
            return;
        }

        try
        {
            if (_system.TryRaiseTimerResolution(out var error))
            {
                Update(s => s.TimerResolutionRaised = true);
                LogInfo("System timer raised to 0.5 ms for smoother frame pacing.");
            }
            else if (!string.IsNullOrEmpty(error))
            {
                LogWarning($"Timer resolution was not raised: {error}");
            }
        }
        catch (Exception ex)
        {
            LogWarning($"Timer resolution was not raised: {ex.Message}");
        }
    }

    private void ApplyGameGraphics(BoostOptions boost, IReadOnlyCollection<string> monitoredGames)
    {
        if (!boost.ApplyGameGraphics || _registry == null || _tweaker == null)
        {
            return;
        }

        foreach (var game in RunningGames(monitoredGames))
        {
            var path = _tweaker.TryGetExecutablePath(game.Pid);
            if (string.IsNullOrWhiteSpace(path))
            {
                LogInfo($"Graphics tweaks skipped for {game.Name}: its file path could not be read.");
                continue;
            }

            IReadOnlyList<RegistryChange> changes;
            try
            {
                changes = _registry.PlanGameGraphics(path, highPerformanceGpu: true, disableFullscreenOptimizations: true);
            }
            catch (Exception ex)
            {
                LogWarning($"Graphics tweaks failed for {game.Name}: {ex.Message}");
                continue;
            }

            if (changes.Count == 0)
            {
                LogInfo($"Graphics settings for {game.Name} were already set.");
                continue;
            }

            var applied = 0;
            foreach (var change in changes)
            {
                Update(s =>
                {
                    if (!s.RegistryChanges.Contains(change))
                    {
                        s.RegistryChanges.Add(change);
                    }
                });
                try
                {
                    if (_registry.TryApply(change, out var error))
                    {
                        applied++;
                    }
                    else
                    {
                        RemoveRegistryChange(change);
                        LogWarning($"Could not change a graphics setting for {game.Name}: {error ?? "access denied"}");
                    }
                }
                catch (Exception ex)
                {
                    RemoveRegistryChange(change);
                    LogWarning($"Could not change a graphics setting for {game.Name}: {ex.Message}");
                }
            }

            if (applied > 0)
            {
                LogSuccess($"Game graphics for {game.Name}: high-performance GPU and fullscreen optimizations off. Both are restored on Restore.");
            }
        }
    }

    private void RemoveRegistryChange(RegistryChange change)
    {
        Update(s => s.RegistryChanges.Remove(change));
    }

    private void ApplyNetworkPriority(BoostOptions boost, IReadOnlyCollection<string> monitoredGames)
    {
        if (!boost.NetworkPriority || _qos == null)
        {
            return;
        }

        foreach (var game in RunningGames(monitoredGames))
        {
            var name = game.Name;
            if (GetState().QosPolicies.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            Update(s =>
            {
                if (!s.QosPolicies.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    s.QosPolicies.Add(name);
                }
            });
            try
            {
                if (_qos.TryAdd(name, out var error))
                {
                    LogSuccess($"Network priority (DSCP 46) applied to {name}. It is removed on restore.");
                }
                else
                {
                    RemoveQos(name);
                    LogWarning($"Network priority was not set for {name}: {error ?? "the command failed"}");
                }
            }
            catch (Exception ex)
            {
                RemoveQos(name);
                LogWarning($"Network priority was not set for {name}: {ex.Message}");
            }
        }
    }

    private void RemoveQos(string name)
    {
        Update(s => s.QosPolicies.RemoveAll(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase)));
    }

    private void LowerAppPriorities(
        BoostOptions boost,
        IReadOnlyCollection<string> userWhitelist,
        IReadOnlyCollection<string> monitoredGames,
        IReadOnlyCollection<string> suspendedNames)
    {
        if (boost.LowerPriorityApps.Count == 0 || _tweaker == null)
        {
            return;
        }

        var protection = WhitelistPolicy.CreateContext(userWhitelist, monitoredGames);
        var running = RunningProcesses();
        foreach (var app in SettingsStore.NormalizeList(boost.LowerPriorityApps))
        {
            if (protection.IsProtected(app) || suspendedNames.Contains(app, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var matches = running.Where(p => string.Equals(p.Name, app, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                continue;
            }

            var any = false;
            string? lastError = null;
            foreach (var process in matches)
            {
                try
                {
                    if (_tweaker.TrySetPriority(process.Pid, System.Diagnostics.ProcessPriorityClass.BelowNormal, out var error))
                    {
                        any = true;
                    }
                    else
                    {
                        lastError ??= error;
                    }
                }
                catch (Exception ex)
                {
                    lastError ??= ex.Message;
                }
            }

            if (any)
            {
                Update(s =>
                {
                    if (!s.LoweredPriorityApps.Contains(app, StringComparer.OrdinalIgnoreCase))
                    {
                        s.LoweredPriorityApps.Add(app);
                    }
                });
                LogSuccess($"Lowered priority: {app} (the game gets CPU first).");
                if (boost.KeepBackgroundOffCoreZero)
                {
                    foreach (var process in matches)
                    {
                        MoveOffCoreZero(app, process.Pid);
                    }
                }
            }
            else if (lastError != null)
            {
                LogWarning($"Could not lower priority for {app}: {lastError}");
            }
        }
    }

    /// <summary>
    /// Keeps a heavy background app off CPU core 0 so the game's main thread has the first core free.
    /// The previous mask is saved so Restore can put it back.
    /// </summary>
    private void MoveOffCoreZero(string app, int pid)
    {
        if (_tweaker == null)
        {
            return;
        }

        var mask = CpuMasks.AllExceptCoreZero(Environment.ProcessorCount);
        if (mask <= 0)
        {
            return;
        }

        try
        {
            if (!_tweaker.TryGetAffinity(pid, out var previous, out var readError))
            {
                if (!string.IsNullOrEmpty(readError))
                {
                    LogWarning($"Could not read the CPU affinity of {app}: {readError}");
                }

                return;
            }

            if (previous == mask)
            {
                return;
            }

            Update(s =>
            {
                if (!s.LoweredAffinity.Any(a => a.Pid == pid))
                {
                    s.LoweredAffinity.Add(new AffinityChange(pid, app, previous));
                }
            });
            if (_tweaker.TrySetAffinity(pid, mask, out var error))
            {
                LogInfo($"{app} moved off core 0 while Game Mode is active.");
            }
            else
            {
                RemoveAffinity(pid);
                if (!string.IsNullOrEmpty(error))
                {
                    LogWarning($"Could not move {app} off core 0: {error}");
                }
            }
        }
        catch (Exception ex)
        {
            RemoveAffinity(pid);
            LogWarning($"Could not move {app} off core 0: {ex.Message}");
        }
    }

    private void RestoreLoweredAffinities(ref int failed)
    {
        var state = GetState();
        foreach (var item in state.LoweredAffinity.ToList())
        {
            if (_tweaker == null)
            {
                RemoveAffinity(item.Pid);
                continue;
            }

            var alive = RunningProcesses().Any(p => p.Pid == item.Pid);
            if (!alive)
            {
                RemoveAffinity(item.Pid);
                continue;
            }

            try
            {
                if (_tweaker.TrySetAffinity(item.Pid, item.PreviousMask, out var error))
                {
                    RemoveAffinity(item.Pid);
                    LogInfo($"Restored CPU affinity for {item.Name}.");
                }
                else
                {
                    failed++;
                    LogError($"Could not restore CPU affinity for {item.Name}: {error ?? "access denied"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                LogError($"Could not restore CPU affinity for {item.Name}: {ex.Message}");
            }
        }
    }

    private void RemoveAffinity(int pid)
    {
        Update(s => s.LoweredAffinity.RemoveAll(a => a.Pid == pid));
    }

    private void ResumeSuspendedProcesses(ref int failed)
    {
        var state = GetState();
        foreach (var item in state.SuspendedProcesses.ToList())
        {
            try
            {
                if (_tweaker == null || _tweaker.TryResume(item.Pid, out var error))
                {
                    RemoveSuspended(item.Pid);
                    LogInfo($"Resumed {item.Name}.");
                }
                else
                {
                    failed++;
                    LogError($"Could not resume {item.Name} (process {item.Pid}): {error ?? "access denied"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                LogError($"Could not resume {item.Name}: {ex.Message}");
            }
        }
    }

    private void RestoreLoweredPriorities(ref int failed)
    {
        var state = GetState();
        foreach (var app in state.LoweredPriorityApps.ToList())
        {
            if (_tweaker == null)
            {
                RemoveLowered(app);
                continue;
            }

            var matches = RunningProcesses().Where(p => string.Equals(p.Name, app, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                RemoveLowered(app);
                continue;
            }

            var all = true;
            string? lastError = null;
            foreach (var process in matches)
            {
                try
                {
                    if (!_tweaker.TrySetPriority(process.Pid, System.Diagnostics.ProcessPriorityClass.Normal, out var error))
                    {
                        all = false;
                        lastError ??= error;
                    }
                }
                catch (Exception ex)
                {
                    all = false;
                    lastError ??= ex.Message;
                }
            }

            if (all)
            {
                RemoveLowered(app);
                LogInfo($"Normal priority restored for {app}.");
            }
            else
            {
                failed++;
                LogError($"Could not restore priority for {app}: {lastError ?? "access denied"}");
            }
        }
    }

    private void RemoveLowered(string app)
    {
        Update(s => s.LoweredPriorityApps.RemoveAll(a => string.Equals(a, app, StringComparison.OrdinalIgnoreCase)));
    }

    private void ResumeDefenderTasks(ref int failed)
    {
        var state = GetState();
        foreach (var task in state.DefenderTasksPaused.ToList())
        {
            if (_system == null)
            {
                RemoveDefenderTask(task);
                continue;
            }

            try
            {
                if (_system.TryEnableDefenderTask(task, out var error))
                {
                    RemoveDefenderTask(task);
                    LogSuccess($"Windows Defender scan task enabled again: {task}.");
                }
                else
                {
                    failed++;
                    LogError($"Could not enable Windows Defender task '{task}': {error ?? "unknown error"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                LogError($"Could not enable Windows Defender task '{task}': {ex.Message}");
            }
        }
    }

    private void RemoveDefenderTask(string task)
    {
        Update(s => s.DefenderTasksPaused.RemoveAll(t => string.Equals(t, task, StringComparison.OrdinalIgnoreCase)));
    }

    private void RestoreMouseTweaks(ref int failed)
    {
        var state = GetState();
        if (!state.MouseTweaksApplied)
        {
            return;
        }

        if (_system == null)
        {
            Update(s =>
            {
                s.MouseTweaksApplied = false;
                s.PreviousMouseThreshold1 = null;
                s.PreviousMouseThreshold2 = null;
                s.PreviousMouseAcceleration = null;
            });
            return;
        }

        try
        {
            var previous = new MouseSettings(state.PreviousMouseThreshold1 ?? 0, state.PreviousMouseThreshold2 ?? 0, state.PreviousMouseAcceleration ?? 0);
            if (_system.TryRestoreMouseAcceleration(previous, out var error))
            {
                Update(s =>
                {
                    s.MouseTweaksApplied = false;
                    s.PreviousMouseThreshold1 = null;
                    s.PreviousMouseThreshold2 = null;
                    s.PreviousMouseAcceleration = null;
                });
                LogInfo("Mouse acceleration restored.");
            }
            else
            {
                failed++;
                LogError($"Could not restore mouse acceleration: {error ?? "unknown error"}");
            }
        }
        catch (Exception ex)
        {
            failed++;
            LogError($"Could not restore mouse acceleration: {ex.Message}");
        }
    }

    private void RestoreTimerResolution(ref int failed)
    {
        var state = GetState();
        if (!state.TimerResolutionRaised)
        {
            return;
        }

        if (_system == null)
        {
            Update(s => s.TimerResolutionRaised = false);
            return;
        }

        try
        {
            if (_system.TryRestoreTimerResolution(out var error))
            {
                Update(s => s.TimerResolutionRaised = false);
                LogInfo("System timer resolution restored.");
            }
            else
            {
                failed++;
                LogError($"Could not restore timer resolution: {error ?? "unknown error"}");
            }
        }
        catch (Exception ex)
        {
            failed++;
            LogError($"Could not restore timer resolution: {ex.Message}");
        }
    }

    private void RestoreRegistryChanges(ref int failed)
    {
        var state = GetState();
        if (state.RegistryChanges.Count == 0)
        {
            return;
        }

        foreach (var change in state.RegistryChanges.ToList())
        {
            if (_registry == null)
            {
                RemoveRegistryChange(change);
                continue;
            }

            try
            {
                if (_registry.TryRestore(change, out var error))
                {
                    RemoveRegistryChange(change);
                }
                else
                {
                    failed++;
                    LogError($"Could not restore the game graphics setting '{change.ValueName}': {error ?? "access denied"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                LogError($"Could not restore the game graphics setting '{change.ValueName}': {ex.Message}");
            }
        }

        if (GetState().RegistryChanges.Count == 0)
        {
            LogInfo("Game graphics settings were restored.");
        }
    }

    private void RemoveQosPolicies(ref int failed)
    {
        var state = GetState();
        foreach (var name in state.QosPolicies.ToList())
        {
            if (_qos == null)
            {
                RemoveQos(name);
                continue;
            }

            try
            {
                if (_qos.TryRemove(name, out var error))
                {
                    RemoveQos(name);
                    LogInfo($"Network priority removed from {name}.");
                }
                else
                {
                    failed++;
                    LogError($"Could not remove the network policy for {name}: {error ?? "unknown error"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                LogError($"Could not remove the network policy for {name}: {ex.Message}");
            }
        }
    }

    private void PauseTelemetryTasks(BoostOptions boost)
    {
        if (!boost.PauseTelemetryTasks || _system == null)
        {
            return;
        }

        var names = _system.TelemetryTaskNames.ToList();
        if (names.Count == 0)
        {
            return;
        }

        // Record intent first, then keep only the tasks that were really disabled.
        Update(s =>
        {
            foreach (var name in names)
            {
                if (!s.TelemetryTasksPaused.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    s.TelemetryTasksPaused.Add(name);
                }
            }
        });

        IReadOnlyList<string> disabled;
        try
        {
            if (!_system.TryDisableTelemetryTasks(out disabled, out var error))
            {
                Update(s => s.TelemetryTasksPaused.RemoveAll(n => names.Contains(n, StringComparer.OrdinalIgnoreCase)));
                if (!string.IsNullOrEmpty(error))
                {
                    LogWarning($"Windows tips and telemetry tasks were not paused: {error}");
                }

                return;
            }
        }
        catch (Exception ex)
        {
            Update(s => s.TelemetryTasksPaused.RemoveAll(n => names.Contains(n, StringComparer.OrdinalIgnoreCase)));
            LogWarning($"Windows tips and telemetry tasks were not paused: {ex.Message}");
            return;
        }

        var changed = new HashSet<string>(disabled, StringComparer.OrdinalIgnoreCase);
        Update(s => s.TelemetryTasksPaused.RemoveAll(n => !changed.Contains(n)));
        if (disabled.Count > 0)
        {
            LogSuccess($"Paused {disabled.Count} Windows tips/telemetry task(s). They are enabled again on restore.");
        }
    }

    private void ResumeTelemetryTasks(ref int failed)
    {
        var state = GetState();
        foreach (var task in state.TelemetryTasksPaused.ToList())
        {
            if (_system == null)
            {
                RemoveTelemetryTask(task);
                continue;
            }

            try
            {
                if (_system.TryEnableTelemetryTask(task, out var error))
                {
                    RemoveTelemetryTask(task);
                    LogInfo($"Windows tips/telemetry task enabled again: {task}.");
                }
                else
                {
                    failed++;
                    LogError($"Could not enable the Windows task '{task}': {error ?? "unknown error"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                LogError($"Could not enable the Windows task '{task}': {ex.Message}");
            }
        }
    }

    private void RemoveTelemetryTask(string task)
    {
        Update(s => s.TelemetryTasksPaused.RemoveAll(t => string.Equals(t, task, StringComparison.OrdinalIgnoreCase)));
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

        ResumeSuspendedProcesses(ref failedServices);
        RestoreBoostedGames();
        RestoreLoweredPriorities(ref failedServices);
        RestoreLoweredAffinities(ref failedServices);
        ResumeDefenderTasks(ref failedServices);
        ResumeTelemetryTasks(ref failedServices);
        RestoreMouseTweaks(ref failedServices);
        RestoreTimerResolution(ref failedServices);
        RestoreRegistryChanges(ref failedServices);
        RemoveQosPolicies(ref failedServices);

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
        var itemsLeft = final.PendingItemCount;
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
