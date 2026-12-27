using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace GameOptimizer.Core;

/// <summary>
/// Reads GPU load, dedicated VRAM usage and GPU temperature from the standard Windows
/// performance counters. Returns unavailable values when a PC or driver has no such counters.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsGpuSampler : IDisposable
{
    private readonly List<PerformanceCounter> _engineCounters = new();
    private readonly List<PerformanceCounter> _memoryCounters = new();
    private int _refreshCountdown;
    private long _vramTotalMb;

    public void Sample(out double usagePercent, out long vramUsedMb, out long vramTotalMb)
    {
        usagePercent = -1;
        vramUsedMb = 0;
        vramTotalMb = 0;
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            if (_refreshCountdown <= 0)
            {
                Refresh();
                _refreshCountdown = 15;
            }

            _refreshCountdown--;

            if (_engineCounters.Count > 0)
            {
                double sum = 0;
                foreach (var counter in _engineCounters)
                {
                    try
                    {
                        sum += counter.NextValue();
                    }
                    catch
                    {
                        // An engine instance went away (the game closed).
                    }
                }

                usagePercent = Math.Clamp(sum, 0, 100);
            }

            if (_memoryCounters.Count > 0)
            {
                double sumBytes = 0;
                foreach (var counter in _memoryCounters)
                {
                    try
                    {
                        sumBytes += counter.NextValue();
                    }
                    catch
                    {
                        // An adapter instance went away.
                    }
                }

                vramUsedMb = (long)Math.Max(0, sumBytes / (1024.0 * 1024.0));
                vramTotalMb = _vramTotalMb;
            }
        }
        catch
        {
            // Keep the "unavailable" values.
        }
    }

    public void Dispose()
    {
        DisposeList(_engineCounters);
        DisposeList(_memoryCounters);
    }

    private void Refresh()
    {
        try
        {
            DisposeList(_engineCounters);
            if (SafeCategoryExists("GPU Engine"))
            {
                var category = new PerformanceCounterCategory("GPU Engine");
                foreach (var instance in SafeInstances(category))
                {
                    if (!instance.Contains("_engtype_", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    try
                    {
                        _engineCounters.Add(new PerformanceCounter("GPU Engine", "Utilization Percentage", instance, true));
                    }
                    catch
                    {
                        // Skip instances that cannot be created.
                    }
                }
            }

            DisposeList(_memoryCounters);
            if (SafeCategoryExists("GPU Adapter Memory"))
            {
                var category = new PerformanceCounterCategory("GPU Adapter Memory");
                foreach (var instance in SafeInstances(category))
                {
                    try
                    {
                        _memoryCounters.Add(new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", instance, true));
                    }
                    catch
                    {
                        // Skip instances that cannot be created.
                    }
                }
            }

            if (_vramTotalMb <= 0)
            {
                _vramTotalMb = ReadVramTotalMb();
            }
        }
        catch
        {
            // Counters are optional. The stats header shows a dash when they are missing.
        }
    }

    private static bool SafeCategoryExists(string name)
    {
        try
        {
            return PerformanceCounterCategory.Exists(name);
        }
        catch
        {
            return false;
        }
    }

    private static string[] SafeInstances(PerformanceCounterCategory category)
    {
        try
        {
            return category.GetInstanceNames();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static void DisposeList(List<PerformanceCounter> counters)
    {
        foreach (var counter in counters)
        {
            try
            {
                counter.Dispose();
            }
            catch
            {
                // Best effort.
            }
        }

        counters.Clear();
    }

    private static long ReadVramTotalMb()
    {
        try
        {
            using var baseKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (baseKey == null)
            {
                return 0;
            }

            foreach (var name in baseKey.GetSubKeyNames())
            {
                if (name.Length != 4 || name.Any(c => c < '0' || c > '9'))
                {
                    continue;
                }

                try
                {
                    using var adapter = baseKey.OpenSubKey(name);
                    var value = adapter?.GetValue("HardwareInformation.qwMemorySize");
                    long bytes = 0;
                    switch (value)
                    {
                        case long l:
                            bytes = l;
                            break;
                        case int i:
                            bytes = (uint)i;
                            break;
                        case byte[] data when data.Length >= 8:
                            bytes = BitConverter.ToInt64(data, 0);
                            break;
                    }

                    if (bytes > 0)
                    {
                        return bytes / (1024L * 1024L);
                    }
                }
                catch
                {
                    // Try the next adapter entry.
                }
            }
        }
        catch
        {
            // Unknown VRAM size.
        }

        return 0;
    }
}
