using GameOptimizer.Core;
using Xunit;

namespace GameOptimizer.Core.Tests;

public class ElevationPolicyTests
{
    [Fact]
    public void Decide_WhenElevated_RunsHere()
    {
        Assert.Equal(ElevationStartAction.RunHere, ElevationPolicy.Decide(true, false, false));
        Assert.Equal(ElevationStartAction.RunHere, ElevationPolicy.Decide(true, true, false));
        Assert.Equal(ElevationStartAction.RunHere, ElevationPolicy.Decide(true, true, true));
    }

    [Fact]
    public void Decide_WhenNotElevated_StartsTaskOrAsksOnce()
    {
        // The start task exists: run it and close this copy (no prompt).
        Assert.Equal(ElevationStartAction.StartTaskAndExit, ElevationPolicy.Decide(false, true, false));
        // First launch: ask Windows once with the UAC prompt.
        Assert.Equal(ElevationStartAction.PromptAndExit, ElevationPolicy.Decide(false, false, false));
        // The task already ran but this account still has no admin rights: never loop.
        Assert.Equal(ElevationStartAction.RunHereNotElevated, ElevationPolicy.Decide(false, true, true));
        Assert.Equal(ElevationStartAction.RunHereNotElevated, ElevationPolicy.Decide(false, false, true));
    }

    [Fact]
    public void HasSwitch_MatchesAnyArgument_IgnoringCase()
    {
        Assert.True(ElevationPolicy.HasSwitch(new[] { "--elevated" }, ElevationPolicy.ElevatedSwitch));
        Assert.True(ElevationPolicy.HasSwitch(new[] { "--SETUP-TASK" }, ElevationPolicy.SetupTaskSwitch));
        Assert.True(ElevationPolicy.HasSwitch(new[] { "other", "--elevated" }, ElevationPolicy.ElevatedSwitch));
        Assert.False(ElevationPolicy.HasSwitch(new[] { "--other" }, ElevationPolicy.ElevatedSwitch));
        Assert.False(ElevationPolicy.HasSwitch(Array.Empty<string>(), ElevationPolicy.ElevatedSwitch));
        Assert.False(ElevationPolicy.HasSwitch(null, ElevationPolicy.ElevatedSwitch));
    }

    [Fact]
    public void BuildTaskXml_UsesHighestRights_InteractiveToken_AndNoTrigger()
    {
        var exePath = @"C:\Games & Tools\Game Optimizer\GameOptimizer.exe";
        var xml = ElevationPolicy.BuildTaskXml(exePath, ElevationPolicy.ElevatedSwitch, @"PC\player");

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-16\"?>", xml);
        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", xml);
        Assert.Contains("<LogonType>InteractiveToken</LogonType>", xml);
        Assert.Contains("<UserId>PC\\player</UserId>", xml);
        Assert.Contains("C:\\Games &amp; Tools\\Game Optimizer\\GameOptimizer.exe", xml);
        Assert.Contains("<Arguments>--elevated</Arguments>", xml);
        Assert.Contains("<WorkingDirectory>C:\\Games &amp; Tools\\Game Optimizer</WorkingDirectory>", xml);
        Assert.Contains("<MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy>", xml);
        Assert.Contains("<AllowStartOnDemand>true</AllowStartOnDemand>", xml);
        Assert.Contains("<Enabled>true</Enabled>", xml);
        Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", xml);
        Assert.Contains("<Triggers />", xml);
        Assert.DoesNotContain("Trigger>", xml.Replace("<Triggers />", string.Empty).Replace("</Triggers>", string.Empty));
        Assert.DoesNotContain("LogonTrigger", xml);
        Assert.DoesNotContain("BootTrigger", xml);

