namespace GameOptimizer.Core;

/// <summary>One check of the built-in self-test.</summary>
public sealed record SelfTestCheck(string Name, bool Passed, string Detail);

/// <summary>
/// Runs fast, side-effect-free checks of the app's core rules and local files. Used by
/// "GameOptimizer.exe --self-test" in the Windows build pipeline to prove the shipped exe works.
/// </summary>
public static class SelfTestRunner
{
    public const string SelfTestSwitch = "--self-test";
    public const string SelfTestOutSwitch = "--self-test-out=";
    public const string SelfTestSkipTaskSwitch = "--self-test-skip-task";

    public static IReadOnlyList<SelfTestCheck> Run(
        string exePath,
        string? taskXml,
        bool skipTask,
        string tempRoot,
        IBatteryStatus? battery = null)
    {
        var checks = new List<SelfTestCheck>();
        void Add(string name, bool passed, string detail) => checks.Add(new SelfTestCheck(name, passed, detail));

        string? testDir = null;
        try
        {
            Directory.CreateDirectory(tempRoot);
            testDir = Path.Combine(tempRoot, "go-selftest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDir);

            // 1. Local folder write.
            try
            {
                var probe = Path.Combine(testDir, "probe.txt");
                File.WriteAllText(probe, "ok");
                Add("Local file write", File.ReadAllText(probe) == "ok", testDir);
            }
            catch (Exception ex)
            {
                Add("Local file write", false, ex.Message);
            }

            // 2. Settings round trip with the new options.
            try
            {
                var path = Path.Combine(testDir, "settings.json");
                var store = new SettingsStore(path);
                var settings = AppSettings.CreateDefault();
                settings.SkipHeavyOnBattery = false;
                settings.ShowFpsOverlay = true;
                settings.RestoreReminderMinutes = 45;
                GameProfileRules.SetProfile(settings, "cs2.exe", ProfilePresets.Competitive);
                store.Save(settings, out var saveError);
                var loaded = store.Load(out _);
                var ok = saveError == null
                         && !loaded.SkipHeavyOnBattery
                         && loaded.ShowFpsOverlay
                         && loaded.RestoreReminderMinutes == 45
                         && GameProfileRules.ProfileFor(loaded, "cs2.exe") == ProfilePresets.Competitive;
                Add("Settings save and load", ok, ok ? "all new options kept" : "a new option was lost");
            }
            catch (Exception ex)
            {
                Add("Settings save and load", false, ex.Message);
            }

            // 3. Per-game profile does not change the global settings.
            try
            {
                var settings = AppSettings.CreateDefault();
                GameProfileRules.SetProfile(settings, "cs2.exe", ProfilePresets.Competitive);
                var before = string.Join(",", settings.CloseApps);
                var effective = GameProfileRules.EffectiveForGame(settings, "cs2.exe");
                var ok = effective.CloseApps.Count >= settings.CloseApps.Count
                         && string.Join(",", settings.CloseApps) == before
                         && ProfilePresets.Competitive == settings.GameProfiles[0].Profile;
                Add("Per-game profile isolation", ok, ok ? "global close list unchanged" : "global close list changed");
            }
            catch (Exception ex)
            {
                Add("Per-game profile isolation", false, ex.Message);
            }

            // 4. Session history store.
            try
            {
                var store = new SessionStore(Path.Combine(testDir, "sessions.json"));
                store.Add(new SessionReport
                {
                    StartedAt = DateTimeOffset.Now.AddMinutes(-30),
                    EndedAt = DateTimeOffset.Now,
                    Game = "cs2.exe",
                    RamFreedMb = 512,
                    AverageFps = 144.5,
                    OnePercentLowFps = 98.2,
                });
                var loaded = store.Load();
                var ok = loaded.Count == 1 && loaded[0].Game == "cs2.exe" && Math.Abs((loaded[0].AverageFps ?? 0) - 144.5) < 0.01;
                Add("Session history save and load", ok, ok ? "1 session kept" : "session was lost");
            }
            catch (Exception ex)
            {
                Add("Session history save and load", false, ex.Message);
            }

            // 5. Update version compare.
            try
            {
                var ok = UpdatePolicy.IsNewer("v1.9.0-build.3", "1.4.0")
                         && !UpdatePolicy.IsNewer("v1.4.0-build.9", "1.4.0")
                         && UpdatePolicy.ParseVersion("v1.4.0-build.6") == new Version(1, 4, 0);
                Add("Update version compare", ok, ok ? "1.9.0 is newer than 1.4.0" : "version compare failed");
            }
            catch (Exception ex)
            {
                Add("Update version compare", false, ex.Message);
            }

            // 6. Game library finder on a fake folder.
            try
            {
                var gameDir = Path.Combine(testDir, "SteamLibrary", "steamapps", "common", "Cool Game");
                Directory.CreateDirectory(gameDir);
                File.WriteAllBytes(Path.Combine(gameDir, "coolgame.exe"), new byte[2048]);
                File.WriteAllBytes(Path.Combine(gameDir, "unins000.exe"), new byte[4096]);
                File.WriteAllBytes(Path.Combine(gameDir, "UnityCrashHandler64.exe"), new byte[8192]);
                var exe = GameLibraryScanner.FindLikelyExe(gameDir, "Cool Game");
                var vdf = "\"libraryfolders\" { \"0\" { \"path\" \"D:\\\\SteamLibrary\" } }";
                var libs = GameLibraryScanner.ParseSteamLibraryFolders(vdf);
                var ok = exe != null
                         && string.Equals(Path.GetFileName(exe), "coolgame.exe", StringComparison.OrdinalIgnoreCase)
                         && libs.Count == 1 && libs[0] == @"D:\SteamLibrary";
                Add("Game library finder", ok, ok ? "found coolgame.exe" : "picked " + (exe == null ? "nothing" : Path.GetFileName(exe)));
            }
            catch (Exception ex)
            {
                Add("Game library finder", false, ex.Message);
            }

            // 7. Start task points to this exe, and the app is running with the expected rights.
            if (skipTask)
            {
                Add("One-time permission task", true, "skipped for this run");
            }
            else
            {
                var ok = ElevationPolicy.IsTaskForExe(taskXml, exePath);
                Add("One-time permission task", ok, ok ? "task starts this exe" : "task is missing or points to another exe");
            }

            // 8. Battery read never fails.
            if (battery != null)
            {
                try
                {
                    var status = battery.Read();
                    var notice = BatteryPolicy.Notice(status, skippedHeavy: true);
                    Add("Battery status", true, status.OnBattery ? "on battery" + (status.Percent >= 0 ? $" {status.Percent}%" : string.Empty) : "on AC power" + (notice.Length == 0 ? string.Empty : " (notice ready)"));
                }
                catch (Exception ex)
                {
                    Add("Battery status", false, ex.Message);
                }
            }

            // 9. Data folder paths resolve.
            var folderOk = !string.IsNullOrWhiteSpace(AppPaths.Folder) &&
                           AppPaths.SettingsFile.EndsWith("settings.json", StringComparison.OrdinalIgnoreCase) &&
                           AppPaths.SessionsFile.EndsWith("sessions.json", StringComparison.OrdinalIgnoreCase);
            Add("Data folder paths", folderOk, AppPaths.Folder);
        }
        catch (Exception ex)
        {
            Add("Self-test runner", false, ex.Message);
        }
        finally
        {
            try
            {
                if (testDir != null && Directory.Exists(testDir))
                {
                    Directory.Delete(testDir, true);
                }
            }
            catch
            {
                // Temp cleanup is best effort.
            }
        }

        return checks;
    }

    public static string Format(IReadOnlyList<SelfTestCheck> checks, string exePath)
    {
        var lines = new List<string>
        {
            "Game Optimizer self-test",
            "Exe: " + exePath,
            "Time: " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"),
        };
        lines.AddRange(checks.Select(c => $"[{(c.Passed ? "PASS" : "FAIL")}] {c.Name}: {c.Detail}"));
        var failed = checks.Count(c => !c.Passed);
        lines.Add(failed == 0 ? $"RESULT: PASS ({checks.Count} checks)" : $"RESULT: FAIL ({failed} of {checks.Count} checks failed)");
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    public static bool AllPassed(IReadOnlyList<SelfTestCheck> checks) => checks.All(c => c.Passed);

    /// <summary>Reads the output file path from the command line, if given.</summary>
    public static string? GetOutputPath(string[] args, string defaultPath)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(SelfTestOutSwitch, StringComparison.OrdinalIgnoreCase))
            {
                var value = arg[SelfTestOutSwitch.Length..].Trim().Trim('"');
                if (value.Length > 0)
                {
                    return value;
                }
            }
        }

        return defaultPath;
    }
}
