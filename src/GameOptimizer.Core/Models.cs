using System.Text.Json.Serialization;

namespace GameOptimizer.Core;

/// <summary>Severity of an activity log entry.</summary>
public enum LogLevel
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>One timestamped line in the activity log.</summary>
public sealed record LogEntry(DateTime Time, LogLevel Level, string Message);

/// <summary>A user-editable whitelist entry. Enabled entries are protected from being closed.</summary>
public sealed class WhitelistEntry
{
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}

/// <summary>User preferences, stored in %APPDATA%\GameOptimizer\settings.json.</summary>
public sealed class AppSettings
{
    public int Version { get; set; } = 1;

    /// <summary>Normalized .exe names the user wants Game Mode to close.</summary>
    public List<string> CloseApps { get; set; } = new();

    /// <summary>Protected apps. Steam, Epic and Discord are enabled here by default.</summary>
    public List<WhitelistEntry> Whitelist { get; set; } = new();

    public bool AutoDetectEnabled { get; set; }

    /// <summary>Normalized .exe names that trigger Auto-Detect Game Mode.</summary>
    public List<string> MonitoredGames { get; set; } = new();

    public bool DryRun { get; set; }

    /// <summary>Trim background memory (and standby memory) while a game is running.</summary>
    public bool AutoCleanEnabled { get; set; } = true;

    public int AutoCleanMinutes { get; set; } = 5;

    /// <summary>Hidden helpers (updaters, crash reporters) that Game Mode closes.</summary>
    public List<string> CloseHelpers { get; set; } = new();

    /// <summary>Pause cloud sync tools while a game runs and resume them afterwards.</summary>
    public bool PauseCloudSync { get; set; } = true;

    /// <summary>Apps set to Below Normal priority while Game Mode is active.</summary>
    public List<string> LowerPriorityApps { get; set; } = new();

    /// <summary>High priority, no power throttling and 0.5 ms timer for running games.</summary>
    public bool BoostGameProcess { get; set; } = true;

    /// <summary>Use Above Normal priority for games instead of High. Realtime is never used.</summary>
    public bool UseAboveNormalForGames { get; set; }

    /// <summary>Safe CPU mask for the game process. Zero means all cores.</summary>
    public long GameCoreMask { get; set; }

    /// <summary>Keep low-priority background apps off CPU core 0 while Game Mode is active.</summary>
    public bool KeepBackgroundOffCoreZero { get; set; }

    /// <summary>Last profile preset applied: Custom, Competitive or Chill.</summary>
    public string Profile { get; set; } = "Custom";

    /// <summary>Turn off mouse acceleration while Game Mode is active.</summary>
    public bool MouseTweaks { get; set; } = true;

    /// <summary>Pause Windows Defender scheduled scan tasks while Game Mode is active.</summary>
    public bool PauseDefenderScans { get; set; } = true;

    /// <summary>Pause Windows tips and telemetry scheduled tasks while Game Mode is active.</summary>
    public bool PauseTelemetryTasks { get; set; } = true;

    /// <summary>Per-game GPU preference and fullscreen optimizations.</summary>
    public bool ApplyGameGraphics { get; set; } = true;

    /// <summary>Mark running games' traffic with DSCP 46 while Game Mode is active.</summary>
    public bool NetworkPriority { get; set; } = true;

    /// <summary>Clicking X hides the window to the system tray and keeps Game Optimizer running in the background.</summary>
    public bool RunInBackground { get; set; } = true;

    /// <summary>Skip the heavy Game Mode steps (Defender and telemetry task pausing, cloud sync pause) while on battery power.</summary>
    public bool SkipHeavyOnBattery { get; set; } = true;

    /// <summary>Show a small always-on-top FPS counter while Game Mode is on and a game from the list is running.</summary>
    public bool ShowFpsOverlay { get; set; }

    /// <summary>Remind the user when Game Mode has been active this many minutes. Zero turns the reminder off.</summary>
    public int RestoreReminderMinutes { get; set; } = 120;

    /// <summary>Optional per-game profile overrides (close list and boost choices for one game).</summary>
    public List<GameProfile> GameProfiles { get; set; } = new();

    public static readonly string[] DefaultLowerPriorityApps =
    {
        "chrome.exe",
        "msedge.exe",
        "firefox.exe",
        "opera.exe",
        "brave.exe",
        "qbittorrent.exe",
        "utorrent.exe",
    };

    public static readonly string[] DefaultCloseApps =
    {
        "onedrive.exe",
        "teams.exe",
        "ms-teams.exe",
        "skype.exe",
        "dropbox.exe",
        "googledrivefs.exe",
        "adobearm.exe",
        "jusched.exe",
    };

    public static readonly string[] DefaultWhitelistApps =
    {
        "steam.exe",
        "epicgameslauncher.exe",
        "discord.exe",
    };

    /// <summary>Finds the profile entry for one game, if present.</summary>
    public GameProfile? FindGameProfile(string? game)
    {
        if (string.IsNullOrWhiteSpace(game))
        {
            return null;
        }

        return GameProfiles.FirstOrDefault(p => string.Equals(p.Game, game, StringComparison.OrdinalIgnoreCase));
    }

