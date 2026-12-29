using System.Net;
using System.Text;
using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

public class GameProfileRulesTests
{
    [Fact]
    public void CleanProfile_ReturnsDefaultForUnknown()
    {
        Assert.Equal("Default", GameProfileRules.CleanProfile(null));
        Assert.Equal("Default", GameProfileRules.CleanProfile(""));
        Assert.Equal("Default", GameProfileRules.CleanProfile("Custom"));
        Assert.Equal("Competitive", GameProfileRules.CleanProfile("competitive"));
        Assert.Equal("Chill", GameProfileRules.CleanProfile("CHILL"));
    }

    [Fact]
    public void SetProfile_AddsChangesAndRemovesEntry()
    {
        var settings = AppSettings.CreateDefault();
        GameProfileRules.SetProfile(settings, "C:\\Games\\CS2.EXE", "Competitive");
        Assert.Single(settings.GameProfiles);
        Assert.Equal("cs2.exe", settings.GameProfiles[0].Game);
        Assert.Equal("Competitive", GameProfileRules.ProfileFor(settings, "CS2.exe"));

        GameProfileRules.SetProfile(settings, "cs2.exe", "Chill");
        Assert.Single(settings.GameProfiles);
        Assert.Equal("Chill", GameProfileRules.ProfileFor(settings, "cs2.exe"));

        GameProfileRules.SetProfile(settings, "cs2.exe", "Default");
        Assert.Empty(settings.GameProfiles);
        Assert.Equal("Default", GameProfileRules.ProfileFor(settings, "cs2.exe"));
        Assert.Equal("Default", GameProfileRules.ProfileFor(settings, null));
    }

    [Fact]
    public void EffectiveForGame_Competitive_ChangesOnlyTheCopy()
    {
        var settings = AppSettings.CreateDefault();
        var originalClose = settings.CloseApps.ToList();
        settings.KeepBackgroundOffCoreZero = false;
        GameProfileRules.SetProfile(settings, "cs2.exe", "Competitive");

        var effective = GameProfileRules.EffectiveForGame(settings, "cs2.exe");

        Assert.Contains("chrome.exe", effective.CloseApps);
        Assert.True(effective.KeepBackgroundOffCoreZero);
        Assert.Equal(string.Join(",", originalClose), string.Join(",", settings.CloseApps));
        Assert.False(settings.KeepBackgroundOffCoreZero);
        Assert.Equal(settings.Profile, effective.Profile);
    }

    [Fact]
    public void EffectiveForGame_Chill_KeepsBrowsersOpen_AndOtherGamesUseGlobal()
    {
        var settings = AppSettings.CreateDefault();
        GameProfileRules.SetProfile(settings, "cs2.exe", "Competitive");
        GameProfileRules.SetProfile(settings, "game2.exe", "Chill");

        var chill = GameProfileRules.EffectiveForGame(settings, "game2.exe");
        Assert.DoesNotContain("chrome.exe", chill.CloseApps);
        Assert.Contains("discord.exe", settings.Whitelist.Where(w => w.Enabled).Select(w => w.Name));

        var other = GameProfileRules.EffectiveForGame(settings, "other.exe");
        Assert.Equal(string.Join(",", settings.CloseApps), string.Join(",", other.CloseApps));
        Assert.Equal(settings.UseAboveNormalForGames, other.UseAboveNormalForGames);
    }

