using System.Diagnostics;
using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

internal sealed class FakeStandbyCleaner : IStandbyListCleaner
{
    public long FreedMb { get; set; } = 250;
    public bool Fail { get; set; }
    public int Calls { get; private set; }

    public bool TryClear(out long freedMb, out string? error)
    {
        Calls++;
        error = null;
        if (Fail)
        {
            freedMb = 0;
            error = "status 0xC0000022";
            return false;
        }

        freedMb = FreedMb;
        return true;
    }
}

internal sealed class FakeProcessTweaker : IProcessTweaker
{
    public Dictionary<int, string> Paths { get; } = new();
    public List<(int Pid, string Priority)> PriorityChanges { get; } = new();
    public List<int> BoostedPids { get; } = new();
    public List<(int Pid, bool HighPriority, long AffinityMask)> BoostCalls { get; } = new();
    public Dictionary<int, long> Affinity { get; } = new();
    public List<(int Pid, long Mask)> AffinityChanges { get; } = new();
    public bool FailAffinity { get; set; }
    public List<int> SuspendedPids { get; } = new();
    public List<int> ResumedPids { get; } = new();
    public HashSet<int> FailSuspendPids { get; } = new();
    public HashSet<int> FailResumePids { get; } = new();
    public bool FailPriority { get; set; }

    public bool TrySetPriority(int pid, ProcessPriorityClass priority, out string? error)
    {
        error = null;
        if (FailPriority)
        {
            error = "access denied";
            return false;
        }

        PriorityChanges.Add((pid, priority.ToString()));
        return true;
    }

    public bool TryBoostGame(int pid, bool highPriority, long affinityMask, out string? error)
    {
        error = null;
        BoostedPids.Add(pid);
        BoostCalls.Add((pid, highPriority, affinityMask));
        if (affinityMask > 0)
        {
            Affinity[pid] = affinityMask;
            AffinityChanges.Add((pid, affinityMask));
        }

        return true;
    }

    public bool TryGetAffinity(int pid, out long mask, out string? error)
    {
        error = null;
        mask = Affinity.TryGetValue(pid, out var value) ? value : 0xFFFF;
        return true;
    }

    public bool TrySetAffinity(int pid, long mask, out string? error)
    {
        error = null;
        if (FailAffinity)
        {
            error = "access denied";
            return false;
        }

        AffinityChanges.Add((pid, mask));
        Affinity[pid] = mask;
        return true;
    }

    public bool TrySuspend(int pid, out string? error)
    {
        error = null;
        if (FailSuspendPids.Contains(pid))
        {
            error = "access denied";
            return false;
        }

        SuspendedPids.Add(pid);
        return true;
    }

    public bool TryResume(int pid, out string? error)
    {
        error = null;
        if (FailResumePids.Contains(pid))
        {
            error = "access denied";
            return false;
        }

        ResumedPids.Add(pid);
        return true;
    }

    public string? TryGetExecutablePath(int pid)
    {
        return Paths.TryGetValue(pid, out var path) ? path : null;
    }
}

internal sealed class FakeSystemTweaker : ISystemTweaker
{
    public IReadOnlyList<string> DefenderTaskNames { get; } = new[] { "Scan", "Cache" };
    public IReadOnlyList<string> TelemetryTaskNames { get; } = new[] { "\\Path\\|TaskA", "\\Path\\|TaskB" };
    public List<string> TasksToReportDisabled { get; } = new() { "Scan" };
    public List<string> TelemetryTasksToReportDisabled { get; } = new() { "\\Path\\|TaskA" };
    public List<string> TasksEnabled { get; } = new();
    public List<string> TelemetryTasksEnabled { get; } = new();
    public bool FailDisableTasks { get; set; }
    public bool FailEnableTask { get; set; }
    public bool FailDisableTelemetry { get; set; }
    public bool FailEnableTelemetry { get; set; }
    public MouseSettings PreviousMouse { get; set; } = new(6, 10, 1);
    public MouseSettings? RestoredMouse { get; private set; }
    public bool MouseAlreadyOff { get; set; }
    public bool FailMouseRestore { get; set; }
    public bool TimerRaised { get; private set; }
    public bool TimerRestored { get; private set; }
    public bool FailTimerRaise { get; set; }
    public bool FailTimerRestore { get; set; }

    public bool TryDisableMouseAcceleration(out MouseSettings previous, out string? error)
    {
        previous = PreviousMouse;
        error = null;
        return !MouseAlreadyOff;
    }

