namespace GameOptimizer.Core;

/// <summary>
/// Deletes stale DirectX/Vulkan/GPU shader caches and old temporary files on demand.
/// Only files inside known cache folders are touched. Locked or protected files are skipped.
/// </summary>
public sealed class ShaderCacheCleaner : ICacheCleaner
{
    private static readonly TimeSpan DefaultTempAge = TimeSpan.FromDays(7);

    private readonly IReadOnlyList<string> _shaderDirs;
    private readonly string? _tempDir;
    private readonly Func<DateTime> _now;
    private readonly TimeSpan _tempAge;

    public ShaderCacheCleaner()
        : this(DefaultShaderDirs(), DefaultTempDir(), () => DateTime.UtcNow, DefaultTempAge)
    {
    }

    public ShaderCacheCleaner(IReadOnlyList<string> shaderDirs, string? tempDir, Func<DateTime> now, TimeSpan tempAge)
    {
        _shaderDirs = shaderDirs ?? Array.Empty<string>();
        _tempDir = tempDir;
        _now = now ?? (() => DateTime.UtcNow);
        _tempAge = tempAge;
    }

    /// <summary>Known DirectX, Vulkan and GPU driver shader cache folders for the current user.</summary>
    public static IReadOnlyList<string> DefaultShaderDirs()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
        {
            return Array.Empty<string>();
        }

        return new[]
        {
            Path.Combine(local, "D3DSCache"),
            Path.Combine(local, "Microsoft", "DirectX Shader Cache"),
            Path.Combine(local, "NVIDIA", "DXCache"),
            Path.Combine(local, "NVIDIA", "GLCache"),
            Path.Combine(local, "NVIDIA Corporation", "NV_Cache"),
            Path.Combine(local, "AMD", "DxCache"),
            Path.Combine(local, "AMD", "GLCache"),
            Path.Combine(local, "AMD", "VkCache"),
            Path.Combine(local, "Intel", "ShaderCache"),
        };
    }

    private static string? DefaultTempDir()
    {
        var temp = Path.GetTempPath();
        return string.IsNullOrWhiteSpace(temp) ? null : temp.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public CacheCleanResult Clean(bool includeTemp)
    {
        var deleted = 0;
        long bytes = 0;
        var skipped = 0;
        var locations = new List<string>();
        string? error = null;

        foreach (var dir in _shaderDirs)
        {
            if (string.IsNullOrWhiteSpace(dir) || !SafeDirectoryExists(dir))
            {
                continue;
            }

            locations.Add(dir);
            CleanFolder(dir, recursive: true, olderThan: null, ref deleted, ref bytes, ref skipped, ref error);
        }

        if (includeTemp && !string.IsNullOrWhiteSpace(_tempDir) && SafeDirectoryExists(_tempDir))
        {
            locations.Add(_tempDir);
            CleanFolder(_tempDir, recursive: false, olderThan: _now() - _tempAge, ref deleted, ref bytes, ref skipped, ref error);
        }

        return new CacheCleanResult(deleted, bytes, skipped, locations, error);
    }

    private static bool SafeDirectoryExists(string path)
    {
        try
        {
            return Directory.Exists(path) && !IsDriveRoot(path);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsDriveRoot(string path)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            return !string.IsNullOrEmpty(root) &&
                   string.Equals(root.TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    private static void CleanFolder(
        string folder,
        bool recursive,
        DateTime? olderThan,
        ref int deleted,
        ref long bytes,
        ref int skipped,
        ref string? error)
    {
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(folder, "*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        }
        catch (Exception ex)
        {
            // A folder that cannot be listed is skipped without stopping the rest, for example because of permissions.
            error ??= ex.Message;
            return;
        }

        foreach (var file in files)
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists)
                {
                    continue;
                }

                if (olderThan.HasValue && info.LastWriteTimeUtc > olderThan.Value)
                {
                    continue;
                }

                var length = info.Length;
                if (info.IsReadOnly)
                {
                    info.IsReadOnly = false;
                }

                info.Delete();
                deleted++;
                bytes += length;
            }
            catch
            {
                // Locked files (for example a shader cache in use) are skipped and counted.
                skipped++;
            }
        }
    }
}
