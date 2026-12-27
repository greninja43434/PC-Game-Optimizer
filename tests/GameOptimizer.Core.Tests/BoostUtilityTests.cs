using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

public class PageFileConfigTests
{
    [Fact]
    public void Parse_ReadsEntries_AndSystemManaged()
    {
        var entries = PageFileConfig.Parse("C:\\pagefile.sys 0 0\nD:\\pagefile.sys 4096 8192\nE:\\pagefile.sys 1024 4096");

        Assert.Equal(3, entries.Count);
        Assert.True(entries[0].SystemManaged);
        Assert.Equal("C", entries[0].Drive);
        Assert.False(entries[1].SystemManaged);
        Assert.Equal(4096, entries[1].InitialMb);
        Assert.Equal(8192, entries[1].MaxMb);
        Assert.Equal("D: 4,096 to 8,192 MB", entries[1].Describe());
        Assert.Equal("C: system managed", entries[0].Describe());
    }

    [Fact]
    public void Parse_IgnoresMalformedLines()
    {
        Assert.Empty(PageFileConfig.Parse(null));
        Assert.Empty(PageFileConfig.Parse(""));
        Assert.Empty(PageFileConfig.Parse("garbage\n\n\\??\\C:\\pagefile.sys"));
    }

    [Fact]
    public void WithEntry_ReplacesSameDrive_AndKeepsOtherDrives()
    {
        var updated = PageFileConfig.WithEntry("C:\\pagefile.sys 0 0\nD:\\pagefile.sys 1024 2048", "c", 16384, 16384, out var error);

        Assert.Null(error);
        Assert.Equal("C:\\pagefile.sys 16384 16384\nD:\\pagefile.sys 1024 2048", updated);
    }

    [Fact]
    public void WithEntry_AddsMissingDrive()
    {
        var updated = PageFileConfig.WithEntry("C:\\pagefile.sys 0 0", "D:", 8192, 8192, out var error);

        Assert.Null(error);
        Assert.Equal("C:\\pagefile.sys 0 0\nD:\\pagefile.sys 8192 8192", updated);
    }

    [Fact]
    public void WithEntry_CreatesEntryWhenRawIsEmpty()
    {
        var updated = PageFileConfig.WithEntry("", "C", 4096, 8192, out var error);
        Assert.Null(error);
        Assert.Equal("C:\\pagefile.sys 4096 8192", updated);
    }

    [Theory]
    [InlineData("1", 4096, 8192)]
    [InlineData("", 4096, 8192)]
    [InlineData("CC", 4096, 8192)]
    [InlineData("C", 0, 8192)]
    [InlineData("C", 8192, 4096)]
    [InlineData("C", 4096, -1)]
    [InlineData("C", 4096, 2000000)]
    public void WithEntry_RejectsBadValues(string drive, int initial, int max)
    {
        var updated = PageFileConfig.WithEntry("C:\\pagefile.sys 0 0", drive, initial, max, out var error);
        Assert.Null(updated);
        Assert.NotNull(error);
    }
}

public class PageFileUndoStoreTests
{
    [Fact]
    public void SaveLoadClear_RoundTrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GameOptimizerPageFileTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(dir, "pagefile-backup.json");
            var store = new PageFileUndoStore(path);
            Assert.Null(store.Load());

            var undo = new PageFileUndo
            {
                PreviousRaw = "C:\\pagefile.sys 0 0",
                AppliedRaw = "C:\\pagefile.sys 16384 16384",
                ChangedAt = new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero),
            };
            Assert.True(store.Save(undo, out var error));
            Assert.Null(error);

            var loaded = new PageFileUndoStore(path).Load();
            Assert.NotNull(loaded);
            Assert.Equal("C:\\pagefile.sys 0 0", loaded!.PreviousRaw);
            Assert.Equal("C:\\pagefile.sys 16384 16384", loaded.AppliedRaw);

            store.Clear();
            Assert.Null(store.Load());
            Assert.False(File.Exists(path));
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
    public void Load_WithCorruptOrEmptyFile_ReturnsNull()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GameOptimizerPageFileTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "pagefile-backup.json");
            File.WriteAllText(path, "{ not json");
            Assert.Null(new PageFileUndoStore(path).Load());

            File.WriteAllText(path, "{ \"PreviousRaw\": \"\", \"AppliedRaw\": \"x\" }");
            Assert.Null(new PageFileUndoStore(path).Load());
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
}

