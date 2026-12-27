using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

public class ProcessNameRulesTests
{
    [Theory]
    [InlineData("chrome", "chrome.exe")]
    [InlineData("Chrome.EXE", "chrome.exe")]
    [InlineData("  cs2.exe  ", "cs2.exe")]
    [InlineData("C:\\Program Files\\Game\\Game.exe", "game.exe")]
    [InlineData("\"D:/Games/My.Game.exe\"", "my.game.exe")]
    [InlineData("ms-teams", "ms-teams.exe")]
    public void Normalize_ReturnsExpectedName(string input, string expected)
    {
        Assert.Equal(expected, ProcessNameRules.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".exe")]
    [InlineData("bad|name")]
    [InlineData("wild*card")]
    [InlineData("C:\\Games\\")]
    public void Normalize_RejectsInvalidInput(string? input)
    {
        Assert.Null(ProcessNameRules.Normalize(input));
    }

    [Fact]
    public void AreSame_IgnoresCaseAndExtension()
    {
        Assert.True(ProcessNameRules.AreSame("CS2", "cs2.exe"));
        Assert.False(ProcessNameRules.AreSame("cs2", "csgo"));
    }
}

public class WhitelistPolicyTests
{
    [Theory]
    [InlineData("explorer.exe")]
    [InlineData("dwm.exe")]
    [InlineData("csrss.exe")]
    [InlineData("winlogon.exe")]
    [InlineData("svchost.exe")]
    [InlineData("lsass.exe")]
    [InlineData("services.exe")]
    [InlineData("System")]
    [InlineData("audiodg.exe")]
    [InlineData("EasyAntiCheat.exe")]
    [InlineData("vgc.exe")]
    [InlineData("nvcontainer.exe")]
    [InlineData("RtkAudUService64.exe")]
    [InlineData("GameOptimizer.exe")]
    public void HardcodedProcesses_AreAlwaysProtected(string name)
    {
        var context = WhitelistPolicy.CreateContext(Array.Empty<string>(), Array.Empty<string>());
        Assert.True(context.IsProtected(name));
        Assert.True(WhitelistPolicy.IsHardcodedProtected(name));
    }

    [Fact]
    public void HardcodedGroups_UseNonEmptyUniqueNames()
    {
        foreach (var group in WhitelistPolicy.HardcodedGroups)
        {
            Assert.NotEmpty(group.Names);
            Assert.Equal(group.Names.Count, group.Names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(group.Names, n => Assert.True(WhitelistPolicy.IsHardcodedProtected(n), n));
        }
    }

    [Fact]
    public void SteamEpicDiscord_AreProtectedByDefault_AndCanBeUnprotected()
    {
        var defaults = AppSettings.CreateDefault();
        var enabled = defaults.Whitelist.Where(w => w.Enabled).Select(w => w.Name).ToList();
        var context = WhitelistPolicy.CreateContext(enabled, Array.Empty<string>());

        Assert.Equal(ProtectionKind.UserWhitelist, context.Evaluate("steam.exe").Kind);
        Assert.Equal(ProtectionKind.UserWhitelist, context.Evaluate("EpicGamesLauncher.exe").Kind);
        Assert.Equal(ProtectionKind.UserWhitelist, context.Evaluate("discord.exe").Kind);

        // "Unchecking" Steam removes it from the enabled list.
        var withoutSteam = enabled.Where(n => n != "steam.exe").ToList();
        var relaxed = WhitelistPolicy.CreateContext(withoutSteam, Array.Empty<string>());
        Assert.False(relaxed.IsProtected("steam.exe"));
        Assert.True(relaxed.IsProtected("epicgameslauncher.exe"));
    }

    [Fact]
    public void MonitoredGames_AreProtected()
    {
        var context = WhitelistPolicy.CreateContext(null, new[] { "CS2", "valorant.exe" });
        Assert.Equal(ProtectionKind.Game, context.Evaluate("cs2.exe").Kind);
        Assert.True(context.IsProtected("VALORANT.EXE"));
        Assert.False(context.IsProtected("chrome.exe"));
    }

    [Fact]
    public void UnknownProcess_IsNotProtected()
    {
        var context = WhitelistPolicy.CreateContext(null, null);
        var info = context.Evaluate("chrome.exe");
        Assert.False(info.IsProtected);
        Assert.Equal(ProtectionKind.None, info.Kind);
    }
}

public class StoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GameOptimizerTests-" + Guid.NewGuid().ToString("N"));

    public StoreTests()
    {
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch
        {
            // Ignore cleanup problems in temp.
        }
    }

