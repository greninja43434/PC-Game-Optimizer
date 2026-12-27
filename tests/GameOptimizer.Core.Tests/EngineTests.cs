using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

public class EngineTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GameOptimizerEngineTests-" + Guid.NewGuid().ToString("N"));
    private readonly string _statePath;
    private readonly StateStore _stateStore;

    private readonly FakePowerPlanService _power = new();
    private readonly FakeServiceManager _services = new();
    private readonly FakeProcessCloser _closer = new();
    private readonly FakeMemoryCleaner _memory = new();
    private readonly FakeProcessCatalog _catalog = new();
    private readonly List<LogEntry> _logs = new();

    private static readonly PowerPlan Balanced = new(Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e"), "Balanced");
    private static readonly PowerPlan High = new(Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), "High performance");

    public EngineTests()
    {
        Directory.CreateDirectory(_dir);
        _statePath = Path.Combine(_dir, "state.json");
        _stateStore = new StateStore(_statePath);

        _power.Active = Balanced;
        _power.Boost = High;
        _power.Plans.Add(Balanced);
        _power.Plans.Add(High);

        _services.Running.Add("SysMain");
        _services.Running.Add("WSearch");

        _catalog.Processes.AddRange(new[]
        {
            new ProcessSnapshot(10, "chrome.exe", 1200, 1),
            new ProcessSnapshot(11, "chrome.exe", 300, 1),
            new ProcessSnapshot(12, "steam.exe", 400, 0),
            new ProcessSnapshot(13, "explorer.exe", 80, 0),
            new ProcessSnapshot(14, "ms-teams.exe", 500, 0),
        });

        _closer.Results["chrome.exe"] = new CloseResult("chrome.exe", "Google Chrome", 2, 1500, true);
        _closer.Results["ms-teams.exe"] = new CloseResult("ms-teams.exe", "Microsoft Teams", 1, 500, true);
        _memory.Before = 8000;
        _memory.After = 8900;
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
        var engine = new GameOptimizerEngine(_power, _services, _closer, _memory, _catalog, _stateStore, state);
        engine.Log += entry => _logs.Add(entry);
        return engine;
    }

    private static string[] EnabledWhitelist(AppSettings settings)
    {
        return settings.Whitelist.Where(w => w.Enabled).Select(w => w.Name).ToArray();
    }

    [Fact]
    public void Activate_AppliesAllSteps_AndSavesBackup()
    {
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();
        var whitelist = EnabledWhitelist(settings);
        var games = new[] { "cs2.exe" };
        var closeApps = settings.CloseApps.Concat(new[] { "chrome.exe" }).ToList();

        // The backup must already contain the previous plan when the switch happens.
        string? backupDuringSwitch = null;
        _power.OnSetActive = _ => backupDuringSwitch = File.ReadAllText(_statePath);

        var result = engine.Activate(closeApps, whitelist, games);

        Assert.True(result.PowerPlanSwitched);
        Assert.Equal("High performance", result.PowerPlanName);
        Assert.Equal("High performance", _power.Active!.Name);
        Assert.NotNull(backupDuringSwitch);
        Assert.Contains(Balanced.Id.ToString(), backupDuringSwitch);

        Assert.Equal(2, result.ServicesPaused);
        Assert.DoesNotContain("SysMain", _services.Running);
        Assert.DoesNotContain("WSearch", _services.Running);
        Assert.DoesNotContain("wuauserv", engine.GetState().PausedServices); // was not running, so it was left alone

        // chrome.exe and ms-teams.exe closed; steam.exe is whitelisted and must be skipped.
        Assert.Contains("chrome.exe", _closer.ClosedNames);
        Assert.Contains("ms-teams.exe", _closer.ClosedNames);
        Assert.DoesNotContain("steam.exe", _closer.ClosedNames);
        Assert.DoesNotContain("explorer.exe", _closer.ClosedNames);
        Assert.Equal(3, result.AppsClosed); // 2 chrome.exe instances + 1 ms-teams.exe
        Assert.Equal(1500 + 500, result.AppRamMbFreed, 3);

        // RAM trim ran and skipped protected processes.
        Assert.Equal(1, _memory.CleanCalls);
        Assert.Contains(_memory.SkippedCandidates, c => c.Name == "explorer.exe");
        Assert.Contains(_memory.SkippedCandidates, c => c.Name == "gameoptimizer.exe");
        Assert.Contains(_memory.SkippedCandidates, c => c.Pid == 4);
        Assert.Contains(_memory.CleanedCandidates, c => c.Name == "chrome.exe");
        Assert.Contains(_memory.CleanedCandidates, c => c.Name == "steam.exe");
        Assert.Equal(8900, result.RamTrim.AfterFreeMb);

        var state = engine.GetState();
        Assert.True(state.IsActive);
        Assert.False(state.AutoStarted);
        Assert.Equal(Balanced.Id, state.PreviousPowerPlanGuid);
        Assert.Equal("Balanced", state.PreviousPowerPlanName);
        Assert.Equal(High.Id, state.AppliedPowerPlanGuid);
        Assert.Equal(new[] { "SysMain", "WSearch" }, state.PausedServices);
        Assert.NotNull(state.ActivatedAt);

        // The same data is on disk.
        var onDisk = _stateStore.Load(out _);
        Assert.True(onDisk.IsActive);
        Assert.Equal(Balanced.Id, onDisk.PreviousPowerPlanGuid);
        Assert.Equal(new[] { "SysMain", "WSearch" }, onDisk.PausedServices);

        Assert.Contains(_logs, l => l.Level == LogLevel.Success && l.Message.Contains("Closed Google Chrome"));
        Assert.Contains(_logs, l => l.Level == LogLevel.Success && l.Message.Contains("Paused service"));
    }

    [Fact]
    public void Restore_RevertsPlanAndServices_AndClearsBackup()
    {
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();
        engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        var result = engine.Restore();

        Assert.True(result.FullyRestored);
        Assert.Equal(2, result.ServicesResumed);
        Assert.True(result.PowerPlanRestored);
        Assert.Equal(0, result.ItemsLeft);
        Assert.Equal("Balanced", _power.Active!.Name);
        Assert.Contains("SysMain", _services.Running);
        Assert.Contains("WSearch", _services.Running);

        var state = engine.GetState();
        Assert.False(state.IsActive);
        Assert.False(state.HasPendingRestore);
        Assert.Null(state.PreviousPowerPlanGuid);
        Assert.Empty(state.PausedServices);
        Assert.NotNull(state.LastRestoredAt);

        var onDisk = _stateStore.Load(out _);
        Assert.False(onDisk.HasPendingRestore);
    }

    [Fact]
    public void Restore_WhenNothingActive_IsANoOp()
    {
        var engine = CreateEngine();
        var result = engine.Restore();

        Assert.True(result.FullyRestored);
        Assert.Equal(0, _power.SetCalls);
        Assert.Empty(_services.StartCalls);
        Assert.False(_power.Active != Balanced);
    }

    [Fact]
    public void Activate_ThenRestore_WithNoBoostPlan_KeepsCurrentPlan()
    {
        _power.Boost = null;
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();

        var result = engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        Assert.False(result.PowerPlanSwitched);
        Assert.Equal("Balanced", result.PowerPlanName);
        Assert.Equal("Balanced", _power.Active!.Name);
        Assert.Equal(0, _power.SetCalls);
        Assert.Null(engine.GetState().PreviousPowerPlanGuid);
        Assert.Equal(2, result.ServicesPaused);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("No High Performance"));

        var restore = engine.Restore();
        Assert.True(restore.FullyRestored);
        Assert.Equal("Balanced", _power.Active!.Name);
    }

    [Fact]
    public void Activate_WhenPlanSwitchFails_ContinuesWithoutPlanBackup()
    {
        _power.FailSet = true;
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();

        var result = engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        Assert.False(result.PowerPlanSwitched);
        Assert.Equal("Balanced", _power.Active!.Name);
        Assert.Equal(2, result.ServicesPaused);
        Assert.Null(engine.GetState().PreviousPowerPlanGuid);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Could not switch the power plan"));
    }

    [Fact]
    public void Activate_WhenServiceStopFails_RemovesItFromBackup_AndContinues()
    {
        _services.FailingStops.Add("WSearch");
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();

        var result = engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        Assert.Equal(1, result.ServicesPaused);
        var afterStopFailure = engine.GetState();
        Assert.Equal(new[] { "SysMain" }, afterStopFailure.PausedServices);
        Assert.Contains("WSearch", _services.Running);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Could not pause service WSearch"));
        Assert.Equal(1, result.AppsClosed); // ms-teams.exe
        Assert.Equal(1, _memory.CleanCalls);
    }

    [Fact]
    public void PartialRestoreFailure_KeepsBackup_AndRetryFinishes()
    {
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();
        engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        _services.FailingStarts.Add("WSearch");
        _power.FailSet = true;

        var first = engine.Restore();
        Assert.False(first.FullyRestored);
        Assert.Equal(2, first.ItemsLeft); // WSearch + power plan
        Assert.False(engine.IsActive);
        Assert.True(engine.HasPendingRestore);

        var state = engine.GetState();
        Assert.Equal(new[] { "WSearch" }, state.PausedServices);
        Assert.Equal(Balanced.Id, state.PreviousPowerPlanGuid);

        // A fresh engine (app restart) recovers from the saved backup.
        _services.FailingStarts.Clear();
        _power.FailSet = false;
        var restored = CreateEngine();
        Assert.True(restored.HasPendingRestore);

        var second = restored.Restore();
        Assert.True(second.FullyRestored);
        Assert.Equal("Balanced", _power.Active!.Name);
        Assert.Contains("WSearch", _services.Running);
        Assert.False(restored.HasPendingRestore);
        Assert.False(_stateStore.Load(out _).HasPendingRestore);
    }

    [Fact]
    public void CrashRecovery_RestoresPlanAndServicesFromBackup()
    {
        // Simulate a session that was killed without restoring.
        var crashed = new StateBackup
        {
            IsActive = true,
            ActivatedAt = DateTimeOffset.Now.AddMinutes(-30),
            PreviousPowerPlanGuid = Balanced.Id,
            PreviousPowerPlanName = "Balanced",
            AppliedPowerPlanGuid = High.Id,
            AppliedPowerPlanName = "High performance",
            PausedServices = new List<string> { "SysMain", "WSearch" },
        };
        _power.Active = High;
        _services.Running.Clear();

        var engine = CreateEngine(crashed);
        Assert.True(engine.IsActive);
        Assert.True(engine.HasPendingRestore);

        var result = engine.Restore(emergency: true);

        Assert.True(result.FullyRestored);
        Assert.Equal("Balanced", _power.Active!.Name);
        Assert.Contains("SysMain", _services.Running);
        Assert.Contains("WSearch", _services.Running);
        Assert.False(engine.IsActive);
        Assert.False(engine.HasPendingRestore);
        Assert.Contains(_logs, l => l.Level == LogLevel.Success && l.Message.Contains("Emergency restore complete"));
    }

    [Fact]
    public void Activate_WithLeftoverPendingRestore_RestoresFirst()
    {
        var leftover = new StateBackup
        {
            IsActive = false,
            PreviousPowerPlanGuid = Balanced.Id,
            PreviousPowerPlanName = "Balanced",
            PausedServices = new List<string> { "SysMain" },
        };
        _power.Active = High;
        _services.Running.Clear();

        var engine = CreateEngine(leftover);
        var settings = AppSettings.CreateDefault();

        var result = engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        // Previous leftovers were restored (Balanced active again) before the new session started.
        Assert.Equal(2, _power.SetCalls); // High -> Balanced, then Balanced -> High
        Assert.Equal("High performance", _power.Active!.Name);
        Assert.Equal(1, result.ServicesPaused); // SysMain is running again after the leftover restore
        Assert.True(engine.IsActive);
        var state = engine.GetState();
        Assert.Equal(Balanced.Id, state.PreviousPowerPlanGuid);
        Assert.Equal(new[] { "SysMain" }, state.PausedServices);
    }

    [Fact]
    public void AutoStartedFlags_AreStoredAndClearedOnRestore()
    {
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();

        engine.Activate(settings.CloseApps, EnabledWhitelist(settings), new[] { "cs2.exe" }, autoStarted: true, autoStartedBy: "cs2.exe");

        var state = engine.GetState();
        Assert.True(state.IsActive);
        Assert.True(state.AutoStarted);
        Assert.Equal("cs2.exe", state.AutoStartedBy);

        engine.Restore();
        state = engine.GetState();
        Assert.False(state.IsActive);
        Assert.False(state.AutoStarted);
        Assert.Null(state.AutoStartedBy);
    }

    [Fact]
    public void BuildPreview_ListsExactChanges_AndChangesNothing()
    {
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();
        var closeApps = settings.CloseApps.Concat(new[] { "chrome.exe", "steam.exe" }).ToList();

        var plan = engine.BuildPreview(closeApps, EnabledWhitelist(settings), Array.Empty<string>());

        Assert.Equal("Balanced", plan.CurrentPowerPlanName);
        Assert.Equal("High performance", plan.TargetPowerPlanName);
        Assert.True(plan.PowerPlanWillSwitch);
        Assert.Equal(2, plan.ServicesToPause.Count);
        Assert.Contains(plan.ServicesToPause, s => s.Name == "SysMain");
        Assert.Contains(plan.ServicesToPause, s => s.Name == "WSearch" && s.DisplayName == "Windows Search");

        // chrome.exe (2 instances, 1500 MB) and ms-teams.exe (1 instance) will close.
        Assert.Equal(2, plan.AppsToClose.Count);
        var chrome = plan.AppsToClose.Single(a => a.ExeName == "chrome.exe");
        Assert.Equal(2, chrome.Instances);
        Assert.Equal(1500, chrome.RamMb, 3);
        Assert.Contains("ms-teams.exe", plan.AppsToClose.Select(a => a.ExeName));

        // steam.exe is checked to close but is whitelisted, so it is listed as skipped.
        Assert.Contains("steam.exe", plan.ProtectedSkippedApps);

        // Trimmable = candidates (7) minus skipped (explorer, anti-cheat, GPU driver, this app, PID 4) = 2 (chrome, steam).
        Assert.Equal(2, plan.ProcessesToTrim);

        // Nothing was changed.
        Assert.Equal(0, _power.SetCalls);
        Assert.Empty(_services.StopCalls);
        Assert.Empty(_closer.ClosedNames);
        Assert.Equal(0, _memory.CleanCalls);
        Assert.False(engine.IsActive);
        Assert.False(File.Exists(_statePath) && engine.HasPendingRestore);
    }

    [Fact]
    public void BuildPreview_WhenPlanAlreadyActive_ReportsNoSwitch()
    {
        _power.Active = High;
        var engine = CreateEngine();

        var plan = engine.BuildPreview(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal("High performance", plan.CurrentPowerPlanName);
        Assert.Equal("High performance", plan.TargetPowerPlanName);
        Assert.False(plan.PowerPlanWillSwitch);
        Assert.Empty(plan.AppsToClose);
        Assert.Equal(2, plan.ServicesToPause.Count); // SysMain and WSearch are running in the fake
    }

    [Fact]
    public void CloseFailure_IsLoggedAndDoesNotStopOtherSteps()
    {
        _closer.Results["chrome.exe"] = new CloseResult("chrome.exe", "Google Chrome", 0, 0, false, "Access is denied");
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();
        var closeApps = settings.CloseApps.Concat(new[] { "chrome.exe" }).ToList();

        var result = engine.Activate(closeApps, EnabledWhitelist(settings), Array.Empty<string>());

        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("Could not close Google Chrome") && l.Message.Contains("Access is denied"));
        Assert.Contains("ms-teams.exe", _closer.ClosedNames);
        Assert.Equal(1, result.AppsClosed);
        Assert.Equal(1, _memory.CleanCalls);
        Assert.True(engine.IsActive);
    }

    [Fact]
    public void CleanMemory_TrimsAndLogsBeforeAfter()
    {
        var engine = CreateEngine();
        var result = engine.CleanMemory(Array.Empty<string>(), Array.Empty<string>());

        Assert.Equal(8000, result.BeforeFreeMb);
        Assert.Equal(8900, result.AfterFreeMb);
        Assert.Equal(900, result.FreedMb);
        Assert.Equal(2, result.ProcessesTrimmed);
        Assert.Contains(_logs, l => l.Level == LogLevel.Success && l.Message.Contains("8,000 MB") && l.Message.Contains("8,900 MB"));
    }

    [Fact]
    public void CleanMemory_SkipsGameFromMonitoredList()
    {
        _memory.ExtraCandidates.Add((700, "cs2.exe"));
        var engine = CreateEngine();

        var withGame = engine.CleanMemory(Array.Empty<string>(), new[] { "cs2.exe" });
        Assert.Contains(_memory.SkippedCandidates, c => c.Name == "cs2.exe");
        Assert.Equal(2, withGame.ProcessesTrimmed);

        var withoutGame = engine.CleanMemory(Array.Empty<string>(), Array.Empty<string>());
        Assert.Equal(3, withoutGame.ProcessesTrimmed);
    }

    [Fact]
    public void Restore_WhenPreviousPlanWasDeleted_KeepsCurrentPlanAndCompletes()
    {
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();
        engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        // Remove Balanced from the available plans (as if the user deleted it with powercfg).
        _power.Plans.RemoveAll(p => p.Id == Balanced.Id);
        _power.Active = High;

        var result = engine.Restore();

        Assert.True(result.FullyRestored);
        Assert.Equal("High performance", _power.Active!.Name);
        Assert.False(engine.HasPendingRestore);
        Assert.Contains(_logs, l => l.Level == LogLevel.Warning && l.Message.Contains("no longer available"));
    }

    [Fact]
    public void Activate_WhenPendingRestoreStillFails_AbortsAndKeepsBackup()
    {
        // A previous restore left WSearch paused and the power plan unrestored, and both still fail.
        var leftover = new StateBackup
        {
            IsActive = false,
            PreviousPowerPlanGuid = Balanced.Id,
            PreviousPowerPlanName = "Balanced",
            AppliedPowerPlanGuid = High.Id,
            AppliedPowerPlanName = "High performance",
            PausedServices = new List<string> { "WSearch" },
        };
        _power.Active = High;
        _services.Running.Clear();
        _services.FailingStarts.Add("WSearch");
        _power.FailSet = true;

        var engine = CreateEngine(leftover);
        var settings = AppSettings.CreateDefault();

        var result = engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());

        // Game Mode must not hide the unfinished restore behind a new session.
        Assert.False(result.Started);
        Assert.False(engine.IsActive);
        Assert.True(engine.HasPendingRestore);
        var state = engine.GetState();
        Assert.Equal(Balanced.Id, state.PreviousPowerPlanGuid);
        Assert.Equal(new[] { "WSearch" }, state.PausedServices);
        Assert.Equal("High performance", _power.Active!.Name);
        Assert.Empty(_closer.ClosedNames);
        Assert.Equal(0, _memory.CleanCalls);
        Assert.Contains(_logs, l => l.Level == LogLevel.Error && l.Message.Contains("was not started because the earlier restore could not finish"));

        // Once the underlying problem is fixed, the normal Restore finishes the job and the backup is clean.
        _services.FailingStarts.Clear();
        _power.FailSet = false;
        var restored = engine.Restore();
        Assert.True(restored.FullyRestored);
        Assert.Equal("Balanced", _power.Active!.Name);
        Assert.Contains("WSearch", _services.Running);
        Assert.False(engine.HasPendingRestore);
        Assert.False(_stateStore.Load(out _).HasPendingRestore);

        // And now a new Game Mode session can start normally.
        var second = engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());
        Assert.True(second.Started);
        Assert.True(engine.IsActive);
    }

    [Fact]
    public void SuccessfulActivation_ReportsStarted()
    {
        var engine = CreateEngine();
        var settings = AppSettings.CreateDefault();
        var result = engine.Activate(settings.CloseApps, EnabledWhitelist(settings), Array.Empty<string>());
        Assert.True(result.Started);
        Assert.True(engine.IsActive);
    }
}