    [Fact]
    public void Sanitize_CleansProfiles_AndKeepsValidOnes()
    {
        var settings = AppSettings.CreateDefault();
        settings.GameProfiles.Add(new GameProfile { Game = "CS2.exe", Profile = "Competitive" });
        settings.GameProfiles.Add(new GameProfile { Game = "cs2.exe", Profile = "Chill" });
        settings.GameProfiles.Add(new GameProfile { Game = "bad name?.exe", Profile = "Chill" });
        settings.GameProfiles.Add(new GameProfile { Game = "game.exe", Profile = "Default" });
        settings.GameProfiles.Add(new GameProfile { Game = "game2.exe", Profile = "Chill" });

        var clone = settings.Clone();
        clone.GameProfiles.Clear();
        Assert.Equal(5, settings.GameProfiles.Count);

        var clean = SettingsStore.Sanitize(settings);
        Assert.Equal(2, clean.GameProfiles.Count);
        Assert.Equal("cs2.exe", clean.GameProfiles[0].Game);
        Assert.Equal("Competitive", clean.GameProfiles[0].Profile);
        Assert.Equal("game2.exe", clean.GameProfiles[1].Game);
        Assert.Equal("Chill", clean.GameProfiles[1].Profile);
    }
}

public class NewSettingsTests
{
    [Fact]
    public void NewOptions_Defaults_Clone_Sanitize_RoundTrip()
    {
        var settings = AppSettings.CreateDefault();
        Assert.True(settings.SkipHeavyOnBattery);
        Assert.False(settings.ShowFpsOverlay);
        Assert.Equal(120, settings.RestoreReminderMinutes);
        Assert.Empty(settings.GameProfiles);

        settings.SkipHeavyOnBattery = false;
        settings.ShowFpsOverlay = true;
        settings.RestoreReminderMinutes = 0;
        settings.RestoreReminderMinutes = 99999;
        var sanitized = SettingsStore.Sanitize(settings);
        Assert.False(sanitized.SkipHeavyOnBattery);
        Assert.True(sanitized.ShowFpsOverlay);
        Assert.Equal(720, sanitized.RestoreReminderMinutes);

        var dir = Path.Combine(Path.GetTempPath(), "go-v14-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            var store = new SettingsStore(path);
            var loaded = store.Load(out _);
            loaded.ShowFpsOverlay = true;
            loaded.RestoreReminderMinutes = 45;
            loaded.SkipHeavyOnBattery = false;
            GameProfileRules.SetProfile(loaded, "cs2.exe", "Competitive");
            Assert.True(store.Save(loaded, out _));
            var again = store.Load(out _);
            Assert.True(again.ShowFpsOverlay);
            Assert.Equal(45, again.RestoreReminderMinutes);
            Assert.False(again.SkipHeavyOnBattery);
            Assert.Equal("Competitive", GameProfileRules.ProfileFor(again, "cs2.exe"));
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }
    }
}

public class SessionStoreTests
{
    private static SessionReport Report(DateTimeOffset ended, string game, double? avg = null)
    {
        return new SessionReport
        {
            StartedAt = ended.AddMinutes(-30),
            EndedAt = ended,
            Game = game,
            AutoStarted = false,
            RamFreedMb = 256,
            AverageFps = avg,
            OnePercentLowFps = avg.HasValue ? avg.Value - 20 : null,
        };
    }