    [Fact]
    public void MissingSettingsFile_ReturnsSafeDefaults()
    {
        var store = new SettingsStore(Path.Combine(_dir, "settings.json"));
        var settings = store.Load(out var warning);

        Assert.Null(warning);
        Assert.False(settings.AutoDetectEnabled);
        Assert.Contains("onedrive.exe", settings.CloseApps);
        Assert.Contains("teams.exe", settings.CloseApps);
        Assert.Equal(3, settings.Whitelist.Count);
        Assert.Contains(settings.Whitelist, w => w.Name == "steam.exe" && w.Enabled);
        Assert.Contains(settings.Whitelist, w => w.Name == "epicgameslauncher.exe" && w.Enabled);
        Assert.Contains(settings.Whitelist, w => w.Name == "discord.exe" && w.Enabled);
        Assert.Empty(settings.MonitoredGames);
    }

    [Fact]
    public void Settings_RoundTrip_AndSanitize()
    {
        var path = Path.Combine(_dir, "nested", "settings.json");
        var store = new SettingsStore(path);
        var settings = new AppSettings
        {
            AutoDetectEnabled = true,
            DryRun = true,
            CloseApps = new List<string> { "Chrome", "chrome.exe", "bad|name", "Teams.exe" },
            MonitoredGames = new List<string> { "C:\\Games\\CS2.exe", "cs2", "Valorant" },
            Whitelist = new List<WhitelistEntry>
            {
                new() { Name = "Steam", Enabled = false },
                new() { Name = "steam.exe", Enabled = true },
                new() { Name = "obs64", Enabled = true },
                new() { Name = "", Enabled = true },
            },
        };

        Assert.True(store.Save(settings, out var saveError));
        Assert.Null(saveError);

        var loaded = store.Load(out var warning);
        Assert.Null(warning);
        Assert.True(loaded.AutoDetectEnabled);
        Assert.True(loaded.DryRun);
        Assert.Equal(new[] { "chrome.exe", "teams.exe" }, loaded.CloseApps);
        Assert.Equal(new[] { "cs2.exe", "valorant.exe" }, loaded.MonitoredGames);
        Assert.Equal(2, loaded.Whitelist.Count);
        Assert.Equal("steam.exe", loaded.Whitelist[0].Name);
        Assert.False(loaded.Whitelist[0].Enabled);
        Assert.Equal("obs64.exe", loaded.Whitelist[1].Name);
        Assert.True(loaded.Whitelist[1].Enabled);
    }

    [Fact]
    public void EmptyPreferences_AreNotReplacedByDefaults()
    {
        var store = new SettingsStore(Path.Combine(_dir, "settings.json"));
        var settings = new AppSettings();
        Assert.True(store.Save(settings, out _));

        var loaded = store.Load(out _);
        Assert.Empty(loaded.CloseApps);
        Assert.Empty(loaded.Whitelist);
    }

    [Fact]
    public void CorruptSettingsFile_ReturnsDefaultsWithWarning()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ this is not json");
        var store = new SettingsStore(path);

        var loaded = store.Load(out var warning);
        Assert.NotNull(warning);
        Assert.Contains("onedrive.exe", loaded.CloseApps);
    }

    [Fact]
    public void State_RoundTrip_AndPendingRestore()
    {
        var path = Path.Combine(_dir, "state.json");
        var store = new StateStore(path);
        var planId = Guid.NewGuid();
        var state = new StateBackup
        {
            IsActive = true,
            AutoStarted = true,
            AutoStartedBy = "cs2.exe",
            PreviousPowerPlanGuid = planId,
            PreviousPowerPlanName = "Balanced",
            PausedServices = new List<string> { "SysMain", "sysmain", "WSearch" },
        };

        Assert.True(state.HasPendingRestore);
        Assert.True(store.Save(state, out var error));
        Assert.Null(error);

        var loaded = store.Load(out var warning);
        Assert.Null(warning);
        Assert.True(loaded.IsActive);
        Assert.True(loaded.AutoStarted);
        Assert.Equal("cs2.exe", loaded.AutoStartedBy);
        Assert.Equal(planId, loaded.PreviousPowerPlanGuid);
        Assert.Equal(new[] { "SysMain", "WSearch" }, loaded.PausedServices);
        Assert.True(loaded.HasPendingRestore);
    }

    [Fact]
    public void FreshState_HasNoPendingRestore()
    {
        var store = new StateStore(Path.Combine(_dir, "state.json"));
        var state = store.Load(out var warning);
        Assert.Null(warning);
        Assert.False(state.HasPendingRestore);
    }

    [Fact]
    public void CorruptStateFile_IsKeptAsCorruptCopy()
    {
        var path = Path.Combine(_dir, "state.json");
        File.WriteAllText(path, "not json at all");
        var store = new StateStore(path);

        var state = store.Load(out var warning);
        Assert.NotNull(warning);
        Assert.False(state.HasPendingRestore);
        Assert.True(File.Exists(path + ".corrupt"));
    }
}