    public bool TryRestoreMouseAcceleration(MouseSettings previous, out string? error)
    {
        error = null;
        if (FailMouseRestore)
        {
            error = "access denied";
            return false;
        }

        RestoredMouse = previous;
        return true;
    }

    public bool TryRaiseTimerResolution(out string? error)
    {
        error = null;
        if (FailTimerRaise)
        {
            error = "access denied";
            return false;
        }

        TimerRaised = true;
        return true;
    }

    public bool TryRestoreTimerResolution(out string? error)
    {
        error = null;
        if (FailTimerRestore)
        {
            error = "access denied";
            return false;
        }

        TimerRestored = true;
        return true;
    }

    public bool TryDisableDefenderTasks(out IReadOnlyList<string> disabled, out string? error)
    {
        error = null;
        disabled = TasksToReportDisabled.ToList();
        if (FailDisableTasks)
        {
            error = "access denied";
            return false;
        }

        return true;
    }

    public bool TryEnableDefenderTask(string taskName, out string? error)
    {
        error = null;
        if (FailEnableTask)
        {
            error = "access denied";
            return false;
        }

        TasksEnabled.Add(taskName);
        return true;
    }

    public bool TryDisableTelemetryTasks(out IReadOnlyList<string> disabled, out string? error)
    {
        error = null;
        disabled = TelemetryTasksToReportDisabled.ToList();
        if (FailDisableTelemetry)
        {
            error = "task scheduler unavailable";
            return false;
        }

        return true;
    }

    public bool TryEnableTelemetryTask(string taskKey, out string? error)
    {
        error = null;
        if (FailEnableTelemetry)
        {
            error = "access denied";
            return false;
        }

        TelemetryTasksEnabled.Add(taskKey);
        return true;
    }
}

internal sealed class FakeRegistryTweaker : IRegistryTweaker
{
    public List<RegistryChange> Applied { get; } = new();
    public List<RegistryChange> Restored { get; } = new();
    public bool FailApply { get; set; }
    public bool FailRestore { get; set; }
    public bool FailPlan { get; set; }
    public bool? HardwareSchedulingOn { get; set; } = false;
    public List<bool> HardwareSchedulingSets { get; } = new();