public class FpsMathTests
{
    [Fact]
    public void Summarize_ComputesAverageAndOnePercentLow()
    {
        var frames = new List<double> { 10, 10, 10, 50 };
        var summary = FpsMath.Summarize(7, "cs2.exe", frames);

        Assert.Equal(7, summary.ProcessId);
        Assert.Equal("cs2.exe", summary.ProcessName);
        Assert.Equal(4, summary.Frames);
        Assert.Equal(0.08, summary.Seconds, 6);
        Assert.Equal(50, summary.AverageFps, 6);
        Assert.Equal(20, summary.OnePercentLowFps, 6); // slowest 1% is the 50 ms frame
        Assert.Equal(20, summary.AverageFrameMs, 6);
        Assert.Equal(50, summary.WorstFrameMs, 6);
    }

    [Fact]
    public void Summarize_WithHundredFrames_TakesSlowestOnePercent()
    {
        // 99 fast frames (5 ms) and 1 slow frame (100 ms). 1% low = 1000 / 100 = 10 FPS.
        var frames = Enumerable.Repeat(5.0, 99).Concat(new[] { 100.0 }).ToList();
        var summary = FpsMath.Summarize(1, "game.exe", frames);

        Assert.Equal(100, summary.Frames);
        Assert.Equal(10, summary.OnePercentLowFps, 6);
        Assert.True(summary.AverageFps > summary.OnePercentLowFps);
    }

    [Fact]
    public void Summarize_WithNoFrames_ReturnsZeros()
    {
        var summary = FpsMath.Summarize(1, "game.exe", Array.Empty<double>());
        Assert.Equal(0, summary.Frames);
        Assert.Equal(0, summary.AverageFps);
        Assert.Equal(0, summary.OnePercentLowFps);
    }

    [Fact]
    public void PerSecond_GroupsFramesByElapsedSecond()
    {
        // Ten 100 ms frames fill second 0; the eleventh frame lands in second 1.
        var frames = Enumerable.Repeat(100.0, 11).ToList();
        var buckets = FpsMath.PerSecond(frames);

        Assert.Equal(2, buckets.Count);
        Assert.Equal(0, buckets[0].Second);
        Assert.Equal(10, buckets[0].Frames);
        Assert.Equal(10, buckets[0].Fps, 6);
        Assert.Equal(100, buckets[0].AvgFrameMs, 6);
        Assert.Equal(1, buckets[1].Second);
        Assert.Equal(1, buckets[1].Frames);
    }
}

public class FpsLogWriterTests
{
    [Fact]
    public void Format_IncludesAverageOnePercentLowAndFrameTime()
    {
        var summary = FpsMath.Summarize(3, "cs2.exe", new List<double> { 10, 10, 10, 50 });
        var text = FpsLogWriter.Format(summary);

        Assert.Contains("cs2.exe", text);
        Assert.Contains("average 50 FPS", text);
        Assert.Contains("1% low 20 FPS", text);
        Assert.Contains("average frame 20.0 ms", text);
    }

    [Theory]
    [InlineData("CS2.EXE", "cs2.exe")]
    [InlineData("My Game: v2.exe", "my_game__v2.exe")]
    [InlineData("???", "game")]
    public void SafeGameName_CleansFileName(string input, string expected)
    {
        Assert.Equal(expected, FpsLogWriter.SafeGameName(input));
    }

    [Fact]
    public void TrySave_WritesSummaryAndPerSecondRows()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GameOptimizerFpsTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var frames = Enumerable.Repeat(100.0, 11).ToList();
            var result = new FpsCaptureResult(
                FpsMath.Summarize(5, "cs2.exe", frames),
                FpsMath.PerSecond(frames));

            Assert.True(FpsLogWriter.TrySave(result, dir, new DateTime(2026, 12, 27, 14, 30, 5), out var path, out var error));
            Assert.Null(error);
            Assert.NotNull(path);
            Assert.EndsWith("fps-cs2.exe-20261227-143005.csv", path);
            var text = File.ReadAllText(path!);
            Assert.Contains("# Game: cs2.exe", text);
            Assert.Contains("# Average FPS: 10.0", text);
            Assert.Contains("# 1% low FPS:", text);
            Assert.Contains("# Second,Frames,FPS,AvgFrameMs,MaxFrameMs", text);
            Assert.Contains("0,10,10.0,100.00,100.00", text);
            Assert.Contains("1,1,10.0,100.00,100.00", text);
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
}