    public static AppSettings CreateDefault()
    {
        var settings = new AppSettings();
        settings.CloseApps.AddRange(DefaultCloseApps);
        foreach (var name in DefaultWhitelistApps)
        {
            settings.Whitelist.Add(new WhitelistEntry { Name = name, Enabled = true });
        }

        settings.CloseHelpers.AddRange(HelperCatalog.Defaults);
        settings.LowerPriorityApps.AddRange(DefaultLowerPriorityApps);
        return settings;
    }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            Version = Version,
            CloseApps = new List<string>(CloseApps),
            Whitelist = Whitelist.Select(w => new WhitelistEntry { Name = w.Name, Enabled = w.Enabled }).ToList(),
            AutoDetectEnabled = AutoDetectEnabled,
            MonitoredGames = new List<string>(MonitoredGames),
            DryRun = DryRun,
            AutoCleanEnabled = AutoCleanEnabled,
            AutoCleanMinutes = AutoCleanMinutes,
            CloseHelpers = new List<string>(CloseHelpers),
            PauseCloudSync = PauseCloudSync,
            LowerPriorityApps = new List<string>(LowerPriorityApps),
            BoostGameProcess = BoostGameProcess,
            UseAboveNormalForGames = UseAboveNormalForGames,
            GameCoreMask = GameCoreMask,
            KeepBackgroundOffCoreZero = KeepBackgroundOffCoreZero,
            Profile = Profile,
            MouseTweaks = MouseTweaks,
            PauseDefenderScans = PauseDefenderScans,
            PauseTelemetryTasks = PauseTelemetryTasks,
            ApplyGameGraphics = ApplyGameGraphics,
            NetworkPriority = NetworkPriority,
            RunInBackground = RunInBackground,
            SkipHeavyOnBattery = SkipHeavyOnBattery,
            ShowFpsOverlay = ShowFpsOverlay,
            RestoreReminderMinutes = RestoreReminderMinutes,
            GameProfiles = GameProfiles.Select(p => new GameProfile { Game = p.Game, Profile = p.Profile }).ToList(),
        };
    }
}

/// <summary>One per-game profile choice. Default means the global settings apply.</summary>
public sealed class GameProfile
{
    public string Game { get; set; } = string.Empty;

    /// <summary>Default, Competitive or Chill.</summary>
    public string Profile { get; set; } = GameProfileRules.Default;
}

/// <summary>
/// Backup of everything that must be reverted when Game Mode ends.
/// Stored in %APPDATA%\GameOptimizer\state.json so an unexpected exit can recover on next launch.
/// </summary>
public sealed class StateBackup
{
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; }
    public bool AutoStarted { get; set; }
    public string? AutoStartedBy { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public Guid? PreviousPowerPlanGuid { get; set; }
    public string? PreviousPowerPlanName { get; set; }
    public Guid? AppliedPowerPlanGuid { get; set; }
    public string? AppliedPowerPlanName { get; set; }
    public List<string> PausedServices { get; set; } = new();
    public DateTimeOffset? LastRestoredAt { get; set; }

    // ---- Optional boost steps that need a revert ----
    public List<SuspendedProcess> SuspendedProcesses { get; set; } = new();
    public List<string> LoweredPriorityApps { get; set; } = new();
    public List<AffinityChange> LoweredAffinity { get; set; } = new();
    public List<string> DefenderTasksPaused { get; set; } = new();
    public List<string> TelemetryTasksPaused { get; set; } = new();
    public List<RegistryChange> RegistryChanges { get; set; } = new();
    public List<string> QosPolicies { get; set; } = new();
    public bool MouseTweaksApplied { get; set; }
    public int? PreviousMouseThreshold1 { get; set; }
    public int? PreviousMouseThreshold2 { get; set; }
    public int? PreviousMouseAcceleration { get; set; }
    public bool TimerResolutionRaised { get; set; }

    /// <summary>Items still left to revert, not counting the active session itself.</summary>
    [JsonIgnore]
    public int PendingItemCount =>
        PausedServices.Count
        + (PreviousPowerPlanGuid.HasValue ? 1 : 0)
        + SuspendedProcesses.Count
        + LoweredPriorityApps.Count
        + LoweredAffinity.Count
        + DefenderTasksPaused.Count
        + TelemetryTasksPaused.Count
        + RegistryChanges.Count
        + QosPolicies.Count
        + (MouseTweaksApplied ? 1 : 0)
        + (TimerResolutionRaised ? 1 : 0);

    /// <summary>True when changes exist that still need to be reverted.</summary>
    [JsonIgnore]
    public bool HasPendingRestore => IsActive || PendingItemCount > 0;

    public StateBackup Clone()
    {
        return new StateBackup
        {
            Version = Version,
            IsActive = IsActive,
            AutoStarted = AutoStarted,
            AutoStartedBy = AutoStartedBy,
            ActivatedAt = ActivatedAt,
            PreviousPowerPlanGuid = PreviousPowerPlanGuid,
            PreviousPowerPlanName = PreviousPowerPlanName,
            AppliedPowerPlanGuid = AppliedPowerPlanGuid,
            AppliedPowerPlanName = AppliedPowerPlanName,
            PausedServices = new List<string>(PausedServices),
            LastRestoredAt = LastRestoredAt,
            SuspendedProcesses = new List<SuspendedProcess>(SuspendedProcesses),
            LoweredPriorityApps = new List<string>(LoweredPriorityApps),
            LoweredAffinity = new List<AffinityChange>(LoweredAffinity),
            DefenderTasksPaused = new List<string>(DefenderTasksPaused),
            TelemetryTasksPaused = new List<string>(TelemetryTasksPaused),
            RegistryChanges = new List<RegistryChange>(RegistryChanges),
            QosPolicies = new List<string>(QosPolicies),
            MouseTweaksApplied = MouseTweaksApplied,
            PreviousMouseThreshold1 = PreviousMouseThreshold1,
            PreviousMouseThreshold2 = PreviousMouseThreshold2,
            PreviousMouseAcceleration = PreviousMouseAcceleration,
            TimerResolutionRaised = TimerResolutionRaised,
        };
    }
}
