namespace GameOptimizer.Core;

public enum AutoDetectAction
{
    None,
    Activate,
    Restore,
}

/// <summary>
/// Pure decision rules for Auto-Detect Game Mode. Kept separate from the window so the
/// start / restore / manual-restore-suppression rules can be unit tested.
/// </summary>
public static class AutoDetectPolicy
{
    /// <summary>
    /// Decides what Auto-Detect should do for the current sample.
    /// <paramref name="suppressedGames"/> holds games for which the user manually restored Windows:
    /// those games do not start Game Mode again until they exit and are launched a second time.
    /// </summary>
    public static AutoDetectAction Decide(
        bool autoDetectEnabled,
        bool gameModeActive,
        bool autoStarted,
        IReadOnlyCollection<string> detectedGames,
        IReadOnlyCollection<string> suppressedGames,
        bool busy,
        out string? triggerGame)
    {
        triggerGame = null;

        if (!autoDetectEnabled || busy)
        {
            return AutoDetectAction.None;
        }

        if (!gameModeActive)
        {
            if (detectedGames.Count == 0)
            {
                return AutoDetectAction.None;
            }

            foreach (var game in detectedGames)
            {
                if (suppressedGames.Contains(game))
                {
                    return AutoDetectAction.None;
                }
            }

            foreach (var game in detectedGames)
            {
                triggerGame = game;
                break;
            }

            return AutoDetectAction.Activate;
        }

        if (autoStarted && detectedGames.Count == 0)
        {
            return AutoDetectAction.Restore;
        }

        return AutoDetectAction.None;
    }

    /// <summary>Removes games that are no longer running from the suppression set.</summary>
    public static void PruneSuppressed(HashSet<string> suppressedGames, IReadOnlyCollection<string> detectedGames)
    {
        suppressedGames.RemoveWhere(game => !detectedGames.Contains(game, StringComparer.OrdinalIgnoreCase));
    }
}
