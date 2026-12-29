using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;

namespace GameOptimizer.Core;

/// <summary>What the app should do at startup so it runs with administrator rights without asking again.</summary>
public enum ElevationStartAction
{
    /// <summary>Start normally with the current rights.</summary>
    RunHere,

    /// <summary>The start task did not give administrator rights (for example a standard user account). Start normally, without looping.</summary>
    RunHereNotElevated,

    /// <summary>Run the "Game Optimizer" scheduled task (which starts the app with the highest rights) and close this copy.</summary>
    StartTaskAndExit,

    /// <summary>Ask Windows once with the User Account Control prompt and close this copy.</summary>
    PromptAndExit,
}

/// <summary>
/// One-time permission setup. A Windows scheduled task ("Game Optimizer") starts the app with the
/// highest rights the user has. The task is created once while the app is elevated (first launch
/// or Setup). After that, each launch starts the task, so Windows does not show the User Account
/// Control prompt again.
/// </summary>
public static class ElevationPolicy
{
    public const string TaskName = "Game Optimizer";
    public const string TaskUri = @"\Game Optimizer";
    public const string ElevatedSwitch = "--elevated";
    public const string SetupTaskSwitch = "--setup-task";
    public const string TaskDescription = "Starts Game Optimizer with administrator rights so Windows does not ask for permission again.";
    public const string TaskReadyNotice = "One-time permission setup is done. Next time Game Optimizer starts without a Windows permission prompt.";
    public const string TaskFailedNotice = "Could not set up start without a Windows permission prompt: ";
    public const string NotElevatedNotice = "Game Optimizer is not running as administrator. Steps that need administrator rights may fail.";

    /// <summary>Decides how this launch gets administrator rights.</summary>
    public static ElevationStartAction Decide(bool isElevated, bool taskReady, bool launchedByTask)
    {
        if (isElevated)
        {
            return ElevationStartAction.RunHere;
        }

        // The task already ran but this account still has no administrator rights. Never loop.
        if (launchedByTask)
        {
            return ElevationStartAction.RunHereNotElevated;
        }

        return taskReady ? ElevationStartAction.StartTaskAndExit : ElevationStartAction.PromptAndExit;
    }

