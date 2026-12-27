using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

public class OverlayCatalogTests
{
    [Fact]
    public void Groups_AreValidExeNames_AndNoneAreHardcodedProtected()
    {
        Assert.True(OverlayCatalog.Groups.Count >= 4);
        foreach (var group in OverlayCatalog.Groups)
        {
            Assert.False(string.IsNullOrWhiteSpace(group.Title));
            Assert.False(string.IsNullOrWhiteSpace(group.Description));
            Assert.NotEmpty(group.Apps);
            foreach (var app in group.Apps)
            {
                Assert.Equal(app, ProcessNameRules.Normalize(app));
                Assert.False(WhitelistPolicy.IsHardcodedProtected(app), app + " is hardcoded protected");
            }
        }

        Assert.Equal(OverlayCatalog.AllApps.Count, OverlayCatalog.AllApps.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains("chrome.exe", OverlayCatalog.AllApps);
        Assert.Contains("msedgewebview2.exe", OverlayCatalog.AllApps);
        Assert.Contains("discord.exe", OverlayCatalog.AllApps);
        Assert.Contains("obs64.exe", OverlayCatalog.AllApps);
    }
}

public class ProfilePresetsTests
{
    [Fact]
    public void Competitive_ClosesBrowsersChatOverlaysAndRgb_AndUnprotectsDiscord()
    {
        var settings = AppSettings.CreateDefault();
        settings.MonitoredGames.Add("cs2.exe");
        settings.CloseApps.Add("cs2.exe");

        ProfilePresets.ApplyCompetitive(settings);

        Assert.Equal(ProfilePresets.Competitive, settings.Profile);
        Assert.Contains("chrome.exe", settings.CloseApps);
        Assert.Contains("msedgewebview2.exe", settings.CloseApps);
        Assert.Contains("discord.exe", settings.CloseApps);
        Assert.Contains("obs64.exe", settings.CloseApps);
        Assert.Contains("icue.exe", settings.CloseApps);
        Assert.DoesNotContain("cs2.exe", settings.CloseApps);
        Assert.True(settings.KeepBackgroundOffCoreZero);
        Assert.False(settings.UseAboveNormalForGames);
        Assert.False(settings.Whitelist.Single(w => w.Name == "discord.exe").Enabled);
        Assert.True(settings.Whitelist.Single(w => w.Name == "steam.exe").Enabled);
        Assert.All(settings.CloseApps, a => Assert.False(WhitelistPolicy.IsHardcodedProtected(a)));
        Assert.NotEmpty(settings.CloseHelpers);
    }

    [Fact]
    public void Chill_KeepsBrowsersChatOverlaysOpen_AndProtectsDiscord()
    {
        var settings = AppSettings.CreateDefault();
        ProfilePresets.ApplyCompetitive(settings);
        Assert.Contains("chrome.exe", settings.CloseApps);
        Assert.Contains("discord.exe", settings.CloseApps);

        ProfilePresets.ApplyChill(settings);

        Assert.Equal(ProfilePresets.Chill, settings.Profile);
        Assert.DoesNotContain("chrome.exe", settings.CloseApps);
        Assert.DoesNotContain("msedgewebview2.exe", settings.CloseApps);
        Assert.DoesNotContain("discord.exe", settings.CloseApps);
        Assert.DoesNotContain("obs64.exe", settings.CloseApps);
        Assert.DoesNotContain("icue.exe", settings.CloseApps);
        Assert.True(settings.Whitelist.Single(w => w.Name == "discord.exe").Enabled);
        Assert.True(settings.Whitelist.Single(w => w.Name == "steam.exe").Enabled);
        Assert.False(settings.KeepBackgroundOffCoreZero);
        Assert.True(settings.BoostGameProcess);
    }