    [Fact]
    public void Add_KeepsNewestFirst_AndCapsEntries()
    {
        var dir = Path.Combine(Path.GetTempPath(), "go-sessions-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "sessions.json");
        try
        {
            var store = new SessionStore(path, maxEntries: 3);
            var start = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
            for (var i = 0; i < 5; i++)
            {
                Assert.True(store.Add(Report(start.AddHours(i), "game" + i + ".exe")));
            }

            var loaded = store.Load();
            Assert.Equal(3, loaded.Count);
            Assert.Equal("game4.exe", loaded[0].Game);
            Assert.Equal("game3.exe", loaded[1].Game);
            Assert.Equal("game2.exe", loaded[2].Game);

            Assert.True(store.Clear());
            Assert.Empty(store.Load());
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }
    }

    [Fact]
    public void Load_BrokenFile_ReturnsEmpty_AndNeverThrows()
    {
        var dir = Path.Combine(Path.GetTempPath(), "go-sessions-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "sessions.json");
            File.WriteAllText(path, "{ not json");
            Assert.Empty(new SessionStore(path).Load());
            Assert.Empty(new SessionStore(Path.Combine(dir, "missing.json")).Load());
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }
    }

    [Fact]
    public void Formatter_ShowsGameDurationAndFps()
    {
        var report = Report(new DateTimeOffset(2026, 12, 1, 14, 30, 0, TimeSpan.Zero), "cs2.exe", 144.4);
        report.StartedAt = report.EndedAt.AddMinutes(-95);
        report.OnePercentLowFps = 98.2;
        report.RamFreedMb = 1234;

        var title = SessionReportFormatter.Title(report);
        Assert.Contains("cs2.exe", title);
        Assert.Contains("1 h 35 min", title);

        var details = SessionReportFormatter.Details(report);
        Assert.Contains("1,234 MB", details);
        Assert.Contains("144 FPS average", details);
        Assert.Contains("98 FPS 1% low", details);

        Assert.Equal("under a minute", SessionReportFormatter.Duration(TimeSpan.Zero));
        Assert.Equal("5 min", SessionReportFormatter.Duration(TimeSpan.FromMinutes(5)));
        Assert.Equal("2 h", SessionReportFormatter.Duration(TimeSpan.FromHours(2)));
    }
}

public class UpdatePolicyTests
{
    [Fact]
    public void ParseVersion_ReadsTagsAndCurrentVersions()
    {
        Assert.Equal(new Version(1, 4, 0), UpdatePolicy.ParseVersion("v1.4.0"));
        Assert.Equal(new Version(1, 4, 0), UpdatePolicy.ParseVersion("1.4.0-build.6"));
        Assert.Equal(new Version(1, 4, 0), UpdatePolicy.ParseVersion("v1.4.0-build.6"));
        Assert.Equal(new Version(2, 0, 0), UpdatePolicy.ParseVersion("2.0"));
        Assert.Null(UpdatePolicy.ParseVersion(null));
        Assert.Null(UpdatePolicy.ParseVersion(""));
        Assert.Null(UpdatePolicy.ParseVersion("nightly"));
    }

    [Fact]
    public void IsNewer_ComparesVersions()
    {
        Assert.True(UpdatePolicy.IsNewer("v1.5.0", "1.4.0"));
        Assert.True(UpdatePolicy.IsNewer("v1.4.1-build.2", "1.4.0"));
        Assert.False(UpdatePolicy.IsNewer("v1.4.0-build.99", "1.4.0"));
        Assert.False(UpdatePolicy.IsNewer("v1.3.9", "1.4.0"));
        Assert.False(UpdatePolicy.IsNewer("bad", "1.4.0"));
        Assert.False(UpdatePolicy.IsNewer("1.5.0", null));
    }

    [Fact]
    public void ParseResponse_FindsInstallerAsset()
    {
        const string json = "{\"tag_name\":\"v1.5.0-build.9\",\"html_url\":\"https://example.test/release\",\"assets\":[{\"name\":\"GameOptimizer.exe\",\"browser_download_url\":\"https://example.test/GameOptimizer.exe\"},{\"name\":\"GameOptimizer-Setup-1.5.0.exe\",\"browser_download_url\":\"https://example.test/setup.exe\"}]}";
        var result = UpdatePolicy.ParseResponse(json, "1.4.0");

        Assert.True(result.Succeeded);
        Assert.True(result.UpdateAvailable);
        Assert.Equal("1.5.0", result.LatestVersion);
        Assert.Equal("1.4.0", result.CurrentVersion);
        Assert.Equal("https://example.test/setup.exe", result.DownloadUrl);
        Assert.Equal("https://example.test/release", result.ReleaseUrl);
        Assert.Null(result.Error);
    }

