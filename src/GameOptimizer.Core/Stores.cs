using System.Text.Json;

namespace GameOptimizer.Core;

/// <summary>Well-known locations used by the application. Everything lives under %APPDATA%\GameOptimizer.</summary>
public static class AppPaths
{
    public const string FolderName = "GameOptimizer";

    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName);

    public static string SettingsFile => Path.Combine(Folder, "settings.json");
    public static string StateFile => Path.Combine(Folder, "state.json");
    public static string SessionsFile => Path.Combine(Folder, "sessions.json");
    public static string SelfTestFile => Path.Combine(Folder, "self-test.txt");

    /// <summary>Asks a running copy of Game Optimizer to show its window (for example when it is hidden in the tray).</summary>
    public static bool RequestShow() => RequestShow(Folder);

    /// <summary>Returns true once when another copy asked this one to show its window.</summary>
    public static bool TryConsumeShowRequest() => TryConsumeShowRequest(Folder);

    public static bool RequestShow(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "show.request"), DateTimeOffset.Now.ToString("O"));
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryConsumeShowRequest(string folder)
    {
        try
        {
            var path = Path.Combine(folder, "show.request");
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

internal static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}

/// <summary>Loads and saves user preferences as JSON.</summary>
public sealed class SettingsStore
{
    private readonly string _path;

    public SettingsStore(string path)
    {
        _path = path;
    }

    /// <summary>Loads settings. Returns defaults when the file is missing or unreadable. Never throws.</summary>
    public AppSettings Load(out string? warning)
    {
        warning = null;
        try
        {
            if (!File.Exists(_path))
            {
                return AppSettings.CreateDefault();
            }

            var json = File.ReadAllText(_path);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonDefaults.Options);
            if (loaded == null)
            {
                warning = "Settings file was empty. Default settings were loaded.";
                return AppSettings.CreateDefault();
            }

            return Sanitize(loaded);
        }
        catch (Exception ex)
        {
            warning = $"Could not read settings ({ex.Message}). Default settings were loaded.";
            return AppSettings.CreateDefault();
        }
    }

    /// <summary>Writes settings atomically. Never throws.</summary>
    public bool Save(AppSettings settings, out string? error)
    {
        error = null;
        try
        {
            AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(Sanitize(settings), JsonDefaults.Options));
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Normalizes names, removes duplicates and drops invalid entries.</summary>
    public static AppSettings Sanitize(AppSettings settings)
    {
        var clean = new AppSettings
        {
            Version = 1,
            AutoDetectEnabled = settings.AutoDetectEnabled,
            DryRun = settings.DryRun,
        };

        clean.CloseApps.AddRange(NormalizeList(settings.CloseApps));

        var seenWhitelist = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in settings.Whitelist ?? new List<WhitelistEntry>())
        {
            if (entry == null)
            {
                continue;
            }

            var name = ProcessNameRules.Normalize(entry.Name);
            if (name != null && seenWhitelist.Add(name))
            {
                clean.Whitelist.Add(new WhitelistEntry { Name = name, Enabled = entry.Enabled });
            }
        }

        clean.MonitoredGames.AddRange(NormalizeList(settings.MonitoredGames));

        clean.AutoCleanEnabled = settings.AutoCleanEnabled;
        clean.AutoCleanMinutes = Math.Clamp(settings.AutoCleanMinutes, 1, 60);
        clean.PauseCloudSync = settings.PauseCloudSync;
        clean.BoostGameProcess = settings.BoostGameProcess;
        clean.UseAboveNormalForGames = settings.UseAboveNormalForGames;
        clean.KeepBackgroundOffCoreZero = settings.KeepBackgroundOffCoreZero;
        clean.GameCoreMask = CleanCoreMask(settings.GameCoreMask);
        clean.Profile = CleanProfile(settings.Profile);
        clean.MouseTweaks = settings.MouseTweaks;
        clean.PauseDefenderScans = settings.PauseDefenderScans;
        clean.PauseTelemetryTasks = settings.PauseTelemetryTasks;
        clean.ApplyGameGraphics = settings.ApplyGameGraphics;
        clean.NetworkPriority = settings.NetworkPriority;
        clean.RunInBackground = settings.RunInBackground;
        clean.SkipHeavyOnBattery = settings.SkipHeavyOnBattery;
        clean.ShowFpsOverlay = settings.ShowFpsOverlay;
        clean.RestoreReminderMinutes = settings.RestoreReminderMinutes <= 0 ? 0 : Math.Clamp(settings.RestoreReminderMinutes, 5, 720);

        // One profile per game. Entries for games not in the list, or set to Default, are dropped.
        var seenProfiles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in settings.GameProfiles ?? new List<GameProfile>())
        {
            if (profile == null)
            {
                continue;
            }

            var game = ProcessNameRules.Normalize(profile.Game);
            if (game == null || !seenProfiles.Add(game))
            {
                continue;
            }

            var choice = GameProfileRules.CleanProfile(profile.Profile);
            if (choice != GameProfileRules.Default)
            {
                clean.GameProfiles.Add(new GameProfile { Game = game, Profile = choice });
            }
        }

        // Helpers are a fixed catalog. Unknown names are dropped.
        clean.CloseHelpers.AddRange(NormalizeList(settings.CloseHelpers).Where(HelperCatalog.IsKnown));

        // The game list wins: a monitored game is never lowered in priority.
        var games = new HashSet<string>(clean.MonitoredGames, StringComparer.Ordinal);
        clean.LowerPriorityApps.AddRange(NormalizeList(settings.LowerPriorityApps).Where(n => !games.Contains(n)).Take(100));
        return clean;
    }

    private static long CleanCoreMask(long mask)
    {
        return mask < 0 ? 0 : mask;
    }

    private static string CleanProfile(string? profile)
    {
        if (string.Equals(profile, ProfilePresets.Competitive, StringComparison.OrdinalIgnoreCase))
        {
            return ProfilePresets.Competitive;
        }

        if (string.Equals(profile, ProfilePresets.Chill, StringComparison.OrdinalIgnoreCase))
        {
            return ProfilePresets.Chill;
        }

        return ProfilePresets.Custom;
    }

    public static List<string> NormalizeList(IEnumerable<string>? values)
    {
        var result = new List<string>();
        if (values == null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            var name = ProcessNameRules.Normalize(value);
            if (name != null && seen.Add(name))
            {
                result.Add(name);
            }
        }

        return result;
    }
}

