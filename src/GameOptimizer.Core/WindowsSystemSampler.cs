using System.Diagnostics;
using System.Runtime.Versioning;

namespace GameOptimizer.Core;

/// <summary>One low-cost sample of system-wide and per-process usage.</summary>
public sealed class LiveSnapshot
{
    public double CpuPercent { get; init; }
    public long TotalMemoryMb { get; init; }
    public long UsedMemoryMb { get; init; }
    public long FreeMemoryMb { get; init; }

    /// <summary>GPU load in percent, or -1 when no GPU counters are available.</summary>
    public double GpuPercent { get; init; } = -1;
    public long VramUsedMb { get; init; }
    public long VramTotalMb { get; init; }
    public IReadOnlyList<ProcessSnapshot> Processes { get; init; } = Array.Empty<ProcessSnapshot>();
    public IReadOnlySet<string> AllProcessNames { get; init; } = new HashSet<string>();
}

/// <summary>
/// Samples CPU, memory and per-process usage. Keeps only the previous sample in memory,
/// so a 2-second poll stays cheap. Call it from one thread at a time (for example inside Task.Run).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSystemSampler
{
    private readonly int _cores = Math.Max(1, Environment.ProcessorCount);
    private readonly Dictionary<int, (double CpuSeconds, string Name)> _previousProcessCpu = new();
    private readonly WindowsGpuSampler _gpu = new();

    private ulong _previousIdle;
    private ulong _previousKernel;
    private ulong _previousUser;
    private bool _hasCpuBaseline;
    private long _previousTimestamp;

    public LiveSnapshot Sample()
    {
        if (!OperatingSystem.IsWindows())
        {
            return new LiveSnapshot();
        }

        var elapsedSeconds = 0.0;
        var timestamp = Stopwatch.GetTimestamp();
        if (_previousTimestamp != 0)
        {
            elapsedSeconds = (timestamp - _previousTimestamp) / (double)Stopwatch.Frequency;
        }

        _previousTimestamp = timestamp;

        var systemCpu = SampleSystemCpu();
        var memory = SystemMetrics.GetMemory();
        var session = -1;
        try
        {
            using var self = Process.GetCurrentProcess();
            session = self.SessionId;
        }
        catch
        {
            // Fall back to all accessible processes.
        }

        var rows = new List<ProcessSnapshot>();
        var currentCpu = new Dictionary<int, (double CpuSeconds, string Name)>();
        var allNames = new HashSet<string>(StringComparer.Ordinal);

        try
        {
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    var name = ProcessNameRules.Normalize(process.ProcessName);
                    if (name == null)
                    {
                        continue;
                    }

                    allNames.Add(name);
                    if (process.Id <= 4)
                    {
                        continue;
                    }

                    int processSession;
                    try
                    {
                        processSession = process.SessionId;
                    }
                    catch
                    {
                        continue;
                    }

                    if (session >= 0 && processSession != session)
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

                    double cpuSeconds;
                    try
                    {
                        cpuSeconds = process.TotalProcessorTime.TotalSeconds;
                    }
                    catch
                    {
                        continue;
                    }

                    currentCpu[process.Id] = (cpuSeconds, name);

                    var cpuPercent = 0.0;
                    if (elapsedSeconds > 0.05
                        && _previousProcessCpu.TryGetValue(process.Id, out var previous)
                        && string.Equals(previous.Name, name, StringComparison.Ordinal))
                    {
                        var delta = cpuSeconds - previous.CpuSeconds;
                        if (delta > 0)
                        {
                            cpuPercent = Math.Clamp(delta / (elapsedSeconds * _cores) * 100.0, 0, 100);
                        }
                    }

                    rows.Add(new ProcessSnapshot(process.Id, name, ram, cpuPercent));
                }
                catch
                {
                    // Processes come and go during enumeration.
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            // Return the partial snapshot.
        }

        _previousProcessCpu.Clear();
        foreach (var pair in currentCpu)
        {
            _previousProcessCpu[pair.Key] = pair.Value;
        }

        _gpu.Sample(out var gpuPercent, out var vramUsedMb, out var vramTotalMb);

        return new LiveSnapshot
        {
            CpuPercent = systemCpu,
            TotalMemoryMb = memory.TotalMb,
            UsedMemoryMb = memory.UsedMb,
            FreeMemoryMb = memory.FreeMb,
            GpuPercent = gpuPercent,
            VramUsedMb = vramUsedMb,
            VramTotalMb = vramTotalMb,
            Processes = rows,
            AllProcessNames = allNames,
        };
    }

    private double SampleSystemCpu()
    {
        if (!NativeMethods.GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            return 0;
        }

        var idle = ToUInt64(idleTime);
        var kernel = ToUInt64(kernelTime);
        var user = ToUInt64(userTime);

        var usage = 0.0;
        if (_hasCpuBaseline)
        {
            var idleDelta = idle >= _previousIdle ? idle - _previousIdle : 0;
            var kernelDelta = kernel >= _previousKernel ? kernel - _previousKernel : 0;
            var userDelta = user >= _previousUser ? user - _previousUser : 0;
            var total = kernelDelta + userDelta; // Kernel time includes idle time.
            if (total > 0)
            {
                usage = Math.Clamp((total - idleDelta) * 100.0 / total, 0, 100);
            }
        }

        _previousIdle = idle;
        _previousKernel = kernel;
        _previousUser = user;
        _hasCpuBaseline = true;
        return usage;
    }

    private static ulong ToUInt64(NativeMethods.FILETIME time)
    {
        return ((ulong)time.HighDateTime << 32) | time.LowDateTime;
    }
}