    public IReadOnlyList<RegistryChange> PlanGameGraphics(string exeFullPath, bool highPerformanceGpu, bool disableFullscreenOptimizations)
    {
        if (FailPlan)
        {
            throw new InvalidOperationException("registry unavailable");
        }

        var changes = new List<RegistryChange>();
        if (highPerformanceGpu)
        {
            changes.Add(new RegistryChange("Software\\Gpu", exeFullPath, false, null, "GpuPreference=2;"));
        }

        if (disableFullscreenOptimizations)
        {
            changes.Add(new RegistryChange("Software\\Layers", exeFullPath, false, null, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE"));
        }

        return changes;
    }

    public bool TryApply(RegistryChange change, out string? error)
    {
        error = null;
        if (FailApply)
        {
            error = "access denied";
            return false;
        }

        Applied.Add(change);
        return true;
    }

    public bool TryRestore(RegistryChange change, out string? error)
    {
        error = null;
        if (FailRestore)
        {
            error = "access denied";
            return false;
        }

        Restored.Add(change);
        return true;
    }

    public bool? IsHardwareSchedulingOn() => HardwareSchedulingOn;

    public bool TrySetHardwareScheduling(bool on, out string? error)
    {
        error = null;
        HardwareSchedulingSets.Add(on);
        HardwareSchedulingOn = on;
        return true;
    }
}

internal sealed class FakeQosPolicyService : IQosPolicyService
{
    public List<string> Added { get; } = new();
    public List<string> Removed { get; } = new();
    public bool FailAdd { get; set; }
    public bool FailRemove { get; set; }

    public bool TryAdd(string exeName, out string? error)
    {
        error = null;
        if (FailAdd)
        {
            error = "cmdlet failed";
            return false;
        }

        Added.Add(exeName);
        return true;
    }

    public bool TryRemove(string exeName, out string? error)
    {
        error = null;
        if (FailRemove)
        {
            error = "cmdlet failed";
            return false;
        }

        Removed.Add(exeName);
        return true;
    }
}

public class BoostEngineTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GameOptimizerBoostTests-" + Guid.NewGuid().ToString("N"));
    private readonly StateStore _stateStore;
    private readonly FakePowerPlanService _power = new();
    private readonly FakeServiceManager _services = new();
    private readonly FakeProcessCloser _closer = new();
    private readonly FakeMemoryCleaner _memory = new();
    private readonly FakeProcessCatalog _catalog = new();
    private readonly FakeStandbyCleaner _standby = new();
    private readonly FakeProcessTweaker _tweaker = new();
    private readonly FakeSystemTweaker _system = new();
    private readonly FakeRegistryTweaker _registry = new();
    private readonly FakeQosPolicyService _qos = new();
    private readonly List<LogEntry> _logs = new();

    private static readonly PowerPlan Balanced = new(Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e"), "Balanced");
    private static readonly PowerPlan High = new(Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), "High performance");

    public BoostEngineTests()
    {
        Directory.CreateDirectory(_dir);
        _stateStore = new StateStore(Path.Combine(_dir, "state.json"));
        _power.Active = Balanced;
        _power.Boost = High;
        _power.Plans.Add(Balanced);
        _power.Plans.Add(High);

        _services.Running.Add("SysMain");
        _services.Running.Add("WSearch");

        _catalog.Processes.AddRange(new[]
        {
            new ProcessSnapshot(10, "chrome.exe", 900, 1),
            new ProcessSnapshot(20, "onedrive.exe", 200, 0),
            new ProcessSnapshot(30, "cs2.exe", 4000, 20),
            new ProcessSnapshot(40, "steam.exe", 400, 0),
            new ProcessSnapshot(50, "googleupdate.exe", 40, 0),
        });

        _tweaker.Paths[30] = @"C:\Games\CS2\cs2.exe";
        _memory.Before = 8000;
        _memory.After = 8900;
        _standby.FreedMb = 250;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch
        {
            // Ignore temp cleanup problems.
        }
    }

    private GameOptimizerEngine CreateEngine(StateBackup? initial = null)
    {
        if (initial != null)
        {
            Assert.True(_stateStore.Save(initial, out _));
        }

        var state = _stateStore.Load(out _);
        var engine = new GameOptimizerEngine(
            _power, _services, _closer, _memory, _catalog, _stateStore, state,
            _standby, _tweaker, _system, _registry, _qos);
        engine.Log += entry => _logs.Add(entry);
        return engine;
    }

    private static BoostOptions AllOn()
    {
        return new BoostOptions
        {
            HelperApps = new[] { "googleupdate.exe" },
            PauseCloudSync = true,
            CloudSyncApps = CloudSyncCatalog.Apps,
            LowerPriorityApps = new[] { "chrome.exe" },
            BoostGameProcess = true,
            MouseTweaks = true,
            PauseDefenderScans = true,
            PauseTelemetryTasks = true,
            ApplyGameGraphics = true,
            NetworkPriority = true,
        };
    }

    [Fact]
    public void Activate_WithAllBoostOptions_AppliesEverything_AndRestoreRevertsIt()
    {
        var engine = CreateEngine();

        var result = engine.Activate(
            new[] { "teams.exe" }, Array.Empty<string>(), new[] { "cs2.exe" },
            boostOptions: AllOn());

        Assert.True(result.Started);

        // Standby memory adds to the RAM result.
        Assert.Equal(250, result.RamTrim.StandbyFreedMb);
        Assert.Equal(1150, result.RamTrim.FreedMb);
        Assert.Equal(9150, result.RamTrim.AfterFreeMb);
        Assert.Equal(1, _standby.Calls);

        // Cloud sync paused, not closed.
        Assert.Contains(20, _tweaker.SuspendedPids);
        Assert.DoesNotContain("onedrive.exe", _closer.ClosedNames);
        Assert.Contains("onedrive.exe", engine.GetState().SuspendedProcesses.Select(s => s.Name));

        // Helper closed, game boosted, browser lowered.
        Assert.Contains("googleupdate.exe", _closer.ClosedNames);
        Assert.Contains(30, _tweaker.BoostedPids);
        Assert.Contains((10, "BelowNormal"), _tweaker.PriorityChanges);
        Assert.DoesNotContain(_tweaker.PriorityChanges, p => p.Pid == 30);

        // Mouse, timer, Defender tasks (only the task that was really disabled).
        Assert.True(_system.TimerRaised);
        Assert.True(engine.GetState().MouseTweaksApplied);
        Assert.Equal(new[] { "Scan" }, engine.GetState().DefenderTasksPaused);
        Assert.Equal(new[] { "\\Path\\|TaskA" }, engine.GetState().TelemetryTasksPaused);

        // Registry graphics and network priority for the running game.
        Assert.Equal(2, _registry.Applied.Count);
        Assert.Equal(2, engine.GetState().RegistryChanges.Count);
        Assert.Equal(new[] { "cs2.exe" }, _qos.Added);
        Assert.Equal(new[] { "cs2.exe" }, engine.GetState().QosPolicies);

        // Restore puts everything back.
        var restored = engine.Restore();
        Assert.True(restored.FullyRestored);
        Assert.False(engine.HasPendingRestore);
        Assert.False(_stateStore.Load(out _).HasPendingRestore);

        Assert.Contains(20, _tweaker.ResumedPids);
        Assert.Equal("Normal", _tweaker.PriorityChanges.Last().Priority);
        Assert.Equal(10, _tweaker.PriorityChanges.Last().Pid);
        Assert.Equal(new MouseSettings(6, 10, 1), _system.RestoredMouse);
        Assert.True(_system.TimerRestored);
        Assert.Contains("Scan", _system.TasksEnabled);
        Assert.DoesNotContain("Cache", _system.TasksEnabled); // was not disabled, so nothing to enable
        Assert.Equal(new[] { "\\Path\\|TaskA" }, _system.TelemetryTasksEnabled);
        Assert.Equal(2, _registry.Restored.Count);
        Assert.Equal(new[] { "cs2.exe" }, _qos.Removed);
        Assert.Equal("Balanced", _power.Active!.Name);
        Assert.Contains("SysMain", _services.Running);
        Assert.Contains("WSearch", _services.Running);
        Assert.Contains(_logs, l => l.Level == LogLevel.Error == false && l.Message.Contains("Benchmark") == false);
        Assert.Contains(_logs, l => l.Message.Contains("Paused cloud sync: onedrive.exe"));
    }

    [Fact]
    public void Activate_WithoutBoostOptions_KeepsBasicBehaviour()
    {
        var engine = CreateEngine();
        var result = engine.Activate(new[] { "teams.exe" }, Array.Empty<string>(), new[] { "cs2.exe" });

        Assert.True(result.Started);
        Assert.Empty(_tweaker.SuspendedPids);
        Assert.Empty(_tweaker.BoostedPids);
        Assert.Empty(_tweaker.PriorityChanges);
        Assert.Empty(_closer.ClosedNames);
        Assert.Empty(_registry.Applied);
        Assert.Empty(_qos.Added);
        Assert.False(_system.TimerRaised);
        Assert.False(engine.GetState().MouseTweaksApplied);

        // The standby list clear is part of the basic RAM step, so it runs even with boost options off.
        Assert.Equal(1, _standby.Calls);
        Assert.Equal(250, result.RamTrim.StandbyFreedMb);
        Assert.Equal(1150, result.RamTrim.FreedMb);

        var restored = engine.Restore();
        Assert.True(restored.FullyRestored);
    }

    [Fact]
    public void Activate_WhenSuspendFails_ClosesSyncAppNormally()
    {
        _tweaker.FailSuspendPids.Add(20);
        var engine = CreateEngine();
        var options = new BoostOptions
        {
            PauseCloudSync = true,
            CloudSyncApps = CloudSyncCatalog.Apps,
        };

        var result = engine.Activate(new[] { "onedrive.exe" }, Array.Empty<string>(), Array.Empty<string>(), boostOptions: options);

        Assert.True(result.Started);
        Assert.Empty(engine.GetState().SuspendedProcesses);
        Assert.Contains("onedrive.exe", _closer.ClosedNames);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Could not pause cloud sync app onedrive.exe"));
    }

    [Fact]
    public void Activate_WhenOptionalStepsFail_StillStarts_AndDoesNotKeepFailedItems()
    {
        _qos.FailAdd = true;
        _registry.FailApply = true;
        _system.FailDisableTasks = true;
        _system.FailTimerRaise = true;

        var engine = CreateEngine();
        var result = engine.Activate(
            Array.Empty<string>(), Array.Empty<string>(), new[] { "cs2.exe" },
            boostOptions: AllOn());

        Assert.True(result.Started);
        var state = engine.GetState();
        Assert.Empty(state.QosPolicies);
        Assert.Empty(state.RegistryChanges);
        Assert.Empty(state.DefenderTasksPaused);
        Assert.False(state.TimerResolutionRaised);
        // These steps worked and still need a restore.
        Assert.True(state.MouseTweaksApplied);
        Assert.Single(state.SuspendedProcesses);
        Assert.Contains("chrome.exe", state.LoweredPriorityApps);

        // Nothing that failed is left pending, so a finished restore leaves no leftovers.
        var restored = engine.Restore();
        Assert.True(restored.FullyRestored);
        Assert.False(engine.HasPendingRestore);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Network priority was not set for cs2.exe"));
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Defender scheduled scans were not paused"));
    }

    [Fact]
    public void Restore_WhenResumeFails_KeepsItemPending_AndFinishesOnNextTry()
    {
        _tweaker.FailResumePids.Add(20);
        var engine = CreateEngine();
        engine.Activate(Array.Empty<string>(), Array.Empty<string>(), new[] { "cs2.exe" }, boostOptions: AllOn());

        var first = engine.Restore();
        Assert.False(first.FullyRestored);
        Assert.True(engine.HasPendingRestore);
        Assert.Contains(engine.GetState().SuspendedProcesses, s => s.Pid == 20);
        Assert.Contains(_logs, l => l.Level == LogLevel.Error && l.Message.Contains("Could not resume onedrive.exe"));

        // Fix the problem and try again. Only the leftover item is retried.
        _tweaker.FailResumePids.Clear();
        var second = engine.Restore();
        Assert.True(second.FullyRestored);
        Assert.False(engine.HasPendingRestore);
        Assert.Contains(20, _tweaker.ResumedPids);
    }

    [Fact]
    public void CleanMemory_ClearsStandbyList_AndAddsItToTheResult()
    {
        var engine = CreateEngine();

        var result = engine.CleanMemory(Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal(1, _standby.Calls);
        Assert.Equal(8000, result.BeforeFreeMb);
        Assert.Equal(8900 + 250, result.AfterFreeMb);
        Assert.Equal(900 + 250, result.FreedMb);
        Assert.Equal(250, result.StandbyFreedMb);
        Assert.Contains(_logs, l => l.Level == LogLevel.Success && l.Message.Contains("Standby memory cleared: 250 MB"));

        var auto = engine.CleanMemory(Array.Empty<string>(), Array.Empty<string>(), automatic: true);
        Assert.Equal(250, auto.StandbyFreedMb);
        Assert.Contains(_logs, l => l.Level == LogLevel.Info && l.Message.StartsWith("Auto RAM clean:"));
    }

    [Fact]
    public void CleanMemory_WhenStandbyClearFails_StillReportsTrim()
    {
        _standby.Fail = true;
        var engine = CreateEngine();

        var result = engine.CleanMemory(Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal(0, result.StandbyFreedMb);
        Assert.Equal(900, result.FreedMb);
        Assert.Equal(8900, result.AfterFreeMb);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Standby memory could not be cleared"));
    }

    [Fact]
    public void Activate_WhenTelemetryDisableFails_DoesNotKeepFailedItems()
    {
        _system.FailDisableTelemetry = true;
        var engine = CreateEngine();
        var result = engine.Activate(
            Array.Empty<string>(), Array.Empty<string>(), new[] { "cs2.exe" },
            boostOptions: AllOn());

        Assert.True(result.Started);
        Assert.Empty(engine.GetState().TelemetryTasksPaused);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Windows tips and telemetry tasks were not paused"));

        var restored = engine.Restore();
        Assert.True(restored.FullyRestored);
        Assert.Empty(_system.TelemetryTasksEnabled);
    }

    [Fact]
    public void Restore_WhenTelemetryEnableFails_KeepsTaskPending()
    {
        _system.FailEnableTelemetry = true;
        var engine = CreateEngine();
        engine.Activate(Array.Empty<string>(), Array.Empty<string>(), new[] { "cs2.exe" }, boostOptions: AllOn());

        var first = engine.Restore();
        Assert.False(first.FullyRestored);
        Assert.Equal(new[] { "\\Path\\|TaskA" }, engine.GetState().TelemetryTasksPaused);
        Assert.Contains(_logs, l => l.Level == LogLevel.Error && l.Message.Contains("Could not enable the Windows task"));

        _system.FailEnableTelemetry = false;
        var second = engine.Restore();
        Assert.True(second.FullyRestored);
        Assert.False(engine.HasPendingRestore);
        Assert.Equal(new[] { "\\Path\\|TaskA" }, _system.TelemetryTasksEnabled);
    }

    [Fact]
    public void Activate_WithPriorityMaskAndCoreZeroOption_AppliesChanges_AndRestoreRevertsAffinity()
    {
        var engine = CreateEngine();
        var options = new BoostOptions
        {
            LowerPriorityApps = new[] { "chrome.exe" },
            BoostGameProcess = true,
            UseAboveNormalForGames = true,
            GameCoreMask = 0x3,
            KeepBackgroundOffCoreZero = true,
        };

        engine.Activate(Array.Empty<string>(), Array.Empty<string>(), new[] { "cs2.exe" }, boostOptions: options);

        // The game gets Above Normal (not High, never Realtime) and the chosen safe core mask.
        Assert.Contains(_tweaker.BoostCalls, c => c.Pid == 30 && !c.HighPriority && c.AffinityMask == 0x3);

        // Low-priority background apps leave core 0, and the old mask is kept for Restore.
        var expectedMask = CpuMasks.AllExceptCoreZero(Environment.ProcessorCount);
        if (expectedMask > 0)
        {
            Assert.Equal(expectedMask, _tweaker.Affinity[10]);
            var saved = Assert.Single(engine.GetState().LoweredAffinity);
            Assert.Equal(10, saved.Pid);
            Assert.Equal(0xFFFF, saved.PreviousMask);
        }

        var restored = engine.Restore();
        Assert.True(restored.FullyRestored);
        Assert.Empty(engine.GetState().LoweredAffinity);
        if (expectedMask > 0)
        {
            Assert.Equal(0xFFFF, _tweaker.Affinity[10]);
            Assert.Contains(_logs, l => l.Message.Contains("Restored CPU affinity for chrome.exe"));
        }
    }

    [Fact]
    public void Activate_WithHighPriority_IsTheDefaultGameBoost()
    {
        var engine = CreateEngine();
        engine.Activate(
            Array.Empty<string>(), Array.Empty<string>(), new[] { "cs2.exe" },
            boostOptions: new BoostOptions { BoostGameProcess = true });

        Assert.Contains(_tweaker.BoostCalls, c => c.Pid == 30 && c.HighPriority && c.AffinityMask == 0);
        Assert.Contains(_logs, l => l.Message.Contains("set to High priority"));
    }

    [Fact]
    public void RefreshRunningGames_BoostsLateGame_AndLogsWhenBoostedGameCloses()
    {
        var engine = CreateEngine();
        var options = new BoostOptions { BoostGameProcess = true };
        engine.Activate(Array.Empty<string>(), Array.Empty<string>(), new[] { "cs2.exe" }, boostOptions: options);
        Assert.Contains(30, _tweaker.BoostedPids);
        Assert.True(engine.HasBoostedGames);

        // The game closes. Nothing needs a priority change, and the log says so.
        _catalog.Processes.RemoveAll(p => p.Pid == 30);
        engine.RefreshRunningGames(options, new[] { "cs2.exe" });
        Assert.False(engine.HasBoostedGames);
        Assert.Contains(_logs, l => l.Message.Contains("Game closed: cs2.exe"));
        Assert.DoesNotContain(_tweaker.PriorityChanges, p => p.Pid == 30);

        // A new game process starts while Game Mode is already active and is boosted too.
        _catalog.Processes.Add(new ProcessSnapshot(31, "cs2.exe", 3000, 10));
        engine.RefreshRunningGames(options, new[] { "cs2.exe" });
        Assert.Contains(31, _tweaker.BoostedPids);
        Assert.True(engine.HasBoostedGames);

        // Restore puts a still-running game back to Normal priority.
        engine.Restore();
        Assert.Contains(_tweaker.PriorityChanges, p => p.Pid == 31 && p.Priority == "Normal");
    }

    [Fact]
    public void Activate_WhenAffinityFails_DoesNotKeepFailedItem()
    {
        _tweaker.FailAffinity = true;
        var engine = CreateEngine();
        engine.Activate(
            Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
            boostOptions: new BoostOptions { LowerPriorityApps = new[] { "chrome.exe" }, KeepBackgroundOffCoreZero = true });

        Assert.Empty(engine.GetState().LoweredAffinity);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Could not move chrome.exe off core 0"));
        var restored = engine.Restore();
        Assert.True(restored.FullyRestored);
    }
}
