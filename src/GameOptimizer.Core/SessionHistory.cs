using System.Text.Json;

namespace GameOptimizer.Core;

/// <summary>Short summary of one Game Mode session, kept for the History page.</summary>
public sealed class SessionReport
{
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset EndedAt { get; set; }
    public string? Game { get; set; }
    public bool AutoStarted { get; set; }
    public long RamFreedMb { get; set; }
    public double? AverageFps { get; set; }
    public double? OnePercentLowFps { get; set; }
    public string? FpsFile { get; set; }

    public TimeSpan Duration => EndedAt - StartedAt;
}

/// <summary>Loads and saves the session history in %APPDATA%\GameOptimizer\sessions.json. Newest first.</summary>
public sealed class SessionStore
{
    public const int DefaultMaxEntries = 100;
    private readonly string _path;
    private readonly int _maxEntries;

    public SessionStore(string path, int maxEntries = DefaultMaxEntries)
    {
        _path = path;
        _maxEntries = Math.Clamp(maxEntries, 1, 1000);
    }

    /// <summary>Reads the saved sessions. Returns an empty list when the file is missing or unreadable. Never throws.</summary>
    public List<SessionReport> Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new List<SessionReport>();
            }

            var json = File.ReadAllText(_path);
            var loaded = JsonSerializer.Deserialize<List<SessionReport>>(json, JsonDefaults.Options);
            if (loaded == null)
            {
                return new List<SessionReport>();
            }

            return loaded
                .Where(r => r != null)
                .OrderByDescending(r => r.EndedAt)
                .Take(_maxEntries)
                .ToList();
        }
        catch
        {
            return new List<SessionReport>();
        }
    }

    /// <summary>Adds one session report. Newest stays first and the list is capped. Never throws.</summary>
    public bool Add(SessionReport report)
    {
        if (report == null)
        {
            return false;
        }

        try
        {
            var list = Load();
            list.Insert(0, report);
            if (list.Count > _maxEntries)
            {
                list.RemoveRange(_maxEntries, list.Count - _maxEntries);
            }

            return Save(list);
        }
        catch
        {
            return false;
        }
    }

    public bool Clear()
    {
        try
        {
            return Save(new List<SessionReport>());
        }
        catch
        {
            return false;
        }
    }

    private bool Save(List<SessionReport> list)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(list, JsonDefaults.Options));
        File.Move(temp, _path, overwrite: true);
        return true;
    }
}

/// <summary>Turns a session report into short, readable lines for the History page and the log.</summary>
public static class SessionReportFormatter
{
    public static string Title(SessionReport report)
    {
        var game = string.IsNullOrWhiteSpace(report.Game) ? "Desktop" : report.Game;
        return $"{report.EndedAt.ToLocalTime():yyyy-MM-dd HH:mm}  \u00b7  {game}  \u00b7  {Duration(report.Duration)}";
    }

    public static string Details(SessionReport report)
    {
        var parts = new List<string>
        {
            report.AutoStarted ? "Started by Auto-Detect" : "Started by hand",
        };
        if (report.RamFreedMb > 0)
        {
            parts.Add($"{report.RamFreedMb:N0} MB RAM freed at start");
        }

        if (report.AverageFps.HasValue)
        {
            parts.Add($"{report.AverageFps.Value:0} FPS average");
        }

        if (report.OnePercentLowFps.HasValue)
        {
            parts.Add($"{report.OnePercentLowFps.Value:0} FPS 1% low");
        }

        if (!string.IsNullOrEmpty(report.FpsFile))
        {
            parts.Add("FPS log: " + report.FpsFile);
        }

        return string.Join("  \u00b7  ", parts);
    }

    public static string Duration(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            return "under a minute";
        }

        var hours = (int)duration.TotalHours;
        var minutes = duration.Minutes;
        if (hours > 0)
        {
            return minutes > 0 ? $"{hours} h {minutes} min" : $"{hours} h";
        }

        return minutes == 0 ? "under a minute" : $"{minutes} min";
    }
}
