using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GameOptimizer.Core;

/// <summary>Win32 functions used by the optional boost features.</summary>
internal static class BoostNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PROCESS_POWER_THROTTLING_STATE info, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetProcessAffinityMask(IntPtr process, out IntPtr processMask, out IntPtr systemMask);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetProcessAffinityMask(IntPtr process, IntPtr processMask);

    [DllImport("ntdll.dll")]
    internal static extern int NtSuspendProcess(IntPtr process);

    [DllImport("ntdll.dll")]
    internal static extern int NtResumeProcess(IntPtr process);

    [DllImport("ntdll.dll")]
    internal static extern int RtlAdjustPrivilege(int privilege, [MarshalAs(UnmanagedType.Bool)] bool enable, [MarshalAs(UnmanagedType.Bool)] bool currentThread, [MarshalAs(UnmanagedType.Bool)] out bool wasEnabled);

    [DllImport("ntdll.dll")]
    internal static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

    [DllImport("ntdll.dll")]
    internal static extern int NtSetTimerResolution(uint desiredResolution, [MarshalAs(UnmanagedType.Bool)] bool setResolution, out uint currentResolution);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SystemParametersInfo(uint action, uint param, [In, Out] int[] values, uint winIni);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DeviceIoControl(IntPtr device, uint ioctl, byte[]? inBuffer, int inSize, byte[] outBuffer, int outSize, out int returned, IntPtr overlapped);
}

/// <summary>Runs a short PowerShell script without a window and returns its text output.</summary>
internal static class PowerShellRunner
{
    public static bool TryRun(string script, out string output, out string? error)
    {
        output = string.Empty;
        error = null;
        try
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; " + script));
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using var process = Process.Start(psi);
            if (process == null)
            {
                error = "PowerShell could not be started.";
                return false;
            }

            var errorTask = process.StandardError.ReadToEndAsync();
            output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(25000))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Best effort.
                }

                error = "The command took too long.";
                return false;
            }

            var errorText = string.Empty;
            try
            {
                if (errorTask.Wait(1500))
                {
                    errorText = errorTask.Result;
                }
            }
            catch
            {
                // Ignore stderr read problems.
            }

            if (process.ExitCode != 0)
            {
                var message = errorText.Trim();
                error = string.IsNullOrEmpty(message) ? $"The command failed (exit code {process.ExitCode})." : message;
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}

/// <summary>Frees the Windows standby memory list (cached file data) with NtSetSystemInformation.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsStandbyListCleaner : IStandbyListCleaner
{
    private const int SystemMemoryListInformation = 80;
    private const int MemoryPurgeStandbyList = 4;
    private const int SeProfileSingleProcessPrivilege = 13;

    public bool TryClear(out long freedMb, out string? error)
    {
        freedMb = 0;
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            var before = SystemMetrics.GetFreePhysicalMb();
            try
            {
                BoostNative.RtlAdjustPrivilege(SeProfileSingleProcessPrivilege, true, false, out _);
            }
            catch
            {
                // The process is usually already elevated. The call below reports the real error.
            }

            var command = MemoryPurgeStandbyList;
            var status = BoostNative.NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int));
            if (status != 0)
            {
                error = $"Windows returned status 0x{status:X8}.";
                return false;
            }

            var after = SystemMetrics.GetFreePhysicalMb();
            freedMb = Math.Max(0, after - before);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}