    [Fact]
    public void Sanitize_KeepsNewPrioritySettings_AndRejectsUnknownProfile()
    {
        var settings = AppSettings.CreateDefault();
        settings.UseAboveNormalForGames = true;
        settings.GameCoreMask = 0x0F;
        settings.KeepBackgroundOffCoreZero = true;
        settings.Profile = "nonsense";

        var clean = SettingsStore.Sanitize(settings);

        Assert.True(clean.UseAboveNormalForGames);
        Assert.Equal(0x0F, clean.GameCoreMask);
        Assert.True(clean.KeepBackgroundOffCoreZero);
        Assert.Equal(ProfilePresets.Custom, clean.Profile);

        settings.GameCoreMask = -5;
        settings.Profile = "chill";
        clean = SettingsStore.Sanitize(settings);
        Assert.Equal(0, clean.GameCoreMask);
        Assert.Equal(ProfilePresets.Chill, clean.Profile);

        var clone = clean.Clone();
        Assert.True(clone.KeepBackgroundOffCoreZero);
        Assert.Equal(ProfilePresets.Chill, clone.Profile);
    }
}

public class CpuMasksTests
{
    [Fact]
    public void Masks_CoverTheExpectedCores()
    {
        Assert.Equal(0xFE, CpuMasks.AllExceptCoreZero(8));
        Assert.Equal(0x0F, CpuMasks.FirstHalf(8));
        Assert.Equal(0xF0, CpuMasks.LastHalf(8));
        Assert.Equal(0, CpuMasks.AllExceptCoreZero(1));
        Assert.Equal(0x07, CpuMasks.FirstHalf(6));
        Assert.Equal(0x38, CpuMasks.LastHalf(6));
        Assert.Equal(0x03, CpuMasks.FirstHalf(4));
        Assert.Equal(0x0C, CpuMasks.LastHalf(4));
    }
}

public class ShaderCacheCleanerTests
{
    [Fact]
    public void Clean_DeletesShaderFiles_AndOnlyOldTempFilesWhenAsked()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GameOptimizerCacheTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var shaderA = Path.Combine(dir, "shaderA");
            var missing = Path.Combine(dir, "missing");
            var temp = Path.Combine(dir, "temp");
            Directory.CreateDirectory(Path.Combine(shaderA, "sub"));
            Directory.CreateDirectory(temp);
            File.WriteAllText(Path.Combine(shaderA, "a.bin"), new string('x', 100));
            File.WriteAllText(Path.Combine(shaderA, "sub", "b.bin"), new string('y', 50));
            var oldTemp = Path.Combine(temp, "old.tmp");
            var newTemp = Path.Combine(temp, "new.tmp");
            File.WriteAllText(oldTemp, "old");
            File.WriteAllText(newTemp, "new");
            var now = new DateTime(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(oldTemp, now.AddDays(-10));
            File.SetLastWriteTimeUtc(newTemp, now.AddDays(-1));

            var cleaner = new ShaderCacheCleaner(new[] { shaderA, missing }, temp, () => now, TimeSpan.FromDays(7));

            var shaderOnly = cleaner.Clean(includeTemp: false);
            Assert.Equal(2, shaderOnly.FilesDeleted);
            Assert.Equal(150, shaderOnly.BytesFreed);
            Assert.Equal(0, shaderOnly.FilesSkipped);
            Assert.Single(shaderOnly.Locations);
            Assert.Null(shaderOnly.Error);
            Assert.False(File.Exists(Path.Combine(shaderA, "a.bin")));
            Assert.False(File.Exists(Path.Combine(shaderA, "sub", "b.bin")));
            Assert.True(Directory.Exists(shaderA));
            Assert.True(File.Exists(oldTemp));
            Assert.True(File.Exists(newTemp));

            var withTemp = cleaner.Clean(includeTemp: true);
            Assert.Equal(1, withTemp.FilesDeleted);
            Assert.Equal(3, withTemp.BytesFreed);
            Assert.Equal(2, withTemp.Locations.Count);
            Assert.False(File.Exists(oldTemp));
            Assert.True(File.Exists(newTemp));

            // A second run finds nothing left to delete.
            var again = cleaner.Clean(includeTemp: true);
            Assert.Equal(0, again.FilesDeleted);
            Assert.Equal(0, again.BytesFreed);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup problems.
            }
        }
    }

    [Fact]
    public void Clean_WithNoExistingFolders_ReturnsEmptyResult()
    {
        var missing = Path.Combine(Path.GetTempPath(), "GameOptimizerMissing-" + Guid.NewGuid().ToString("N"));
        var cleaner = new ShaderCacheCleaner(new[] { missing }, null, () => DateTime.UtcNow, TimeSpan.FromDays(7));

        var result = cleaner.Clean(includeTemp: true);

        Assert.Equal(0, result.FilesDeleted);
        Assert.Equal(0, result.BytesFreed);
        Assert.Empty(result.Locations);
        Assert.Null(result.Error);
    }
}