    [Fact]
    public void ParseResponse_SameVersion_HasNoUpdate()
    {
        const string json = "{\"tag_name\":\"v1.4.0-build.12\",\"html_url\":\"https://example.test/release\",\"assets\":[]}";
        var result = UpdatePolicy.ParseResponse(json, "1.4.0");

        Assert.True(result.Succeeded);
        Assert.False(result.UpdateAvailable);
        Assert.Null(result.DownloadUrl);
    }

    [Fact]
    public void ParseResponse_BadInput_FailsCleanly()
    {
        var empty = UpdatePolicy.ParseResponse("", "1.4.0");
        Assert.False(empty.Succeeded);
        Assert.NotNull(empty.Error);

        var bad = UpdatePolicy.ParseResponse("{ nope", "1.4.0");
        Assert.False(bad.Succeeded);

        var noTag = UpdatePolicy.ParseResponse("{}", "1.4.0");
        Assert.False(noTag.Succeeded);
        Assert.Equal(UpdatePolicy.ReleasesPage, noTag.ReleaseUrl);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body, Encoding.UTF8, "application/json"),
            });
        }
    }

    [Fact]
    public async Task Checker_UsesFeedAndReportsServerErrors()
    {
        const string okJson = "{\"tag_name\":\"v9.0.0\",\"html_url\":\"https://example.test/r\",\"assets\":[]}";
        var ok = new UpdateChecker("https://example.test/latest",
            () => new HttpClient(new StubHandler(HttpStatusCode.OK, okJson)));
        var result = await ok.CheckAsync("1.4.0");
        Assert.True(result.Succeeded);
        Assert.True(result.UpdateAvailable);
        Assert.Equal("9.0.0", result.LatestVersion);

        var bad = new UpdateChecker("https://example.test/latest",
            () => new HttpClient(new StubHandler(HttpStatusCode.Forbidden, "{}")));
        var failed = await bad.CheckAsync("1.4.0");
        Assert.False(failed.Succeeded);
        Assert.Contains("403", failed.Error);
    }
}

public class BatteryPolicyTests
{
    private static readonly BatteryStatus OnBattery80 = new(true, true, 80, false);
    private static readonly BatteryStatus PluggedIn = new(true, false, 100, false);

    [Fact]
    public void ShouldSkipHeavy_OnlyOnBattery_WhenAware()
    {
        Assert.True(BatteryPolicy.ShouldSkipHeavy(OnBattery80, batteryAware: true));
        Assert.False(BatteryPolicy.ShouldSkipHeavy(OnBattery80, batteryAware: false));
        Assert.False(BatteryPolicy.ShouldSkipHeavy(PluggedIn, batteryAware: true));
    }

    [Fact]
    public void Notice_ExplainsWhatHappened()
    {
        Assert.Equal(string.Empty, BatteryPolicy.Notice(PluggedIn, true));

        var skipped = BatteryPolicy.Notice(OnBattery80, skippedHeavy: true);
        Assert.Contains("80%", skipped);
        Assert.Contains("skipped", skipped);

        var full = BatteryPolicy.Notice(new BatteryStatus(true, true, 35, true), skippedHeavy: false);
        Assert.Contains("35%", full);
        Assert.Contains("Battery Saver is on", full);
        Assert.Contains("all Game Mode steps run", full);
    }

    [Fact]
    public void LightForBattery_TurnsOffOnlyHeavySteps()
    {
        var options = new BoostOptions
        {
            PauseCloudSync = true,
            PauseDefenderScans = true,
            PauseTelemetryTasks = true,
            BoostGameProcess = true,
            MouseTweaks = true,
            ApplyGameGraphics = true,
            NetworkPriority = true,
            GameCoreMask = 7,
        };

        var light = BatteryPolicy.LightForBattery(options);

        Assert.False(light.PauseCloudSync);
        Assert.False(light.PauseDefenderScans);
        Assert.False(light.PauseTelemetryTasks);
        Assert.True(light.BoostGameProcess);
        Assert.True(light.MouseTweaks);
        Assert.True(light.ApplyGameGraphics);
        Assert.True(light.NetworkPriority);
        Assert.Equal(7, light.GameCoreMask);
        // The original options are unchanged.
        Assert.True(options.PauseDefenderScans);
    }
}