/// <summary>Process priority, game boost, suspend/resume and executable path helpers.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProcessTweaker : IProcessTweaker
{
    private const uint ProcessSetInformation = 0x0200;
    private const uint ProcessQueryInformation = 0x0400;
    private const uint ProcessSuspendResume = 0x0800;
    private const int ProcessPowerThrottling = 4;

    public bool TrySetPriority(int pid, ProcessPriorityClass priority, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            process.PriorityClass = priority;
            return true;
        }
        catch (ArgumentException)
        {
            // The process has already exited. Nothing to change.
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryBoostGame(int pid, bool highPriority, long affinityMask, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var applied = false;
        try
        {
            using var process = Process.GetProcessById(pid);
            try
            {
                // Realtime is never used: it can block input and audio. High or Above Normal only.
                process.PriorityClass = highPriority ? ProcessPriorityClass.High : ProcessPriorityClass.AboveNormal;
                applied = true;
            }
            catch (Exception ex)
            {
                error ??= ex.Message;
            }

            if (highPriority)
            {
                try
                {
                    foreach (ProcessThread thread in process.Threads)
                    {
                        try
                        {
                            thread.PriorityLevel = ThreadPriorityLevel.AboveNormal;
                            applied = true;
                        }
                        catch
                        {
                            // Some threads (for example protected ones) do not allow a change.
                        }
                    }
                }
                catch
                {
                    // Thread access can fail on protected game processes.
                }
            }
        }
        catch (ArgumentException)
        {
            error = "The game process has exited.";
            return false;
        }
        catch (Exception ex)
        {
            error ??= ex.Message;
        }

        if (affinityMask > 0)
        {
            if (TrySetAffinity(pid, affinityMask, out var affinityError))
            {
                applied = true;
            }
            else
            {
                error ??= affinityError;
            }
        }

        if (TryDisablePowerThrottling(pid, out var throttleError))
        {
            applied = true;
        }
        else
        {
            error ??= throttleError;
        }

        return applied;
    }

    public bool TryGetAffinity(int pid, out long mask, out string? error)
    {
        mask = 0;
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var handle = BoostNative.OpenProcess(ProcessQueryInformation | ProcessSetInformation, false, pid);
        if (handle == IntPtr.Zero)
        {
            error = "access denied or the process has exited";
            return false;
        }

        try
        {
            if (!BoostNative.GetProcessAffinityMask(handle, out var processMask, out _))
            {
                error = "the CPU affinity could not be read";
                return false;
            }

            mask = processMask.ToInt64();
            return true;
        }
        finally
        {
            BoostNative.CloseHandle(handle);
        }
    }

    public bool TrySetAffinity(int pid, long mask, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        if (mask <= 0)
        {
            error = "invalid CPU mask";
            return false;
        }

        var handle = BoostNative.OpenProcess(ProcessSetInformation | ProcessQueryInformation, false, pid);
        if (handle == IntPtr.Zero)
        {
            error = "access denied or the process has exited";
            return false;
        }

        try
        {
            if (!BoostNative.SetProcessAffinityMask(handle, new IntPtr(mask)))
            {
                error = "the CPU affinity could not be changed";
                return false;
            }

            return true;
        }
        finally
        {
            BoostNative.CloseHandle(handle);
        }
    }

    public bool TrySuspend(int pid, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var handle = BoostNative.OpenProcess(ProcessSuspendResume, false, pid);
        if (handle == IntPtr.Zero)
        {
            error = "access denied or the process has exited";
            return false;
        }

        try
        {
            var status = BoostNative.NtSuspendProcess(handle);
            if (status != 0)
            {
                error = $"Windows returned status 0x{status:X8}.";
                return false;
            }

            return true;
        }
        finally
        {
            BoostNative.CloseHandle(handle);
        }
    }

    public bool TryResume(int pid, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            if (process.HasExited)
            {
                return true;
            }
        }
        catch (ArgumentException)
        {
            // The process exited while it was paused. Nothing to resume.
            return true;
        }
        catch
        {
            // Fall through and try to open the process.
        }

        var handle = BoostNative.OpenProcess(ProcessSuspendResume, false, pid);
        if (handle == IntPtr.Zero)
        {
            try
            {
                using var check = Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                return true;
            }
            catch
            {
                // Access check failed; report the open error below.
            }

            error = "access denied";
            return false;
        }

        try
        {
            var status = BoostNative.NtResumeProcess(handle);
            if (status != 0)
            {
                error = $"Windows returned status 0x{status:X8}.";
                return false;
            }

            return true;
        }
        finally
        {
            BoostNative.CloseHandle(handle);
        }
    }

    public string? TryGetExecutablePath(int pid)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            var path = process.MainModule?.FileName;
            return string.IsNullOrWhiteSpace(path) ? null : path;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryDisablePowerThrottling(int pid, out string? error)
    {
        error = null;
        var handle = BoostNative.OpenProcess(ProcessSetInformation, false, pid);
        if (handle == IntPtr.Zero)
        {
            error = "access denied";
            return false;
        }

        try
        {
            // ControlMask 1 = execution speed. StateMask 0 = power throttling off.
            var state = new BoostNative.PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = 1, StateMask = 0 };
            if (!BoostNative.SetProcessInformation(handle, ProcessPowerThrottling, ref state, Marshal.SizeOf<BoostNative.PROCESS_POWER_THROTTLING_STATE>()))
            {
                error = "power throttling could not be changed";
                return false;
            }

            return true;
        }
        finally
        {
            BoostNative.CloseHandle(handle);
        }
    }
}

