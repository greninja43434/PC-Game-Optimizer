using System.Text.Json;

namespace GameOptimizer.Core;

/// <summary>The old page file value, kept so the user can undo a page file change at any time.</summary>
public sealed class PageFileUndo
{
    public string PreviousRaw { get; set; } = string.Empty;
    public string AppliedRaw { get; set; } = string.Empty;
    public DateTimeOffset ChangedAt { get; set; }
}

/// <summary>
/// Stores the page file undo record in its own file (%APPDATA%\GameOptimizer\pagefile-backup.json).
/// A page file change is a normal Windows setting that stays until the user undoes it, so it is
/// separate from the Game Mode session backup and from the exit / emergency restore.
/// </summary>
public sealed class PageFileUndoStore
{
    private readonly string _path;

    public PageFileUndoStore(string path)
    {
        _path = path;
    }

    public PageFileUndo? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var undo = JsonSerializer.Deserialize<PageFileUndo>(File.ReadAllText(_path), JsonDefaults.Options);
            return undo != null && !string.IsNullOrEmpty(undo.PreviousRaw) ? undo : null;
        }
        catch
        {
            return null;
        }
    }

    public bool Save(PageFileUndo undo, out string? error)
    {
        error = null;
        try
        {
            AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(undo, JsonDefaults.Options));
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch
        {
            // A leftover undo file is harmless.
        }
    }
}

/// <summary>Pure parsing and editing of the Windows "PagingFiles" registry value.</summary>
public static class PageFileConfig
{
    public const int MaxSizeMb = 1_048_576;

    /// <summary>Parses raw text such as "C:\pagefile.sys 4096 8192" (one entry per line).</summary>
    public static List<PageFileEntry> Parse(string? raw)
    {
        var list = new List<PageFileEntry>();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return list;
        }

        foreach (var line in raw.Split('\n'))
        {
            var entry = ParseLine(line);
            if (entry != null)
            {
                list.Add(entry);
            }
        }

        return list;
    }

    /// <summary>
    /// Returns new raw text with the entry for <paramref name="drive"/> set to the given size.
    /// Other drives are kept as they are. Returns null with an error when the input is not valid.
    /// </summary>
    public static string? WithEntry(string raw, string drive, int initialMb, int maxMb, out string? error)
    {
        error = null;
        var letter = NormalizeDrive(drive);
        if (letter == null)
        {
            error = "Choose a drive letter from A to Z.";
            return null;
        }

        if (initialMb < 1 || maxMb < 1 || initialMb > MaxSizeMb || maxMb > MaxSizeMb)
        {
            error = $"The page file size must be between 1 and {MaxSizeMb:N0} MB.";
            return null;
        }

        if (initialMb > maxMb)
        {
            error = "The initial size cannot be larger than the maximum size.";
            return null;
        }

        var lines = new List<string>();
        var replaced = false;
        foreach (var line in (raw ?? string.Empty).Split('\n'))
        {
            var entry = ParseLine(line);
            if (entry == null)
            {
                continue;
            }

            if (string.Equals(entry.Drive, letter, StringComparison.OrdinalIgnoreCase))
            {
                lines.Add($"{letter}:\\pagefile.sys {initialMb} {maxMb}");
                replaced = true;
            }
            else
            {
                lines.Add(line.Trim());
            }
        }

        if (!replaced)
        {
            lines.Add($"{letter}:\\pagefile.sys {initialMb} {maxMb}");
        }

        return string.Join("\n", lines);
    }

    public static string? NormalizeDrive(string? drive)
    {
        if (string.IsNullOrWhiteSpace(drive))
        {
            return null;
        }

        var value = drive.Trim().TrimEnd(':', '\\', '/').ToUpperInvariant();
        return value.Length == 1 && value[0] >= 'A' && value[0] <= 'Z' ? value : null;
    }

    private static PageFileEntry? ParseLine(string line)
    {
        var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
        {
            return null;
        }

        var path = parts[0];
        var drive = NormalizeDrive(path.Length > 0 ? path[..1] : null);
        if (drive == null)
        {
            return null;
        }

        if (!int.TryParse(parts[1], out var initial) || !int.TryParse(parts[2], out var max))
        {
            return null;
        }

        return new PageFileEntry
        {
            Drive = drive,
            InitialMb = Math.Max(0, initial),
            MaxMb = Math.Max(0, max),
        };
    }
}