public class GameLibraryScannerTests
{
    [Fact]
    public void ParseSteamLibraryFolders_ReadsPathsAndUnescapes()
    {
        const string vdf = "\"libraryfolders\"\n{\n \"0\"\n {\n  \"path\" \"C:\\\\Program Files (x86)\\\\Steam\"\n }\n \"1\"\n {\n  \"path\" \"D:\\\\SteamLibrary\"\n  \"apps\" { \"730\" \"1\" }\n }\n}";
        var libraries = GameLibraryScanner.ParseSteamLibraryFolders(vdf);
        Assert.Equal(2, libraries.Count);
        Assert.Equal(@"C:\Program Files (x86)\Steam", libraries[0]);
        Assert.Equal(@"D:\SteamLibrary", libraries[1]);
        Assert.Empty(GameLibraryScanner.ParseSteamLibraryFolders(""));
    }

    [Fact]
    public void Scan_SteamAndEpic_FindsGamesAndSkipsHelpers()
    {
        var root = Path.Combine(Path.GetTempPath(), "go-libs-" + Guid.NewGuid().ToString("N"));
        try
        {
            var steam = Path.Combine(root, "Steam");
            var library2 = Path.Combine(root, "Library2");
            var game1 = Path.Combine(steam, "steamapps", "common", "Cool Game");
            var game2 = Path.Combine(library2, "steamapps", "common", "Space Shooter");
            Directory.CreateDirectory(game1);
            Directory.CreateDirectory(game2);
            Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
            Directory.CreateDirectory(Path.Combine(library2, "steamapps"));
            File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                "\"libraryfolders\" { \"0\" { \"path\" \"" + library2.Replace("\\", "\\\\") + "\" } }");
            File.WriteAllText(Path.Combine(steam, "steamapps", "appmanifest_100.acf"),
                "\"AppState\" { \"name\" \"Cool Game\" \"installdir\" \"Cool Game\" }");
            File.WriteAllText(Path.Combine(library2, "steamapps", "appmanifest_200.acf"),
                "\"AppState\" { \"name\" \"Space Shooter\" \"installdir\" \"Space Shooter\" }");
            File.WriteAllBytes(Path.Combine(game1, "CoolGame.exe"), new byte[5000]);
            File.WriteAllBytes(Path.Combine(game1, "unins000.exe"), new byte[9000]);
            File.WriteAllBytes(Path.Combine(game2, "space.exe"), new byte[3000]);
            File.WriteAllBytes(Path.Combine(game2, "UnityCrashHandler64.exe"), new byte[6000]);

            var epicDir = Path.Combine(root, "EpicManifests");
            var epicGame = Path.Combine(root, "EpicGame");
            Directory.CreateDirectory(epicDir);
            Directory.CreateDirectory(epicGame);
            File.WriteAllBytes(Path.Combine(epicGame, "Rocket Game.exe"), new byte[4000]);
            File.WriteAllText(Path.Combine(epicDir, "abc.item"),
                "{\"DisplayName\":\"Rocket Game\",\"InstallLocation\":\"" + epicGame.Replace("\\", "\\\\") + "\"}");

            var extra = Path.Combine(root, "MyGame");
            Directory.CreateDirectory(extra);
            File.WriteAllBytes(Path.Combine(extra, "mygame.exe"), new byte[2500]);

            var found = GameLibraryScanner.Scan(steam, epicDir, new[] { ("My Game", extra) });

            Assert.Contains(found, g => g.ExeName == "coolgame.exe" && g.Source == "Steam");
            Assert.Contains(found, g => g.ExeName == "space.exe" && g.Source == "Steam");
            Assert.Contains(found, g => g.ExeName == "rocket game.exe" && g.Source == "Epic Games");
            Assert.Contains(found, g => g.ExeName == "mygame.exe" && g.Source == "Folder");
            Assert.DoesNotContain(found, g => g.ExeName.Contains("unins"));
            Assert.DoesNotContain(found, g => g.ExeName.Contains("crash"));
        }
        finally
        {
            try
            {
                Directory.Delete(root, true);
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }
    }