        Assert.True(ElevationPolicy.TryReadTask(xml, out var command, out var enabled));
        Assert.Equal(exePath, command);
        Assert.True(enabled);
    }

    [Fact]
    public void GetWorkingDirectory_HandlesWindowsPathsOnEveryOS()
    {
        Assert.Equal(@"C:\Games & Tools\Game Optimizer", ElevationPolicy.GetWorkingDirectory(@"C:\Games & Tools\Game Optimizer\GameOptimizer.exe"));
        Assert.Equal(@"C:\", ElevationPolicy.GetWorkingDirectory(@"C:\GameOptimizer.exe"));
        Assert.Equal(string.Empty, ElevationPolicy.GetWorkingDirectory("GameOptimizer.exe"));
        Assert.Equal(@"D:\Apps", ElevationPolicy.GetWorkingDirectory("\"D:\\Apps\\GameOptimizer.exe\""));
    }

    [Fact]
    public void IsTaskForExe_MatchesOnlyTheSameExePath()
    {
        var xml = ElevationPolicy.BuildTaskXml(
            @"C:\Program Files\Game Optimizer\GameOptimizer.exe",
            ElevationPolicy.ElevatedSwitch,
            @"PC\player");

        Assert.True(ElevationPolicy.IsTaskForExe(xml, @"c:\program files\game optimizer\gameoptimizer.exe"));
        Assert.True(ElevationPolicy.IsTaskForExe(xml, @"C:/Program Files/Game Optimizer/GameOptimizer.exe"));
        Assert.False(ElevationPolicy.IsTaskForExe(xml, @"D:\Tools\GameOptimizer.exe"));
        Assert.False(ElevationPolicy.IsTaskForExe(xml, @"C:\Program Files\Game Optimizer\GameOptimizer.exe.bak"));

        var quoted = "<Task xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                     "<Settings><Enabled>true</Enabled></Settings>" +
                     "<Actions><Exec><Command>\"C:\\Tools\\GameOptimizer.exe\"</Command></Exec></Actions></Task>";
        Assert.True(ElevationPolicy.IsTaskForExe(quoted, @"C:\Tools\GameOptimizer.exe"));
        Assert.False(ElevationPolicy.IsTaskForExe(null, @"C:\Tools\GameOptimizer.exe"));
        Assert.False(ElevationPolicy.IsTaskForExe(string.Empty, @"C:\Tools\GameOptimizer.exe"));
        Assert.False(ElevationPolicy.IsTaskForExe("<not xml", @"C:\Tools\GameOptimizer.exe"));
        Assert.False(ElevationPolicy.IsTaskForExe("<Task><Actions /></Task>", @"C:\Tools\GameOptimizer.exe"));
    }

    [Fact]
    public void IsTaskForExe_DisabledTask_IsNotReady()
    {
        var xml = ElevationPolicy.BuildTaskXml(@"C:\App\GameOptimizer.exe", ElevationPolicy.ElevatedSwitch, @"PC\player")
            .Replace("<Enabled>true</Enabled>", "<Enabled>false</Enabled>");

        Assert.False(ElevationPolicy.IsTaskForExe(xml, @"C:\App\GameOptimizer.exe"));
    }

    [Fact]
    public void TaskArgumentsAndNames_AreStable()
    {
        // The installer uses the same task name and the same switches.
        Assert.Equal("Game Optimizer", ElevationPolicy.TaskName);
        Assert.Equal("--elevated", ElevationPolicy.ElevatedSwitch);
        Assert.Equal("--setup-task", ElevationPolicy.SetupTaskSwitch);
        Assert.Equal(new[] { "/Query", "/TN", "Game Optimizer", "/XML" }, ElevationPolicy.BuildQueryArguments());
        Assert.Equal(new[] { "/Run", "/TN", "Game Optimizer" }, ElevationPolicy.BuildRunArguments());
        Assert.Equal(
            new[] { "/Create", "/TN", "Game Optimizer", "/XML", @"C:\Temp\task.xml", "/F" },
            ElevationPolicy.BuildCreateArguments(@"C:\Temp\task.xml"));
    }
}

public class BackgroundModeTests
{
    [Fact]
    public void RunInBackground_DefaultsTrue_AndIsKeptBySanitizeAndClone()
    {
        var settings = AppSettings.CreateDefault();
        Assert.True(settings.RunInBackground);

        settings.RunInBackground = false;
        var clean = SettingsStore.Sanitize(settings);
        Assert.False(clean.RunInBackground);

        clean.RunInBackground = true;
        Assert.True(clean.Clone().RunInBackground);
    }

    [Fact]
    public void Load_OldSettingsFileWithoutBackgroundSetting_DefaultsTrue_AndSavesChoice()
    {
        var dir = Path.Combine(Path.GetTempPath(), "go-bg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, "{ \"DryRun\": false, \"CloseApps\": [\"chrome.exe\"] }");
            var store = new SettingsStore(path);

            var loaded = store.Load(out _);
            Assert.True(loaded.RunInBackground);

            loaded.RunInBackground = false;
            Assert.True(store.Save(loaded, out _));
            var again = store.Load(out _);
            Assert.False(again.RunInBackground);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Temp folder cleanup is best effort.
            }
        }
    }

    [Fact]
    public void ShowRequest_IsWrittenAndConsumedOnce()
    {
        var dir = Path.Combine(Path.GetTempPath(), "go-show-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(AppPaths.TryConsumeShowRequest(dir));
            Assert.True(AppPaths.RequestShow(dir));
            Assert.True(File.Exists(Path.Combine(dir, "show.request")));
            Assert.True(AppPaths.TryConsumeShowRequest(dir));
            Assert.False(AppPaths.TryConsumeShowRequest(dir));
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Temp folder cleanup is best effort.
            }
        }
    }
}
