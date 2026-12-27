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

    public static AppSettings CreateDefault()
    {
        var settings = new AppSettings();
        settings.CloseApps.AddRange(DefaultCloseApps);
        foreach (var name in DefaultWhitelistApps)
        {
            settings.Whitelist.Add(new WhitelistEntry { Name = name, Enabled = true });
        }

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
        };
    }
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

    /// <summary>True when changes exist that still need to be reverted.</summary>
    [JsonIgnore]
    public bool HasPendingRestore =>
        IsActive || PausedServices.Count > 0 || PreviousPowerPlanGuid.HasValue;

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
        };
    }
}
