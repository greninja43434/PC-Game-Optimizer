using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameOptimizer.Core;

/// <summary>One installed game found on the PC.</summary>
public sealed record FoundGame(string ExeName, string DisplayName, string Folder, string Source, bool AlreadyAdded = false);

/// <summary>
/// Finds installed games in the Steam and Epic Games libraries and in folders the user picks.
/// Only reads library files and lists folders. Never changes anything.
/// </summary>
public static class GameLibraryScanner
{
    private static readonly Regex VdfPair = new("\"([^\"]+)\"\\s+\"([^\"]*)\"", RegexOptions.Compiled);

    private static readonly string[] SkipNameParts =
    {
        "unins", "crashhandler", "crashreport", "crashpad", "setup", "redist", "vcredist", "dxsetup",
        "dxwebsetup", "easyanticheat", "eac_", "start_protected_game", "battleye", "beservice",
        "update", "installer", "unitycrashhandler", "cefsharp", "zsync", "touchup",
    };

    private static readonly string[] SkipFolders =
    {
        "redist", "_commonredist", "support", "engine", "crashreportclient", "easyanticheat",
        "battleye", "directx", "dotnet", "vcredist", "installers",
    };

    /// <summary>The usual Steam folder, when it exists.</summary>
    public static string? DefaultSteamRoot()
    {
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"),
        };
        return roots.FirstOrDefault(Directory.Exists);
    }

    /// <summary>The usual Epic Games Launcher manifest folder, when it exists.</summary>
    public static string? DefaultEpicManifestDir()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");
        return Directory.Exists(folder) ? folder : null;
    }

    /// <summary>Scans Steam, Epic and extra folders. Duplicate exe names are returned once. Never throws.</summary>
    public static IReadOnlyList<FoundGame> Scan(
        string? steamRoot,
        string? epicManifestDir,
        IEnumerable<(string DisplayName, string Folder)>? extraFolders = null)
    {
        var found = new List<FoundGame>();
        var seenExe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenFolder = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(FoundGame? game)
        {
            if (game == null)
            {
                return;
            }

            if (seenExe.Add(game.ExeName) && seenFolder.Add(game.Folder))
            {
                found.Add(game);
            }
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(steamRoot) && Directory.Exists(steamRoot))
            {
                var libraries = new List<string> { steamRoot };
                var vdfPath = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdfPath))
                {
                    try
                    {
                        libraries.AddRange(ParseSteamLibraryFolders(File.ReadAllText(vdfPath)));
                    }
                    catch
                    {
                        // A broken library file only skips the extra libraries.
                    }
                }

                foreach (var library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    foreach (var app in ReadSteamApps(library))
                    {
                        var folder = Path.Combine(library, "steamapps", "common", app.InstallDir);
                        var exe = FindLikelyExe(folder, app.Name);
                        if (exe != null)
                        {
                            Add(new FoundGame(Path.GetFileName(exe).ToLowerInvariant(), app.Name, folder, "Steam"));
                        }
                    }
                }
            }

            foreach (var game in ScanEpic(epicManifestDir))
            {
                Add(game);
            }

            if (extraFolders != null)
            {
                foreach (var (displayName, folder) in extraFolders)
                {
                    if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                    {
                        continue;
                    }

                    var name = string.IsNullOrWhiteSpace(displayName) ? new DirectoryInfo(folder).Name : displayName.Trim();
                    var exe = FindLikelyExe(folder, name);
                    if (exe != null)
                    {
                        Add(new FoundGame(Path.GetFileName(exe).ToLowerInvariant(), name, folder, "Folder"));
                    }
                }
            }
        }
        catch
        {
            // The finder is a helper. A disk error keeps the games found so far.
        }

        return found.OrderBy(g => g.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Reads the library paths from a Steam libraryfolders.vdf file.</summary>
    public static IReadOnlyList<string> ParseSteamLibraryFolders(string vdf)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(vdf))
        {
            return result;
        }

        foreach (Match match in VdfPair.Matches(vdf))
        {
            if (!string.Equals(match.Groups[1].Value, "path", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var path = match.Groups[2].Value.Replace("\\\\", "\\").Trim();
            if (path.Length > 2 && !result.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(path);
            }
        }

        return result;
    }

    /// <summary>Reads name and install folder from every Steam appmanifest_*.acf in steamApps.</summary>
    public static IReadOnlyList<(string Name, string InstallDir)> ReadSteamApps(string libraryRoot)
    {
        var result = new List<(string Name, string InstallDir)>();
        try
        {
            var steamApps = Path.Combine(libraryRoot, "steamapps");
            if (!Directory.Exists(steamApps))
            {
                return result;
            }

            foreach (var manifest in Directory.EnumerateFiles(steamApps, "appmanifest_*.acf"))
            {
                try
                {
                    string? name = null;
                    string? installDir = null;
                    foreach (Match match in VdfPair.Matches(File.ReadAllText(manifest)))
                    {
                        var key = match.Groups[1].Value;
                        if (string.Equals(key, "name", StringComparison.OrdinalIgnoreCase))
                        {
                            name = match.Groups[2].Value.Trim();
                        }
                        else if (string.Equals(key, "installdir", StringComparison.OrdinalIgnoreCase))
                        {
                            installDir = match.Groups[2].Value.Trim();
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(name) && IsSafeRelativeFolder(installDir))
                    {
                        result.Add((name!, installDir!));
                    }
                }
                catch
                {
                    // One unreadable manifest never stops the scan.
                }
            }
        }
        catch
        {
            // Missing or unreadable folder.
        }

        return result;
    }

    /// <summary>Reads the Epic Games Launcher .item manifests. They are plain JSON files.</summary>
    public static IReadOnlyList<FoundGame> ScanEpic(string? manifestDir)
    {
        var result = new List<FoundGame>();
        if (string.IsNullOrWhiteSpace(manifestDir) || !Directory.Exists(manifestDir))
        {
            return result;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(manifestDir, "*.item"))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var name = GetString(root, "DisplayName");
                    var folder = GetString(root, "InstallLocation");
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                    {
                        continue;
                    }

                    var exe = FindLikelyExe(folder, name);
                    if (exe != null)
                    {
                        result.Add(new FoundGame(Path.GetFileName(exe).ToLowerInvariant(), name.Trim(), folder, "Epic Games"));
                    }
                }
                catch
                {
                    // Skip broken manifests.
                }
            }
        }
        catch
        {
            // Missing or unreadable folder.
        }

        return result;
    }

    /// <summary>
    /// Picks the most likely game executable in a folder: a name match first, then the largest .exe
    /// in the folder or one level below it. Helper tools (setup, crash handler, anti-cheat) are skipped.
    /// </summary>
    public static string? FindLikelyExe(string folder, string displayName)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return null;
        }

        var candidates = new List<FileInfo>();
        try
        {
            candidates.AddRange(SafeExes(folder));
            foreach (var dir in Directory.EnumerateDirectories(folder))
            {
                var name = Path.GetFileName(dir);
                if (SkipFolders.Any(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                candidates.AddRange(SafeExes(dir));
            }
        }
        catch
        {
            // Return what was collected.
        }

        candidates = candidates
            .Where(f => !IsHelperName(f.Name))
            .OrderByDescending(f => f.Length)
            .ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        var wanted = Compact(displayName);
        var folderName = Compact(Path.GetFileName(folder.TrimEnd('\\', '/')));
        if (wanted.Length >= 3)
        {
            var byDisplay = candidates.FirstOrDefault(f => Compact(Path.GetFileNameWithoutExtension(f.Name)) == wanted);
            if (byDisplay != null)
            {
                return byDisplay.FullName;
            }

            var partial = candidates.FirstOrDefault(f =>
            {
                var exe = Compact(Path.GetFileNameWithoutExtension(f.Name));
                return exe.Length >= 3 && (wanted.Contains(exe, StringComparison.Ordinal) || exe.Contains(wanted, StringComparison.Ordinal));
            });
            if (partial != null)
            {
                return partial.FullName;
            }
        }

        if (folderName.Length >= 3)
        {
            var byFolder = candidates.FirstOrDefault(f => Compact(Path.GetFileNameWithoutExtension(f.Name)) == folderName);
            if (byFolder != null)
            {
                return byFolder.FullName;
            }
        }

        return candidates[0].FullName;
    }

    private static IEnumerable<FileInfo> SafeExes(string folder)
    {
        try
        {
            return new DirectoryInfo(folder)
                .EnumerateFiles("*.exe", SearchOption.TopDirectoryOnly)
                .Where(f => f.Length > 0)
                .ToList();
        }
        catch
        {
            return Array.Empty<FileInfo>();
        }
    }

    private static bool IsHelperName(string fileName)
    {
        var lower = fileName.ToLowerInvariant();
        return SkipNameParts.Any(part => lower.Contains(part, StringComparison.Ordinal));
    }

    private static bool IsSafeRelativeFolder(string? folder)
    {
        return !string.IsNullOrWhiteSpace(folder) &&
               folder.IndexOfAny(new[] { '\\', '/', ':' }) < 0 &&
               folder != "." && folder != "..";
    }

    private static string Compact(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        return new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }

    private static string? GetString(JsonElement obj, string name)
    {
        return obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
