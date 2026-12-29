using System.Runtime.InteropServices;

namespace GameOptimizer.Core;

/// <summary>Battery and power line state of the PC.</summary>
public sealed record BatteryStatus(bool HasBattery, bool OnBattery, int Percent, bool BatterySaver)
{
    public static readonly BatteryStatus Desktop = new(false, false, 0, false);
}

/// <summary>Reads the battery state. Replaced by a fake in tests.</summary>
public interface IBatteryStatus
{
    BatteryStatus Read();
}

/// <summary>Reads the Windows battery state with the standard GetSystemPowerStatus function.</summary>
public sealed class WindowsBatteryStatus : IBatteryStatus
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    public BatteryStatus Read()
    {
        if (!OperatingSystem.IsWindows())
        {
            return BatteryStatus.Desktop;
        }

        try
        {
            if (!GetSystemPowerStatus(out var status))
            {
                return BatteryStatus.Desktop;
            }

            var hasBattery = (status.BatteryFlag & 0x80) == 0 && status.BatteryFlag != 128;
            var onBattery = status.ACLineStatus == 0;
            var percent = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : -1;
            // SystemStatusFlag 1 means Windows Battery Saver is on.
            var saver = status.SystemStatusFlag == 1;
            return new BatteryStatus(hasBattery, onBattery, percent, saver);
        }
        catch
        {
            return BatteryStatus.Desktop;
        }
    }
}

/// <summary>Decides what Game Mode should do on battery power.</summary>
public static class BatteryPolicy
{
    /// <summary>True when the PC is on battery and battery-aware mode is on: skip the heavy steps.</summary>
    public static bool ShouldSkipHeavy(BatteryStatus status, bool batteryAware)
    {
        return batteryAware && status.OnBattery;
    }

    /// <summary>A short warning for the log when the PC runs on battery.</summary>
    public static string Notice(BatteryStatus status, bool skippedHeavy)
    {
        if (!status.OnBattery)
        {
            return string.Empty;
        }

        var level = status.Percent >= 0 ? $" at {status.Percent}%" : string.Empty;
        var saver = status.BatterySaver ? " Battery Saver is on." : string.Empty;
        if (skippedHeavy)
        {
            return $"Running on battery{level}: battery-aware mode skipped cloud sync pause, Defender task pause and telemetry task pause so the battery lasts longer.{saver}";
        }

        return $"Running on battery{level}: battery-aware mode is off, so all Game Mode steps run.{saver}";
    }

    /// <summary>Returns a copy of the boost options with the heavy steps turned off.</summary>
    public static BoostOptions LightForBattery(BoostOptions options)
    {
        return new BoostOptions
        {
            HelperApps = options.HelperApps,
            PauseCloudSync = false,
            CloudSyncApps = options.CloudSyncApps,
            LowerPriorityApps = options.LowerPriorityApps,
            BoostGameProcess = options.BoostGameProcess,
            UseAboveNormalForGames = options.UseAboveNormalForGames,
            GameCoreMask = options.GameCoreMask,
            KeepBackgroundOffCoreZero = options.KeepBackgroundOffCoreZero,
            MouseTweaks = options.MouseTweaks,
            PauseDefenderScans = false,
            PauseTelemetryTasks = false,
            ApplyGameGraphics = options.ApplyGameGraphics,
            NetworkPriority = options.NetworkPriority,
        };
    }
}
