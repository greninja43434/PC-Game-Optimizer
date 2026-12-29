using System.ComponentModel;
using System.Diagnostics;
using GameOptimizer.Core;
using GameOptimizer.UI;

namespace GameOptimizer;

internal static class Program
{
    private static Mutex? _instanceMutex;

    /// <summary>Message for the activity log about the one-time permission setup. Set before MainForm starts.</summary>
    internal static string? StartupNotice;

    [STAThread]
    private static void Main(string[] args)
    {
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var elevation = new WindowsElevationTask();

        // Build check: proves the shipped exe starts and its core rules work, then exits with code 0 or 1.
        if (ElevationPolicy.HasSwitch(args, SelfTestRunner.SelfTestSwitch))
        {
            RunSelfTest(args, exePath, elevation);
            return;
        }

        // Installer helper: Setup runs "GameOptimizer.exe --setup-task" while Setup is still elevated.
        // It only creates the start task, then exits without a window.
        if (ElevationPolicy.HasSwitch(args, ElevationPolicy.SetupTaskSwitch))
        {
            elevation.Register(exePath, ElevationPolicy.ElevatedSwitch, out _);
            return;
        }

        ApplicationConfiguration.Initialize();

        var isElevated = elevation.IsCurrentProcessElevated();
        var launchedByTask = ElevationPolicy.HasSwitch(args, ElevationPolicy.ElevatedSwitch);
        if (!isElevated)
        {
            // First launch: the task does not exist yet, so ask Windows once with the UAC prompt.
            // Later launches: start the task, which opens the app with administrator rights and no prompt.
            var taskReady = !launchedByTask && elevation.IsTaskRegisteredForCurrentExe(exePath, out _);
            var action = ElevationPolicy.Decide(isElevated: false, taskReady: taskReady, launchedByTask: launchedByTask);
            if (action == ElevationStartAction.StartTaskAndExit)
            {
                if (elevation.Run(out _))
                {
                    return;
                }

                action = ElevationStartAction.PromptAndExit;
            }

            if (action == ElevationStartAction.PromptAndExit)
            {
                StartElevatedCopy(exePath);
                return;
            }

            StartupNotice = ElevationPolicy.NotElevatedNotice;
        }

        var alreadyRunning = false;
        try
        {
            _instanceMutex = new Mutex(initiallyOwned: true, @"Local\GameOptimizer.SingleInstance", out var createdNew);
            alreadyRunning = !createdNew;
        }
        catch
        {
            // If the mutex cannot be created, keep starting normally.
        }

        if (alreadyRunning)
        {
            // Another copy is open, maybe hidden in the tray. Ask it to show its window and close quietly.
            if (!AppPaths.RequestShow())
            {
                MessageBox.Show(
                    "Game Optimizer is already running. Look for its icon in the system tray.",
                    "Game Optimizer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            return;
        }

        if (isElevated)
        {
            // Make sure the next launch skips the UAC prompt too (portable first run, or a moved exe).
            if (!elevation.IsTaskRegisteredForCurrentExe(exePath, out _))
            {
                StartupNotice = elevation.Register(exePath, ElevationPolicy.ElevatedSwitch, out var taskError)
                    ? ElevationPolicy.TaskReadyNotice
                    : ElevationPolicy.TaskFailedNotice + (taskError ?? "unknown error");
            }
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HandleFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => HandleFatalError(e.ExceptionObject as Exception);

        Application.Run(new MainForm());
        GC.KeepAlive(_instanceMutex);
    }

    /// <summary>Runs the built-in self-test, writes a small report and exits with 0 (pass) or 1 (fail).</summary>
    private static void RunSelfTest(string[] args, string exePath, WindowsElevationTask elevation)
    {
        var skipTask = ElevationPolicy.HasSwitch(args, SelfTestRunner.SelfTestSkipTaskSwitch);
        string? taskXml = null;
        if (!skipTask)
        {
            elevation.TryQueryTaskXml(out taskXml, out _);
        }

        IBatteryStatus? battery = OperatingSystem.IsWindows() ? new WindowsBatteryStatus() : null;
        var checks = SelfTestRunner.Run(exePath, taskXml, skipTask, Path.GetTempPath(), battery);
        var text = SelfTestRunner.Format(checks, exePath);
        var outPath = SelfTestRunner.GetOutputPath(args, AppPaths.SelfTestFile) ?? AppPaths.SelfTestFile;
        try
        {
            var directory = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outPath, text);
        }
        catch
        {
            // The exit code still reports the result.
        }

        Environment.Exit(SelfTestRunner.AllPassed(checks) ? 0 : 1);
    }

    /// <summary>Asks Windows for administrator rights with the standard prompt and opens a new copy.</summary>
    private static void StartElevatedCopy(string exePath)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = ElevationPolicy.GetWorkingDirectory(exePath),
            };
            Process.Start(psi);
        }
        catch (Win32Exception)
        {
            // The user declined the administrator prompt.
        }
        catch
        {
            // Starting the elevated copy is best effort. The next launch tries again.
        }
    }

    private static void HandleFatalError(Exception? exception)
    {
        // Best effort: put Windows back before the process ends.
        try
        {
            MainForm.TryEmergencyRestore();
        }
        catch
        {
            // The state backup stays on disk for recovery on next launch.
        }

        try
        {
            MessageBox.Show(
                "Game Optimizer hit an unexpected error:\n\n" + (exception?.Message ?? "Unknown error") +
                "\n\nGame Mode was restored when possible. Any pending restore is saved in %APPDATA%\\GameOptimizer\\state.json and will be offered the next time you open Game Optimizer.",
                "Game Optimizer",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch
        {
            // Nothing else can be shown.
        }

        Environment.Exit(1);
    }
}
