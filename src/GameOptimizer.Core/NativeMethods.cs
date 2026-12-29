using System.Runtime.InteropServices;

namespace GameOptimizer.Core;

/// <summary>Win32 functions used by the optimizer. Only standard, documented Windows APIs are used.</summary>
internal static class NativeMethods
{
    internal const uint ProcessQueryLimitedInformation = 0x1000;
    internal const uint ProcessSetQuota = 0x0100;

    [StructLayout(LayoutKind.Sequential)]
    internal struct FILETIME
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MEMORYSTATUSEX
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr minimumWorkingSetSize, IntPtr maximumWorkingSetSize);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EmptyWorkingSet(IntPtr process);

    [DllImport("kernel32.dll")]
    internal static extern IntPtr LocalFree(IntPtr memory);

    [DllImport("powrprof.dll")]
    internal static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    internal static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

    [DllImport("powrprof.dll")]
    internal static extern uint PowerEnumerate(IntPtr rootPowerKey, IntPtr schemeGuid, IntPtr subGroupOfPowerSettingsGuid, uint accessFlags, uint index, IntPtr buffer, ref uint bufferSize);

    [DllImport("powrprof.dll")]
    internal static extern uint PowerReadFriendlyName(IntPtr rootPowerKey, ref Guid schemeGuid, IntPtr subGroupOfPowerSettingsGuid, IntPtr powerSettingGuid, IntPtr buffer, ref uint bufferSize);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}

/// <summary>Global hotkey registration (for example Ctrl+Alt+G). Standard user32 calls only.</summary>
public static class WindowsHotkey
{
    public const int HotkeyMessage = 0x0312;
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModNoRepeat = 0x4000;
    public const uint KeyG = 0x47;

    /// <summary>Registers a hotkey for the window. Returns false when another app already owns it.</summary>
    public static bool TryRegister(IntPtr hwnd, int id, uint modifiers, uint virtualKey)
    {
        if (hwnd == IntPtr.Zero || !OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            return NativeMethods.RegisterHotKey(hwnd, id, modifiers | ModNoRepeat, virtualKey);
        }
        catch
        {
            return false;
        }
    }

    public static void Unregister(IntPtr hwnd, int id)
    {
        if (hwnd == IntPtr.Zero || !OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            NativeMethods.UnregisterHotKey(hwnd, id);
        }
        catch
        {
            // The window is already gone.
        }
    }
}

/// <summary>Small UI-related Win32 helpers.</summary>
public static class WindowsThemeInterop
{
    /// <summary>Asks DWM for a dark title bar on Windows 10 2004+ and Windows 11. Safe to call anywhere.</summary>
    public static void TryEnableDarkTitleBar(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var enabled = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 2004+), 19 = older Windows 10 builds.
            if (NativeMethods.DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)) != 0)
            {
                NativeMethods.DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
            }
        }
        catch
        {
            // A light title bar is acceptable when DWM is unavailable.
        }
    }
}

/// <summary>Physical memory counters.</summary>
public static class SystemMetrics
{
    public static (long TotalMb, long FreeMb, long UsedMb) GetMemory()
    {
        if (!OperatingSystem.IsWindows())
        {
            return (0, 0, 0);
        }

        try
        {
            var status = new NativeMethods.MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf<NativeMethods.MEMORYSTATUSEX>() };
            if (!NativeMethods.GlobalMemoryStatusEx(ref status))
            {
                return (0, 0, 0);
            }

            var total = (long)(status.TotalPhys / (1024UL * 1024UL));
            var free = (long)(status.AvailPhys / (1024UL * 1024UL));
            return (total, free, Math.Max(0, total - free));
        }
        catch
        {
            return (0, 0, 0);
        }
    }

    public static long GetFreePhysicalMb() => GetMemory().FreeMb;
}
