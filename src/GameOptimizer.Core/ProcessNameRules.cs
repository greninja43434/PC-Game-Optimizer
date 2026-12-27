namespace GameOptimizer.Core;

/// <summary>Normalizes and validates executable names typed by users or read from processes.</summary>
public static class ProcessNameRules
{
    private static readonly char[] InvalidChars = BuildInvalidChars();

    private static char[] BuildInvalidChars()
    {
        var chars = new List<char> { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };
        for (var c = '\u0000'; c <= '\u001F'; c++)
        {
            chars.Add(c);
        }

        return chars.ToArray();
    }

    /// <summary>
    /// Converts user input such as "C:\Games\CS2.EXE" or "cs2" into "cs2.exe".
    /// Returns null when the input is empty or not a valid executable file name.
    /// </summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = raw.Trim().Trim('"').Trim();
        if (value.Length == 0)
        {
            return null;
        }

        var slash = value.LastIndexOfAny(new[] { '\\', '/' });
        if (slash >= 0)
        {
            value = value[(slash + 1)..];
        }

        value = value.Trim();
        if (value.Length == 0 || value.Length > 120)
        {
            return null;
        }

        if (value.IndexOfAny(InvalidChars) >= 0)
        {
            return null;
        }

        if (!value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            value += ".exe";
        }

        if (value.Length <= 4 || value.StartsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return value.ToLowerInvariant();
    }

    /// <summary>Returns true when two names refer to the same executable.</summary>
    public static bool AreSame(string? left, string? right)
    {
        var a = Normalize(left);
        var b = Normalize(right);
        return a != null && b != null && string.Equals(a, b, StringComparison.Ordinal);
    }
}