    [Fact]
    public void FindLikelyExe_MatchesDisplayName_ElseLargest()
    {
        var dir = Path.Combine(Path.GetTempPath(), "go-exe-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "launcher.exe"), new byte[1000]);
            File.WriteAllBytes(Path.Combine(dir, "Target Game.exe"), new byte[500]);
            File.WriteAllBytes(Path.Combine(dir, "setup.exe"), new byte[9000]);

            var byName = GameLibraryScanner.FindLikelyExe(dir, "Target Game");
            Assert.Equal("Target Game.exe", Path.GetFileName(byName));

            var byLargest = GameLibraryScanner.FindLikelyExe(dir, "Some Other Name");
            Assert.Equal("launcher.exe", Path.GetFileName(byLargest));

            Assert.Null(GameLibraryScanner.FindLikelyExe(Path.Combine(dir, "missing"), "x"));
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }
    }
}

public class SelfTestRunnerTests
{
    private sealed class FakeBattery : IBatteryStatus
    {
        public BatteryStatus Read() => new(true, false, 100, false);
    }

    [Fact]
    public void Run_AllChecksPass_WithoutTaskCheck()
    {
        var temp = Path.Combine(Path.GetTempPath(), "go-selftest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var checks = SelfTestRunner.Run(@"C:\Apps\GameOptimizer.exe", null, skipTask: true, temp, new FakeBattery());
            Assert.True(SelfTestRunner.AllPassed(checks), string.Join("; ", checks.Where(c => !c.Passed).Select(c => c.Name + ": " + c.Detail)));
            var text = SelfTestRunner.Format(checks, @"C:\Apps\GameOptimizer.exe");
            Assert.Contains("RESULT: PASS", text);
            Assert.Contains("[PASS] Battery status", text);
        }
        finally
        {
            try
            {
                Directory.Delete(temp, true);
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }
    }

    [Fact]
    public void Run_MissingTask_FailsTaskCheck_AndSkipPasses()
    {
        var temp = Path.Combine(Path.GetTempPath(), "go-selftest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var failed = SelfTestRunner.Run(@"C:\Apps\GameOptimizer.exe", null, skipTask: false, temp, null);
            var taskCheck = failed.Single(c => c.Name == "One-time permission task");
            Assert.False(taskCheck.Passed);
            Assert.False(SelfTestRunner.AllPassed(failed));

            var xml = ElevationPolicy.BuildTaskXml(@"C:\Apps\GameOptimizer.exe", ElevationPolicy.ElevatedSwitch, @"PC\player");
            var passed = SelfTestRunner.Run(@"C:\Apps\GameOptimizer.exe", xml, skipTask: false, temp, null);
            Assert.True(SelfTestRunner.AllPassed(passed), string.Join("; ", passed.Where(c => !c.Passed).Select(c => c.Name + ": " + c.Detail)));
        }
        finally
        {
            try
            {
                Directory.Delete(temp, true);
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }
    }

    [Fact]
    public void GetOutputPath_ReadsSwitch_OrReturnsDefault()
    {
        Assert.Equal(@"C:\Temp\out.txt", SelfTestRunner.GetOutputPath(new[] { "--self-test", @"--self-test-out=C:\Temp\out.txt" }, "fallback"));
        Assert.Equal("fallback", SelfTestRunner.GetOutputPath(new[] { "--self-test" }, "fallback"));
        Assert.Equal("fallback", SelfTestRunner.GetOutputPath(new[] { "--self-test-out=" }, "fallback"));
    }
}
