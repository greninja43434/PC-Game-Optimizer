using System.Diagnostics;
using System.Runtime.Versioning;

namespace GameOptimizer.Core;

/// <summary>Closes user-selected applications. Top-level windows are asked to close first; leftovers are terminated.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProcessCloser : IProcessCloser
{
    public CloseResult Close(string exeName, IReadOnlyList<int> pids)
    {
        var display = exeName;
        var ramByPid = new Dictionary<int, double>();
        var alive = new List<int>();

        foreach (var pid in pids.Distinct())
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                if (process.HasExited)
                {
                    continue;
                }

                alive.Add(pid);
                try
                {
                    ramByPid[pid] = process.WorkingSet64 / (1024.0 * 1024.0);
                }
                catch
                {
                    ramByPid[pid] = 0;
                }

                var friendly = TryGetDisplayName(process);
                if (!string.IsNullOrWhiteSpace(friendly))
                {
                    display = friendly;
                }
            }
            catch
            {
                // The process exited between listing and closing.
            }
        }

        if (alive.Count == 0)
        {
            return new CloseResult(exeName, display, 0, 0, true);
        }

        // Step 1: polite close for apps that own a window.
        var asked = false;
        foreach (var pid in alive)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                if (!process.HasExited && process.MainWindowHandle != IntPtr.Zero && process.CloseMainWindow())
                {
                    asked = true;
                }
            }
            catch
            {
                // Ignore apps without a message loop or without permission to post a close message.
            }
        }

        if (asked)
        {
            WaitUntil(() => alive.All(pid => !IsAlive(pid)), TimeSpan.FromMilliseconds(2500));
        }

        // Step 2: terminate whatever is left (background apps, tray apps, apps ignoring the close request).
        string? lastError = null;
        foreach (var pid in alive)
        {
            if (!IsAlive(pid))
            {
                continue;
            }

            try
            {
                using var process = Process.GetProcessById(pid);
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                lastError ??= ex.Message;
            }
        }

        WaitUntil(() => alive.All(pid => !IsAlive(pid)), TimeSpan.FromMilliseconds(1500));

        var closed = 0;
        double ramFreed = 0;
        foreach (var pid in alive)
        {
            if (!IsAlive(pid))
            {
                closed++;
                ramFreed += ramByPid.TryGetValue(pid, out var ram) ? ram : 0;
            }
        }

        var success = alive.All(pid => !IsAlive(pid));
        return success
            ? new CloseResult(exeName, display, closed, ramFreed, true)
            : new CloseResult(exeName, display, closed, ramFreed, false, lastError ?? "The app is still running (access denied).");
    }

    private static string? TryGetDisplayName(Process process)
    {
        try
        {
            var description = process.MainModule?.FileVersionInfo?.FileDescription;
            return string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static bool IsAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static void WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            if (condition())
            {
                return;
            }

            Thread.Sleep(100);
        }
    }
}

/// <summary>Trims working sets of background processes with EmptyWorkingSet / SetProcessWorkingSetSize.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsMemoryCleaner : IMemoryCleaner
{
    public int CountTrimmable(Func<int, string, bool> shouldSkip)
    {
        var count = 0;
        if (!OperatingSystem.IsWindows())
        {
            return 0;
        }

        foreach (var candidate in EnumerateCandidates())
        {
            if (shouldSkip(candidate.Pid, candidate.Name))
            {
                continue;
            }

            var handle = NativeMethods.OpenProcess(
                NativeMethods.ProcessQueryLimitedInformation | NativeMethods.ProcessSetQuota, false, candidate.Pid);
            if (handle == IntPtr.Zero)
            {
                continue;
            }

            NativeMethods.CloseHandle(handle);
            count++;
        }

        return count;
    }

    public MemoryCleanResult Clean(Func<int, string, bool> shouldSkip)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new MemoryCleanResult(0, 0, 0, 0);
        }

        var before = SystemMetrics.GetFreePhysicalMb();
        var trimmed = 0;

        foreach (var candidate in EnumerateCandidates())
        {
            if (shouldSkip(candidate.Pid, candidate.Name))
            {
                continue;
            }

            var handle = NativeMethods.OpenProcess(
                NativeMethods.ProcessQueryLimitedInformation | NativeMethods.ProcessSetQuota, false, candidate.Pid);
            if (handle == IntPtr.Zero)
            {
                continue;
            }

            try
            {
                var ok = NativeMethods.EmptyWorkingSet(handle);
                if (!ok)
                {
                    ok = NativeMethods.SetProcessWorkingSetSize(handle, new IntPtr(-1), new IntPtr(-1));
                }

                if (ok)
                {
                    trimmed++;
                }
            }
            catch
            {
                // One inaccessible process never stops the cleaner.
            }
            finally
            {
                NativeMethods.CloseHandle(handle);
            }
        }

        var after = SystemMetrics.GetFreePhysicalMb();
        return new MemoryCleanResult(before, after, after - before, trimmed);
    }

    private static List<(int Pid, string Name)> EnumerateCandidates()
    {
        var list = new List<(int, string)>();
        try
        {
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    if (process.Id <= 4)
                    {
                        continue;
                    }

                    var name = ProcessNameRules.Normalize(process.ProcessName);
                    if (name != null)
                    {
                        list.Add((process.Id, name));
                    }
                }
                catch
                {
                    // Skip processes that exit during enumeration.
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            // Return what was collected.
        }

        return list;
    }
}

/// <summary>Lists running processes in the current user session, used for Game Mode planning.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProcessCatalog : IProcessCatalog
{
    public IReadOnlyList<ProcessSnapshot> GetUserProcesses()
    {
        var list = new List<ProcessSnapshot>();
        if (!OperatingSystem.IsWindows())
        {
            return list;
        }

        var session = -1;
        try
        {
            using var self = Process.GetCurrentProcess();
            session = self.SessionId;
        }
        catch
        {
            // If the session cannot be read, fall back to all accessible processes.
        }

        try
        {
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    if (process.Id <= 4)
                    {
                        continue;
                    }

                    if (session >= 0 && process.SessionId != session)
                    {
                        continue;
                    }

                    var name = ProcessNameRules.Normalize(process.ProcessName);
                    if (name == null)
                    {
                        continue;
                    }

                    double ram;
                    try
                    {
                        ram = process.WorkingSet64 / (1024.0 * 1024.0);
                    }
                    catch
                    {
                        ram = 0;
                    }

                    list.Add(new ProcessSnapshot(process.Id, name, ram, 0));
                }
                catch
                {
                    // Skip processes that exit or deny access during enumeration.
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            // Return what was collected.
        }

        return list;
    }
}