/// <summary>Stores and restores the Game Mode backup used for crash recovery.</summary>
public sealed class StateStore
{
    private readonly string _path;

    public StateStore(string path)
    {
        _path = path;
    }

    /// <summary>Loads the backup. Returns a fresh state when missing. A corrupt file is kept as .corrupt. Never throws.</summary>
    public StateBackup Load(out string? warning)
    {
        warning = null;
        try
        {
            if (!File.Exists(_path))
            {
                return new StateBackup();
            }

            var json = File.ReadAllText(_path);
            var state = JsonSerializer.Deserialize<StateBackup>(json, JsonDefaults.Options);
            if (state == null)
            {
                return new StateBackup();
            }

            state.PausedServices = CleanServiceNames(state.PausedServices);
            return state;
        }
        catch (Exception ex)
        {
            warning = $"State backup could not be read ({ex.Message}). A copy was kept as .corrupt.";
            try
            {
                File.Copy(_path, _path + ".corrupt", overwrite: true);
            }
            catch
            {
                // Best effort only.
            }

            return new StateBackup();
        }
    }

    private static List<string> CleanServiceNames(IEnumerable<string>? values)
    {
        var result = new List<string>();
        if (values == null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var name = value.Trim();
            if (name.Length <= 120 && seen.Add(name))
            {
                result.Add(name);
            }
        }

        return result;
    }

    /// <summary>Writes the backup atomically. Never throws.</summary>
    public bool Save(StateBackup state, out string? error)
    {
        error = null;
        try
        {
            AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(state, JsonDefaults.Options));
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}

internal static class AtomicFile
{
    public static void WriteAllText(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temp = path + ".tmp";
        File.WriteAllText(temp, content);
        File.Move(temp, path, overwrite: true);
    }
}