public class BoostSettingsTests
{
    [Fact]
    public void Defaults_IncludeHelpersAndLowPriorityApps()
    {
        var defaults = AppSettings.CreateDefault();

        Assert.True(defaults.AutoCleanEnabled);
        Assert.Equal(5, defaults.AutoCleanMinutes);
        Assert.True(defaults.PauseCloudSync);
        Assert.True(defaults.BoostGameProcess);
        Assert.True(defaults.MouseTweaks);
        Assert.True(defaults.PauseDefenderScans);
        Assert.True(defaults.PauseTelemetryTasks);
        Assert.True(defaults.ApplyGameGraphics);
        Assert.True(defaults.NetworkPriority);
        Assert.NotEmpty(defaults.CloseHelpers);
        Assert.All(defaults.CloseHelpers, h => Assert.True(HelperCatalog.IsKnown(h)));
        Assert.All(HelperCatalog.Defaults, h => Assert.Contains(h, defaults.CloseHelpers));
        Assert.Contains("chrome.exe", defaults.LowerPriorityApps);
        Assert.All(CloudSyncCatalog.Apps, a => Assert.Equal(a, ProcessNameRules.Normalize(a)));
    }

    [Fact]
    public void Clone_CopiesBoostSettings()
    {
        var defaults = AppSettings.CreateDefault();
        var clone = defaults.Clone();
        clone.CloseHelpers.Clear();
        clone.LowerPriorityApps.Clear();
        clone.MouseTweaks = false;

        Assert.NotEmpty(defaults.CloseHelpers);
        Assert.NotEmpty(defaults.LowerPriorityApps);
        Assert.True(defaults.MouseTweaks);
    }

    [Fact]
    public void Sanitize_ClampsInterval_DropsUnknownHelpers_AndGamesFromLowPriority()
    {
        var settings = new AppSettings
        {
            AutoCleanMinutes = 999,
            CloseHelpers = new List<string> { "GoogleUpdate.EXE", "not-a-helper.exe", "chrome.exe" },
            LowerPriorityApps = new List<string> { "Chrome.exe", "cs2.exe", "bad|name" },
            MonitoredGames = new List<string> { "cs2.exe" },
            Whitelist = new List<WhitelistEntry>(),
            CloseApps = new List<string>(),
        };

        var clean = SettingsStore.Sanitize(settings);

        Assert.Equal(60, clean.AutoCleanMinutes);
        Assert.Equal(new[] { "googleupdate.exe" }, clean.CloseHelpers);
        Assert.Equal(new[] { "chrome.exe" }, clean.LowerPriorityApps);
    }

    [Fact]
    public void Sanitize_ClampsTooSmallInterval()
    {
        var settings = AppSettings.CreateDefault();
        settings.AutoCleanMinutes = 0;
        Assert.Equal(1, SettingsStore.Sanitize(settings).AutoCleanMinutes);
    }

    [Fact]
    public void Load_OldSettingsFileWithoutBoostFields_UsesSafeDefaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GameOptimizerSettingsTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, "{ \"DryRun\": false, \"CloseApps\": [\"chrome.exe\"] }");
            var store = new SettingsStore(path);

            var loaded = store.Load(out var warning);

            Assert.Null(warning);
            Assert.True(loaded.AutoCleanEnabled);
            Assert.True(loaded.BoostGameProcess);
            Assert.True(loaded.PauseCloudSync);
            Assert.True(loaded.PauseTelemetryTasks);
            Assert.Equal(5, loaded.AutoCleanMinutes);
            Assert.Contains("chrome.exe", loaded.CloseApps);
            Assert.Empty(loaded.CloseHelpers);
            Assert.Empty(loaded.LowerPriorityApps);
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
    public void PageLine_CatalogEntriesAreValidExeNames()
    {
        foreach (var (exe, description) in HelperCatalog.Items)
        {
            Assert.Equal(exe, ProcessNameRules.Normalize(exe));
            Assert.False(string.IsNullOrWhiteSpace(description));
        }
    }
}