    /// <summary>True when the argument list contains the switch (case-insensitive).</summary>
    public static bool HasSwitch(string[]? args, string name)
    {
        return args != null && args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True when the current process has administrator rights.</summary>
    public static bool IsCurrentProcessElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Folder part of a Windows path, without the file name. Works the same on every OS.</summary>
    public static string GetWorkingDirectory(string exePath)
    {
        var trimmed = (exePath ?? string.Empty).Trim().Trim('"');
        var index = trimmed.LastIndexOfAny(new[] { '\\', '/' });
        if (index <= 0)
        {
            return string.Empty;
        }

        // "C:\GameOptimizer.exe" keeps the root backslash: "C:\".
        return index == 2 && trimmed[1] == ':' ? trimmed.Substring(0, 3) : trimmed.Substring(0, index);
    }

    private static string NormalizePath(string path)
    {
        return (path ?? string.Empty).Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
    }

    /// <summary>
    /// Builds the Task Scheduler XML. The task has no trigger: it only runs on demand.
    /// It runs as the current user (interactive token) with the highest rights available.
    /// </summary>
    public static string BuildTaskXml(string exePath, string arguments, string userId)
    {
        var ns = (XNamespace)"http://schemas.microsoft.com/windows/2004/02/mit/task";
        var task = new XElement(
            ns + "Task",
            new XAttribute("version", "1.2"),
            new XElement(
                ns + "RegistrationInfo",
                new XElement(ns + "Description", TaskDescription),
                new XElement(ns + "URI", TaskUri)),
            new XElement(ns + "Triggers"),
            new XElement(
                ns + "Principals",
                new XElement(
                    ns + "Principal",
                    new XAttribute("id", "Author"),
                    new XElement(ns + "UserId", userId),
                    new XElement(ns + "LogonType", "InteractiveToken"),
                    new XElement(ns + "RunLevel", "HighestAvailable"))),
            new XElement(
                ns + "Settings",
                new XElement(ns + "MultipleInstancesPolicy", "Parallel"),
                new XElement(ns + "DisallowStartIfOnBatteries", "false"),
                new XElement(ns + "StopIfGoingOnBatteries", "false"),
                new XElement(ns + "AllowHardTerminate", "true"),
                new XElement(ns + "StartWhenAvailable", "false"),
                new XElement(ns + "RunOnlyIfNetworkAvailable", "false"),
                new XElement(
                    ns + "IdleSettings",
                    new XElement(ns + "StopOnIdleEnd", "false"),
                    new XElement(ns + "RestartOnIdle", "false")),
                new XElement(ns + "AllowStartOnDemand", "true"),
                new XElement(ns + "Enabled", "true"),
                new XElement(ns + "Hidden", "false"),
                new XElement(ns + "RunOnlyIfIdle", "false"),
                new XElement(ns + "WakeToRun", "false"),
                new XElement(ns + "ExecutionTimeLimit", "PT0S"),
                new XElement(ns + "Priority", "7")),
            new XElement(
                ns + "Actions",
                new XAttribute("Context", "Author"),
                new XElement(
                    ns + "Exec",
                    new XElement(ns + "Command", exePath),
                    new XElement(ns + "Arguments", arguments),
                    new XElement(ns + "WorkingDirectory", GetWorkingDirectory(exePath)))));

        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>" + Environment.NewLine + task.ToString(SaveOptions.None);
    }

    /// <summary>Reads the program path and enabled flag from a task XML exported by schtasks.</summary>
    public static bool TryReadTask(string? taskXml, out string command, out bool enabled)
    {
        command = string.Empty;
        enabled = true;
        if (string.IsNullOrWhiteSpace(taskXml))
        {
            return false;
        }

        try
        {
            var doc = XDocument.Parse(taskXml);
            var exec = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Exec");
            var commandText = exec?.Elements().FirstOrDefault(e => e.Name.LocalName == "Command")?.Value;
            if (string.IsNullOrWhiteSpace(commandText))
            {
                return false;
            }

            command = commandText.Trim().Trim('"').Trim();
            if (command.Length == 0)
            {
                return false;
            }

            var enabledText = doc.Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "Settings")?
                .Elements()
                .FirstOrDefault(e => e.Name.LocalName == "Enabled")?
                .Value;
            enabled = enabledText == null || !string.Equals(enabledText.Trim(), "false", StringComparison.OrdinalIgnoreCase);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>True when the task exists, is enabled and starts this exact copy of Game Optimizer.</summary>
    public static bool IsTaskForExe(string? taskXml, string exePath)
    {
        if (!TryReadTask(taskXml, out var command, out var enabled) || !enabled)
        {
            return false;
        }

        return string.Equals(NormalizePath(command), NormalizePath(exePath), StringComparison.OrdinalIgnoreCase);
    }

    public static string[] BuildQueryArguments() => new[] { "/Query", "/TN", TaskName, "/XML" };

    public static string[] BuildCreateArguments(string xmlPath) => new[] { "/Create", "/TN", TaskName, "/XML", xmlPath, "/F" };

    public static string[] BuildRunArguments() => new[] { "/Run", "/TN", TaskName };
}

/// <summary>Windows implementation of the "Game Optimizer" start task, using the built-in schtasks.exe tool.</summary>
public sealed class WindowsElevationTask
{
    public bool IsCurrentProcessElevated() => ElevationPolicy.IsCurrentProcessElevated();

    /// <summary>True when a task starts this copy of the exe and is enabled. Never throws.</summary>
    public bool IsTaskRegisteredForCurrentExe(string exePath, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        if (!TryRunSchtasks(ElevationPolicy.BuildQueryArguments(), out var output, out var failure))
        {
            error = failure;
            return false;
        }

        if (!ElevationPolicy.IsTaskForExe(output, exePath))
        {
            error = "The start task is not registered for this copy of Game Optimizer.";
            return false;
        }

        return true;
    }

    /// <summary>Returns the raw task XML that is registered for the start task. Never throws.</summary>
    public bool TryQueryTaskXml(out string? taskXml, out string? error)
    {
        taskXml = null;
        if (!TryRunSchtasks(ElevationPolicy.BuildQueryArguments(), out var output, out error))
        {
            return false;
        }

        taskXml = output;
        return true;
    }

    /// <summary>Creates or replaces the start task. Needs administrator rights. Never throws.</summary>
    public bool Register(string exePath, string arguments, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(exePath))
        {
            error = "The Game Optimizer path is unknown.";
            return false;
        }

        var temp = Path.Combine(Path.GetTempPath(), $"GameOptimizer-task-{Environment.ProcessId}.xml");
        try
        {
            var userId = WindowsIdentity.GetCurrent().Name;
            var xml = ElevationPolicy.BuildTaskXml(exePath, arguments, userId);
            // Task Scheduler exports UTF-16 XML, so write the same encoding.
            File.WriteAllText(temp, xml, Encoding.Unicode);
            return TryRunSchtasks(ElevationPolicy.BuildCreateArguments(temp), out _, out error);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
            catch
            {
                // A leftover temp file is harmless.
            }
        }
    }

    /// <summary>Runs the start task on demand. Works without a prompt. Never throws.</summary>
    public bool Run(out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        return TryRunSchtasks(ElevationPolicy.BuildRunArguments(), out _, out error);
    }

    private static bool TryRunSchtasks(string[] args, out string output, out string? error)
    {
        output = string.Empty;
        error = null;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var arg in args)
            {
                psi.ArgumentList.Add(arg);
            }

            using var process = Process.Start(psi);
            if (process == null)
            {
                error = "schtasks.exe could not be started.";
                return false;
            }

            var errorTask = process.StandardError.ReadToEndAsync();
            output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(15000))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Best effort.
                }

                error = "The Windows task command took too long.";
                return false;
            }

            var errorText = string.Empty;
            try
            {
                if (errorTask.Wait(1500))
                {
                    errorText = errorTask.Result;
                }
            }
            catch
            {
                // Ignore stderr read problems.
            }

            if (process.ExitCode != 0)
            {
                var message = errorText.Trim();
                error = string.IsNullOrEmpty(message) ? $"The Windows task command failed (exit code {process.ExitCode})." : message;
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
