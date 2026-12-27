using System.Diagnostics;

namespace GameOptimizer.UI;

/// <summary>
/// Loads and caches the 16 x 16 icon of a process executable, keyed by .exe name.
/// Process paths are scanned in one pass at most once every 30 seconds, so a 2-second refresh stays cheap.
/// </summary>
internal static class ProcessIconCache
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();
    private static Dictionary<string, string> _paths = new(StringComparer.OrdinalIgnoreCase);
    private static DateTime _pathsAt = DateTime.MinValue;

    public static Bitmap? Get(string exeName)
    {
        if (string.IsNullOrWhiteSpace(exeName))
        {
            return null;
        }

        lock (Gate)
        {
            if (Cache.TryGetValue(exeName, out var cached))
            {
                return cached;
            }

            if (_pathsAt == DateTime.MinValue || DateTime.UtcNow - _pathsAt > TimeSpan.FromSeconds(30))
            {
                _paths = BuildPathMap();
                _pathsAt = DateTime.UtcNow;
            }

            if (!_paths.TryGetValue(exeName, out var path))
            {
                // The process may have started after the last scan. Try again on a later refresh.
                return null;
            }

            var bitmap = LoadIcon(path);
            Cache[exeName] = bitmap;
            return bitmap;
        }
    }

    private static Dictionary<string, string> BuildPathMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    var name = process.ProcessName + ".exe";
                    if (map.ContainsKey(name))
                    {
                        continue;
                    }

                    var path = process.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        map[name] = path;
                    }
                }
                catch
                {
                    // Protected or exiting processes do not allow path access. Skip them.
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            // Icons are optional. An empty map keeps the process list working.
        }

        return map;
    }

    private static Bitmap? LoadIcon(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using var icon = Icon.ExtractAssociatedIcon(path);
            return icon?.ToBitmap();
        }
        catch
        {
            return null;
        }
    }
}