/// <summary>Mouse acceleration, timer resolution and Defender scheduled scan tasks.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSystemTweaker : ISystemTweaker
{
    private const uint SpiGetMouse = 0x0003;
    private const uint SpiSetMouse = 0x0004;
    private const uint SpifUpdateIniFile = 0x0001;
    private const uint SpifSendChange = 0x0002;
    private const string DefenderTaskPath = "\\Microsoft\\Windows\\Windows Defender\\";

    private static readonly (string Path, string Name)[] TelemetryTasks =
    {
        ("\\Microsoft\\Windows\\Application Experience\\", "Microsoft Compatibility Appraiser"),
        ("\\Microsoft\\Windows\\Application Experience\\", "ProgramDataUpdater"),
        ("\\Microsoft\\Windows\\Customer Experience Improvement Program\\", "Consolidator"),
        ("\\Microsoft\\Windows\\Customer Experience Improvement Program\\", "UsbCeip"),
        ("\\Microsoft\\Windows\\Feedback\\Siuf\\", "DmClient"),
        ("\\Microsoft\\Windows\\Feedback\\Siuf\\", "DmClientOnScenarioDownload"),
    };

    public IReadOnlyList<string> DefenderTaskNames { get; } = new[]
    {
        "Windows Defender Scheduled Scan",
        "Windows Defender Cache Maintenance",
        "Windows Defender Cleanup",
        "Windows Defender Verification",
    };

    public IReadOnlyList<string> TelemetryTaskNames { get; } = TelemetryTasks.Select(t => t.Path + "|" + t.Name).ToArray();

    public bool TryDisableMouseAcceleration(out MouseSettings previous, out string? error)
    {
        previous = new MouseSettings(0, 0, 0);
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            var values = new int[3];
            if (!BoostNative.SystemParametersInfo(SpiGetMouse, 0, values, 0))
            {
                error = "Windows did not return the mouse settings.";
                return false;
            }

            previous = new MouseSettings(values[0], values[1], values[2]);
            if (values[0] == 0 && values[1] == 0 && values[2] == 0)
            {
                // Mouse acceleration is already off. Nothing to change or restore.
                return false;
            }

            var off = new[] { 0, 0, 0 };
            if (!BoostNative.SystemParametersInfo(SpiSetMouse, 0, off, SpifUpdateIniFile | SpifSendChange))
            {
                error = "Windows did not accept the mouse settings.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryRestoreMouseAcceleration(MouseSettings previous, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            var values = new[] { previous.Threshold1, previous.Threshold2, previous.Acceleration };
            if (!BoostNative.SystemParametersInfo(SpiSetMouse, 0, values, SpifUpdateIniFile | SpifSendChange))
            {
                error = "Windows did not accept the mouse settings.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryRaiseTimerResolution(out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            // 5000 = 0.5 ms (the API uses units of 100 nanoseconds).
            var status = BoostNative.NtSetTimerResolution(5000, true, out _);
            if (status != 0)
            {
                error = $"Windows returned status 0x{status:X8}.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryRestoreTimerResolution(out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            var status = BoostNative.NtSetTimerResolution(5000, false, out _);
            if (status != 0)
            {
                error = $"Windows returned status 0x{status:X8}.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryDisableDefenderTasks(out IReadOnlyList<string> disabled, out string? error)
    {
        var changed = new List<string>();
        disabled = changed;
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var script =
            "$ErrorActionPreference='Stop'; " +
            "try { " +
            "Get-ScheduledTask -TaskPath '" + DefenderTaskPath + "' -ErrorAction Stop | " +
            "Where-Object { $_.State -ne 'Disabled' } | " +
            "ForEach-Object { Disable-ScheduledTask -InputObject $_ -ErrorAction Stop | Out-Null; Write-Output $_.TaskName } " +
            "} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";

        if (!PowerShellRunner.TryRun(script, out var output, out var runError))
        {
            error = runError ?? "The Windows Defender scheduled scans could not be paused.";
            return false;
        }

        foreach (var line in output.Split('\n'))
        {
            var name = line.Trim();
            if (name.Length > 0 && DefenderTaskNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                changed.Add(name);
            }
        }

        return true;
    }

    public bool TryEnableDefenderTask(string taskName, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var safeName = taskName.Replace("'", "''");
        var script =
            "$ErrorActionPreference='Stop'; " +
            "try { Enable-ScheduledTask -TaskName '" + safeName + "' -TaskPath '" + DefenderTaskPath + "' -ErrorAction Stop | Out-Null } " +
            "catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";

        if (!PowerShellRunner.TryRun(script, out _, out var runError))
        {
            error = runError ?? "The task could not be enabled.";
            return false;
        }

        return true;
    }

    public bool TryDisableTelemetryTasks(out IReadOnlyList<string> disabled, out string? error)
    {
        var changed = new List<string>();
        disabled = changed;
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var pairs = TelemetryTasks.Select(t => "@('" + t.Path.Replace("'", "''") + "','" + t.Name.Replace("'", "''") + "')");
        var script =
            "$ErrorActionPreference='SilentlyContinue'; $tasks = @(" + string.Join(",", pairs) + "); " +
            "foreach ($t in $tasks) { " +
            "$x = Get-ScheduledTask -TaskPath $t[0] -TaskName $t[1] -ErrorAction SilentlyContinue; " +
            "if ($x -and $x.State -ne 'Disabled') { Disable-ScheduledTask -InputObject $x -ErrorAction Stop | Out-Null; Write-Output ($t[0] + '|' + $t[1]) } }";

        if (!PowerShellRunner.TryRun(script, out var output, out var runError))
        {
            error = runError ?? "The Windows tips and telemetry tasks could not be paused.";
            return false;
        }

        foreach (var line in output.Split('\n'))
        {
            var key = line.Trim();
            if (key.Length > 0 && TelemetryTaskNames.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                changed.Add(key);
            }
        }

        return true;
    }

    public bool TryEnableTelemetryTask(string taskKey, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var split = taskKey.LastIndexOf('|');
        if (split <= 0 || split >= taskKey.Length - 1)
        {
            error = "Invalid task key.";
            return false;
        }

        var path = taskKey[..split].Replace("'", "''");
        var name = taskKey[(split + 1)..].Replace("'", "''");
        var script =
            "$ErrorActionPreference='Stop'; " +
            "try { Enable-ScheduledTask -TaskName '" + name + "' -TaskPath '" + path + "' -ErrorAction Stop | Out-Null } " +
            "catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";

        if (!PowerShellRunner.TryRun(script, out _, out var runError))
        {
            error = runError ?? "The task could not be enabled.";
            return false;
        }

        return true;
    }
}

/// <summary>Per-game graphics registry settings and the GPU hardware scheduling switch.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryTweaker : IRegistryTweaker
{
    private const string GpuKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private const string LayersKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    private const string GraphicsKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    private const string FullscreenFlag = "DISABLEDXMAXIMIZEDWINDOWEDMODE";

    public IReadOnlyList<RegistryChange> PlanGameGraphics(string exeFullPath, bool highPerformanceGpu, bool disableFullscreenOptimizations)
    {
        var changes = new List<RegistryChange>();
        if (string.IsNullOrWhiteSpace(exeFullPath))
        {
            return changes;
        }

        if (highPerformanceGpu)
        {
            var existing = ReadHkcu(GpuKey, exeFullPath);
            var current = existing ?? string.Empty;
            var match = Regex.Match(current, @"GpuPreference=(\d+)", RegexOptions.IgnoreCase);
            if (!(match.Success && match.Groups[1].Value == "2"))
            {
                string updated;
                if (match.Success)
                {
                    updated = Regex.Replace(current, @"GpuPreference=\d+;?", "GpuPreference=2;", RegexOptions.IgnoreCase);
                }
                else
                {
                    updated = current.Length == 0
                        ? "GpuPreference=2;"
                        : current + (current.EndsWith(';') ? string.Empty : ";") + "GpuPreference=2;";
                }

                changes.Add(new RegistryChange(GpuKey, exeFullPath, existing != null, existing, updated));
            }
        }

        if (disableFullscreenOptimizations)
        {
            var existing = ReadHkcu(LayersKey, exeFullPath);
            if (existing == null || !existing.Contains(FullscreenFlag, StringComparison.OrdinalIgnoreCase))
            {
                string updated;
                if (string.IsNullOrWhiteSpace(existing))
                {
                    updated = "~ " + FullscreenFlag;
                }
                else if (existing.TrimStart().StartsWith('~'))
                {
                    updated = existing.TrimEnd() + " " + FullscreenFlag;
                }
                else
                {
                    updated = "~ " + existing.Trim() + " " + FullscreenFlag;
                }

                changes.Add(new RegistryChange(LayersKey, exeFullPath, existing != null, existing, updated));
            }
        }

        return changes;
    }

    public bool TryApply(RegistryChange change, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(change.KeyPath, writable: true);
            if (key == null)
            {
                error = "The registry key could not be opened.";
                return false;
            }

            key.SetValue(change.ValueName, change.NewValue, RegistryValueKind.String);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryRestore(RegistryChange change, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(change.KeyPath, writable: true);
            if (key == null)
            {
                if (!change.HadValue)
                {
                    return true;
                }

                error = "The registry key is missing.";
                return false;
            }

            if (change.HadValue && change.PreviousValue != null)
            {
                key.SetValue(change.ValueName, change.PreviousValue, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(change.ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool? IsHardwareSchedulingOn()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(GraphicsKey);
            if (key == null)
            {
                return null;
            }

            var value = key.GetValue("HwSchMode");
            if (value is int mode)
            {
                return mode == 2;
            }

            return false;
        }
        catch
        {
            return null;
        }
    }

    public bool TrySetHardwareScheduling(bool on, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(GraphicsKey, writable: true);
            if (key == null)
            {
                error = "The graphics registry key could not be opened.";
                return false;
            }

            // 2 = on, 1 = off.
            key.SetValue("HwSchMode", on ? 2 : 1, RegistryValueKind.DWord);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string? ReadHkcu(string keyPath, string valueName)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            return key?.GetValue(valueName) as string;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>Creates and removes per-game QoS policies (DSCP 46) with the built-in NetQos cmdlets.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsQosPolicyService : IQosPolicyService
{
    public static string PolicyName(string exeName) => "GameOptimizer-" + exeName.Trim().ToLowerInvariant();

    public bool TryAdd(string exeName, out string? error)
    {
        error = null;
        var name = ProcessNameRules.Normalize(exeName);
        if (name == null)
        {
            error = "Invalid executable name.";
            return false;
        }

        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var policy = PolicyName(name);
        var script =
            "$ErrorActionPreference='Stop'; try { " +
            "Remove-NetQosPolicy -Name '" + policy + "' -Confirm:$false -ErrorAction SilentlyContinue; " +
            "New-NetQosPolicy -Name '" + policy + "' -AppPathNameMatchCondition '" + name + "' -DSCPAction 46 -Confirm:$false | Out-Null " +
            "} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";

        if (!PowerShellRunner.TryRun(script, out _, out var runError))
        {
            error = runError ?? "The network priority policy could not be created.";
            return false;
        }

        return true;
    }

    public bool TryRemove(string exeName, out string? error)
    {
        error = null;
        var name = ProcessNameRules.Normalize(exeName);
        if (name == null)
        {
            error = "Invalid executable name.";
            return false;
        }

        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        var policy = PolicyName(name);
        var script =
            "$ErrorActionPreference='Stop'; try { " +
            "Remove-NetQosPolicy -Name '" + policy + "' -Confirm:$false -ErrorAction Stop | Out-Null " +
            "} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";

        if (!PowerShellRunner.TryRun(script, out _, out var runError))
        {
            error = runError ?? "The network priority policy could not be removed.";
            return false;
        }

        return true;
    }
}

/// <summary>Reads and changes the Windows page file registry setting.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsPageFileService : IPageFileService
{
    private const string KeyPath = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";

    public IReadOnlyList<PageFileEntry> GetEntries()
    {
        return PageFileConfig.Parse(ReadRaw());
    }

    public string? ReadRaw()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(KeyPath);
            if (key == null)
            {
                return null;
            }

            var value = key.GetValue("PagingFiles");
            return value switch
            {
                string[] lines => string.Join("\n", lines),
                string text => text,
                _ => null,
            };
        }
        catch
        {
            return null;
        }
    }

    public bool TryApplyRaw(string raw, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(KeyPath, writable: true);
            if (key == null)
            {
                error = "The memory management registry key could not be opened.";
                return false;
            }

            var lines = raw
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .ToArray();
            key.SetValue("PagingFiles", lines, RegistryValueKind.MultiString);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}

/// <summary>Runs a short ping test with the built-in Ping class.</summary>
public sealed class NetworkPingService : IPingService
{
    public async Task<PingResult> MeasureAsync(string host, int count, CancellationToken cancellationToken = default)
    {
        count = Math.Clamp(count, 1, 30);
        try
        {
            using var ping = new Ping();
            var times = new List<int>();
            var sent = 0;
            for (var i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                sent++;
                try
                {
                    var reply = await ping.SendPingAsync(host, 1500).WaitAsync(cancellationToken).ConfigureAwait(false);
                    if (reply.Status == IPStatus.Success)
                    {
                        times.Add((int)reply.RoundtripTime);
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    // A lost ping just counts as loss.
                }

                if (i < count - 1)
                {
                    await Task.Delay(120, cancellationToken).ConfigureAwait(false);
                }
            }

            if (times.Count == 0)
            {
                return PingResult.Failed(host, "No reply from the host.");
            }

            return new PingResult(host, sent, times.Count, times.Min(), (int)Math.Round(times.Average()), times.Max(), null);
        }
        catch (Exception ex)
        {
            return PingResult.Failed(host, ex.Message);
        }
    }
}

/// <summary>Tells whether a running game is installed on an SSD or a hard disk.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsStorageAdvisor : IStorageAdvisor
{
    private const uint IoctlVolumeGetDiskExtents = 0x00056000;
    private const uint IoctlStorageQueryProperty = 0x002D1400;

    public DriveCheck Check(string exeName)
    {
        var name = ProcessNameRules.Normalize(exeName) ?? exeName;
        if (!OperatingSystem.IsWindows())
        {
            return new DriveCheck(name, null, string.Empty, "Unknown", "Drive check is supported on Windows only.");
        }

        string? path = null;
        try
        {
            var bare = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
            foreach (var process in Process.GetProcessesByName(bare))
            {
                try
                {
                    var file = process.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
                    {
                        path = file;
                        break;
                    }
                }
                catch
                {
                    // Access to the game module can be denied. Try the next instance.
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            // Reported below as "not running".
        }

        if (path == null)
        {
            return new DriveCheck(name, null, string.Empty, "Unknown", $"{name} is not running. Start the game first.");
        }

        var root = Path.GetPathRoot(path);
        var drive = root?.TrimEnd('\\') ?? string.Empty;
        try
        {
            var info = new DriveInfo(root ?? string.Empty);
            if (info.DriveType != DriveType.Fixed)
            {
                return new DriveCheck(name, path, drive, "Unknown", $"{name} is on {drive}, which is not a fixed drive.");
            }
        }
        catch
        {
            // Continue with the drive type check below.
        }

        var kind = DetectDriveKind(drive);
        return kind switch
        {
            "SSD" => new DriveCheck(name, path, drive, kind, $"{name} is on {drive} (SSD). Good for low stutters."),
            "HDD" => new DriveCheck(name, path, drive, kind, $"{name} is on {drive} (hard disk drive). Move the game to an SSD to reduce stutters."),
            _ => new DriveCheck(name, path, drive, "Unknown", $"{name} is on {drive}. The drive type could not be detected."),
        };
    }

    private static string DetectDriveKind(string drive)
    {
        IntPtr volume = IntPtr.Zero;
        IntPtr physical = IntPtr.Zero;
        try
        {
            if (string.IsNullOrEmpty(drive))
            {
                return "Unknown";
            }

            volume = BoostNative.CreateFileW(@"\\.\" + drive, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (volume == IntPtr.Zero || volume == new IntPtr(-1))
            {
                return "Unknown";
            }

            var volumeOut = new byte[1024];
            if (!BoostNative.DeviceIoControl(volume, IoctlVolumeGetDiskExtents, null, 0, volumeOut, volumeOut.Length, out var volumeBytes, IntPtr.Zero)
                || volumeBytes < 16)
            {
                return "Unknown";
            }

            var diskNumber = BitConverter.ToUInt32(volumeOut, 8);
            physical = BoostNative.CreateFileW(@"\\.\PhysicalDrive" + diskNumber, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (physical == IntPtr.Zero || physical == new IntPtr(-1))
            {
                return "Unknown";
            }

            // STORAGE_PROPERTY_QUERY: PropertyId 7 (seek penalty), QueryType 0 (standard).
            var query = new byte[12];
            BitConverter.GetBytes(7).CopyTo(query, 0);
            BitConverter.GetBytes(0).CopyTo(query, 4);
            var propertyOut = new byte[12];
            if (!BoostNative.DeviceIoControl(physical, IoctlStorageQueryProperty, query, query.Length, propertyOut, propertyOut.Length, out var propertyBytes, IntPtr.Zero)
                || propertyBytes < 9)
            {
                return "Unknown";
            }

            // DEVICE_SEEK_PENALTY_DESCRIPTOR.IncursSeekPenalty is at byte 8.
            return propertyOut[8] != 0 ? "HDD" : "SSD";
        }
        catch
        {
            return "Unknown";
        }
        finally
        {
            if (volume != IntPtr.Zero && volume != new IntPtr(-1))
            {
                BoostNative.CloseHandle(volume);
            }

            if (physical != IntPtr.Zero && physical != new IntPtr(-1))
            {
                BoostNative.CloseHandle(physical);
            }
        }
    }
}
