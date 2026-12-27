using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

public class AutoDetectPolicyTests
{
    private static AutoDetectAction Decide(
        bool enabled,
        bool active,
        bool autoStarted,
        IReadOnlyCollection<string> detected,
        IReadOnlyCollection<string> suppressed,
        out string? trigger,
        bool busy = false)
    {
        return AutoDetectPolicy.Decide(enabled, active, autoStarted, detected, suppressed, busy, out trigger);
    }

    [Fact]
    public void DisabledOrBusy_DoesNothing()
    {
        Assert.Equal(AutoDetectAction.None, Decide(false, false, false, new[] { "cs2.exe" }, Array.Empty<string>(), out var trigger));
        Assert.Null(trigger);

        Assert.Equal(AutoDetectAction.None, Decide(true, false, false, new[] { "cs2.exe" }, Array.Empty<string>(), out trigger, busy: true));
        Assert.Null(trigger);
    }

    [Fact]
    public void Inactive_WithMonitoredGame_ActivatesWithFirstGame()
    {
        var action = Decide(true, false, false, new[] { "cs2.exe", "valorant.exe" }, Array.Empty<string>(), out var trigger);
        Assert.Equal(AutoDetectAction.Activate, action);
        Assert.Equal("cs2.exe", trigger);
    }

    [Fact]
    public void Inactive_WithoutMonitoredGame_DoesNothing()
    {
        Assert.Equal(AutoDetectAction.None, Decide(true, false, false, Array.Empty<string>(), Array.Empty<string>(), out _));
    }

    [Fact]
    public void Inactive_WithSuppressedGame_DoesNotReactivate()
    {
        var action = Decide(true, false, false, new[] { "cs2.exe" }, new[] { "cs2.exe" }, out var trigger);
        Assert.Equal(AutoDetectAction.None, action);
        Assert.Null(trigger);

        // One suppressed game is enough to keep the whole set off.
        action = Decide(true, false, false, new[] { "cs2.exe", "valorant.exe" }, new[] { "cs2.exe" }, out _);
        Assert.Equal(AutoDetectAction.None, action);
    }

    [Fact]
    public void ActiveAndAutoStarted_RestoresOnlyWhenAllGamesClosed()
    {
        Assert.Equal(AutoDetectAction.None, Decide(true, true, true, new[] { "cs2.exe" }, Array.Empty<string>(), out _));
        Assert.Equal(AutoDetectAction.Restore, Decide(true, true, true, Array.Empty<string>(), Array.Empty<string>(), out _));
    }

    [Fact]
    public void ActiveButNotAutoStarted_NeverAutoRestores()
    {
        Assert.Equal(AutoDetectAction.None, Decide(true, true, false, Array.Empty<string>(), Array.Empty<string>(), out _));
        Assert.Equal(AutoDetectAction.None, Decide(true, true, false, new[] { "cs2.exe" }, Array.Empty<string>(), out _));
    }

    [Fact]
    public void ManualRestoreSuppressesGame_UntilItClosesAndStartsAgain()
    {
        var suppressed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var running = new[] { "cs2.exe" };

        // The user starts Game Mode manually while the game runs, then clicks Restore Windows.
        // RestoreAsync records every monitored game that is still running as suppressed.
        foreach (var game in running)
        {
            suppressed.Add(game);
        }

        Assert.Equal(AutoDetectAction.None, Decide(true, false, false, running, suppressed, out _));

        // Next ticks while the game keeps running: still off.
        Assert.Equal(AutoDetectAction.None, Decide(true, false, false, running, suppressed, out _));

        // The game exits: pruning removes the suppression and nothing is started.
        AutoDetectPolicy.PruneSuppressed(suppressed, Array.Empty<string>());
        Assert.Empty(suppressed);
        Assert.Equal(AutoDetectAction.None, Decide(true, false, false, Array.Empty<string>(), suppressed, out _));

        // The game launches again: Auto-Detect starts Game Mode.
        var action = Decide(true, false, false, running, suppressed, out var trigger);
        Assert.Equal(AutoDetectAction.Activate, action);
        Assert.Equal("cs2.exe", trigger);
    }

    [Fact]
    public void PruneSuppressed_KeepsGamesThatStillRun_IgnoringCase()
    {
        var suppressed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CS2.exe", "valorant.exe" };
        AutoDetectPolicy.PruneSuppressed(suppressed, new[] { "cs2.exe" });
        Assert.Equal(new[] { "CS2.exe" }, suppressed.ToArray());
    }
}
