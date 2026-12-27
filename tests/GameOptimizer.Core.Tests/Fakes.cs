using GameOptimizer.Core;

namespace GameOptimizer.Core.Tests;

internal sealed class FakePowerPlanService : IPowerPlanService
{
    public PowerPlan? Active { get; set; } = new(Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e"), "Balanced");
    public PowerPlan? Boost { get; set; } = new(Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), "High performance");
    public List<PowerPlan> Plans { get; } = new();
    public bool FailSet { get; set; }
    public string? FailMessage { get; set; } = "access denied";
    public Action<Guid>? OnSetActive { get; set; }
    public int SetCalls { get; private set; }

    public FakePowerPlanService()
    {
        if (Active != null)
        {
            Plans.Add(Active);
        }
    }

    public PowerPlan? GetActivePlan() => Active;

    public PowerPlan? FindBoostPlan() => Boost;

    public PowerPlan? FindPlan(Guid id)
    {
        return Plans.FirstOrDefault(p => p.Id == id)
               ?? (Active?.Id == id ? Active : null);
    }

    public bool TrySetActive(Guid planId, out string? error)
    {
        SetCalls++;
        OnSetActive?.Invoke(planId);
        if (FailSet)
        {
            error = FailMessage;
            return false;
        }

        var plan = FindPlan(planId);
        if (plan == null)
        {
            error = "plan not found";
            return false;
        }

        Active = plan;
        if (!Plans.Any(p => p.Id == plan.Id))
        {
            Plans.Add(plan);
        }

        error = null;
        return true;
    }
}

internal sealed class FakeServiceManager : IServiceManager
{
    public List<string> Targets { get; } = new() { "SysMain", "WSearch", "wuauserv" };
    public HashSet<string> Running { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> FailingStops { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> FailingStarts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> DisplayNames { get; } = new()
    {
        ["SysMain"] = "SysMain",
        ["WSearch"] = "Windows Search",
        ["wuauserv"] = "Windows Update",
    };

    public List<string> StopCalls { get; } = new();
    public List<string> StartCalls { get; } = new();
    public Action<string>? OnStop { get; set; }

    public IReadOnlyList<string> TargetServiceNames => Targets;

    public IReadOnlyList<ServiceInfo> GetRunningTargets()
    {
        return Targets.Where(t => Running.Contains(t))
            .Select(t => new ServiceInfo(t, DisplayNames.TryGetValue(t, out var d) ? d : t))
            .ToList();
    }

    public ServiceStopResult Stop(string serviceName)
    {
        StopCalls.Add(serviceName);
        OnStop?.Invoke(serviceName);
        var display = DisplayNames.TryGetValue(serviceName, out var d) ? d : serviceName;
        if (!Targets.Contains(serviceName, StringComparer.OrdinalIgnoreCase))
        {
            return new ServiceStopResult(ServiceStopOutcome.NotFound, display);
        }

        if (!Running.Contains(serviceName))
        {
            return new ServiceStopResult(ServiceStopOutcome.AlreadyStopped, display);
        }

        if (FailingStops.Contains(serviceName))
        {
            return new ServiceStopResult(ServiceStopOutcome.Failed, display, "Access is denied");
        }

        Running.Remove(serviceName);
        return new ServiceStopResult(ServiceStopOutcome.Stopped, display);
    }

    public ServiceStartResult Start(string serviceName)
    {
        StartCalls.Add(serviceName);
        if (!Targets.Contains(serviceName, StringComparer.OrdinalIgnoreCase))
        {
            return new ServiceStartResult(ServiceStartOutcome.NotFound);
        }

        if (Running.Contains(serviceName))
        {
            return new ServiceStartResult(ServiceStartOutcome.AlreadyRunning);
        }

        if (FailingStarts.Contains(serviceName))
        {
            return new ServiceStartResult(ServiceStartOutcome.Failed, "The service did not respond");
        }

        Running.Add(serviceName);
        return new ServiceStartResult(ServiceStartOutcome.Started);
    }
}

internal sealed class FakeProcessCloser : IProcessCloser
{
    public Dictionary<string, CloseResult> Results { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> ClosedNames { get; } = new();
    public List<int> ClosedPids { get; } = new();

    public CloseResult Close(string exeName, IReadOnlyList<int> pids)
    {
        ClosedNames.Add(exeName);
        ClosedPids.AddRange(pids);
        if (Results.TryGetValue(exeName, out var result))
        {
            return result;
        }

        return new CloseResult(exeName, exeName, pids.Count, pids.Count * 100.0, true);
    }
}

internal sealed class FakeMemoryCleaner : IMemoryCleaner
{
    public long Before { get; set; } = 8000;
    public long After { get; set; } = 8900;
    public List<(int Pid, string Name)> CleanedCandidates { get; } = new();
    public List<(int Pid, string Name)> SkippedCandidates { get; } = new();
    public List<(int Pid, string Name)> ExtraCandidates { get; } = new();
    public int CleanCalls { get; private set; }

    public int CountTrimmable(Func<int, string, bool> shouldSkip)
    {
        var count = 0;
        foreach (var candidate in Candidates())
        {
            if (shouldSkip(candidate.Pid, candidate.Name))
            {
                SkippedCandidates.Add(candidate);
            }
            else
            {
                count++;
            }
        }

        return count;
    }

    public MemoryCleanResult Clean(Func<int, string, bool> shouldSkip)
    {
        CleanCalls++;
        CleanedCandidates.Clear();
        SkippedCandidates.Clear();
        foreach (var candidate in Candidates())
        {
            if (shouldSkip(candidate.Pid, candidate.Name))
            {
                SkippedCandidates.Add(candidate);
            }
            else
            {
                CleanedCandidates.Add(candidate);
            }
        }

        return new MemoryCleanResult(Before, After, After - Before, CleanedCandidates.Count);
    }

    private IEnumerable<(int Pid, string Name)> Candidates()
    {
        yield return (100, "chrome.exe");
        yield return (200, "explorer.exe");
        yield return (300, "easyanticheat.exe");
        yield return (400, "nvcontainer.exe");
        yield return (500, "gameoptimizer.exe");
        yield return (600, "steam.exe");
        yield return (4, "system.exe");
        foreach (var extra in ExtraCandidates)
        {
            yield return extra;
        }
    }
}

internal sealed class FakeProcessCatalog : IProcessCatalog
{
    public List<ProcessSnapshot> Processes { get; } = new();

    public IReadOnlyList<ProcessSnapshot> GetUserProcesses() => Processes.ToList();
}
