using System.ComponentModel;
using System.Runtime.Versioning;
using System.ServiceProcess;
using TimeoutException = System.ServiceProcess.TimeoutException;

namespace GameOptimizer.Core;

/// <summary>
/// Pauses a short, conservative list of non-critical services and starts them again on restore.
/// Service start types are never changed, so Windows Update and other features work normally afterwards.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsServiceManager : IServiceManager
{
    private static readonly string[] Targets =
    {
        "SysMain",           // Superfetch / prefetch cache
        "WSearch",           // Windows Search indexing
        "wuauserv",          // Windows Update (temporarily paused, started again on restore)
        "BITS",              // Background Intelligent Transfer Service
        "DoSvc",             // Delivery Optimization
        "MapsBroker",        // Downloaded Maps Manager
        "DiagTrack",         // Connected User Experiences and Telemetry
        "dmwappushservice",  // WAP Push Message Routing
    };

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(12);

    public IReadOnlyList<string> TargetServiceNames => Targets;

    public IReadOnlyList<ServiceInfo> GetRunningTargets()
    {
        var list = new List<ServiceInfo>();
        if (!OperatingSystem.IsWindows())
        {
            return list;
        }

        foreach (var name in Targets)
        {
            try
            {
                using var controller = new ServiceController(name);
                if (controller.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending)
                {
                    list.Add(new ServiceInfo(name, SafeDisplayName(controller, name)));
                }
            }
            catch
            {
                // Missing or unreadable services are skipped.
            }
        }

        return list;
    }

    public ServiceStopResult Stop(string serviceName)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new ServiceStopResult(ServiceStopOutcome.NotFound, serviceName, "Windows only.");
        }

        var display = serviceName;
        try
        {
            using var controller = new ServiceController(serviceName);
            var status = controller.Status;
            display = SafeDisplayName(controller, serviceName);

            if (status == ServiceControllerStatus.Stopped)
            {
                return new ServiceStopResult(ServiceStopOutcome.AlreadyStopped, display);
            }

            if (status == ServiceControllerStatus.StopPending)
            {
                WaitForStatus(controller, ServiceControllerStatus.Stopped, StopTimeout);
                return new ServiceStopResult(ServiceStopOutcome.Stopped, display);
            }

            try
            {
                controller.Stop();
            }
            catch (InvalidOperationException ex) when (IsNotFound(ex))
            {
                return new ServiceStopResult(ServiceStopOutcome.NotFound, display, ex.Message);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                return new ServiceStopResult(ServiceStopOutcome.Failed, display, ex.Message);
            }

            try
            {
                controller.WaitForStatus(ServiceControllerStatus.Stopped, StopTimeout);
                return new ServiceStopResult(ServiceStopOutcome.Stopped, display);
            }
            catch (TimeoutException)
            {
                // The stop was accepted. Keep it in the restore list; starting it again later is harmless.
                return new ServiceStopResult(ServiceStopOutcome.Stopped, display, "Stop is still pending.");
            }
            catch (InvalidOperationException ex) when (IsNotFound(ex))
            {
                return new ServiceStopResult(ServiceStopOutcome.NotFound, display, ex.Message);
            }
        }
        catch (InvalidOperationException ex) when (IsNotFound(ex))
        {
            return new ServiceStopResult(ServiceStopOutcome.NotFound, display, ex.Message);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorServiceDoesNotExist)
        {
            return new ServiceStopResult(ServiceStopOutcome.NotFound, display, ex.Message);
        }
        catch (Exception ex)
        {
            return new ServiceStopResult(ServiceStopOutcome.Failed, display, ex.Message);
        }
    }

    public ServiceStartResult Start(string serviceName)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new ServiceStartResult(ServiceStartOutcome.NotFound, "Windows only.");
        }

        try
        {
            using var controller = new ServiceController(serviceName);
            var status = controller.Status;

            if (status == ServiceControllerStatus.Running)
            {
                return new ServiceStartResult(ServiceStartOutcome.AlreadyRunning);
            }

            if (status == ServiceControllerStatus.StartPending)
            {
                try
                {
                    controller.WaitForStatus(ServiceControllerStatus.Running, StartTimeout);
                    return new ServiceStartResult(ServiceStartOutcome.Started);
                }
                catch (TimeoutException)
                {
                    return new ServiceStartResult(ServiceStartOutcome.Failed, "Service is still starting.");
                }
            }

            try
            {
                if (status is ServiceControllerStatus.Paused or ServiceControllerStatus.ContinuePending)
                {
                    controller.Continue();
                }
                else
                {
                    controller.Start();
                }
            }
            catch (InvalidOperationException ex) when (IsNotFound(ex))
            {
                return new ServiceStartResult(ServiceStartOutcome.NotFound, ex.Message);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorServiceAlreadyRunning)
            {
                return new ServiceStartResult(ServiceStartOutcome.AlreadyRunning);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorServiceDoesNotExist)
            {
                return new ServiceStartResult(ServiceStartOutcome.NotFound, ex.Message);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                return new ServiceStartResult(ServiceStartOutcome.Failed, ex.Message);
            }

            try
            {
                controller.WaitForStatus(ServiceControllerStatus.Running, StartTimeout);
                return new ServiceStartResult(ServiceStartOutcome.Started);
            }
            catch (TimeoutException)
            {
                return new ServiceStartResult(ServiceStartOutcome.Failed, "Service did not start in time.");
            }
            catch (InvalidOperationException ex) when (IsNotFound(ex))
            {
                return new ServiceStartResult(ServiceStartOutcome.NotFound, ex.Message);
            }
        }
        catch (InvalidOperationException ex) when (IsNotFound(ex))
        {
            return new ServiceStartResult(ServiceStartOutcome.NotFound, ex.Message);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorServiceDoesNotExist)
        {
            return new ServiceStartResult(ServiceStartOutcome.NotFound, ex.Message);
        }
        catch (Exception ex)
        {
            return new ServiceStartResult(ServiceStartOutcome.Failed, ex.Message);
        }
    }

    private const int ErrorServiceAlreadyRunning = 1056;
    private const int ErrorServiceDoesNotExist = 1060;

    private static bool IsNotFound(Exception ex)
    {
        return ex.InnerException is Win32Exception win32 && win32.NativeErrorCode == ErrorServiceDoesNotExist;
    }

    private static string SafeDisplayName(ServiceController controller, string fallback)
    {
        try
        {
            var name = controller.DisplayName;
            return string.IsNullOrWhiteSpace(name) ? fallback : name;
        }
        catch
        {
            return fallback;
        }
    }

    private static void WaitForStatus(ServiceController controller, ServiceControllerStatus wanted, TimeSpan timeout)
    {
        try
        {
            controller.WaitForStatus(wanted, timeout);
        }
        catch (TimeoutException)
        {
            // Best effort; the caller decides what to do next.
        }
    }
}
