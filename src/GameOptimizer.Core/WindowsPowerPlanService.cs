using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace GameOptimizer.Core;

/// <summary>Reads and switches Windows power plans with the documented PowrProf API.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsPowerPlanService : IPowerPlanService
{
    private static readonly Guid UltimatePerformance = new("e9a42b02-d5df-448d-aa00-03f14749eb61");
    private static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

    private const uint AccessScheme = 16;
    private const uint ErrorSuccess = 0;

    public PowerPlan? GetActivePlan()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            if (NativeMethods.PowerGetActiveScheme(IntPtr.Zero, out var pointer) != ErrorSuccess || pointer == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var id = Marshal.PtrToStructure<Guid>(pointer);
                return new PowerPlan(id, TryReadFriendlyName(id) ?? "Power plan");
            }
            finally
            {
                NativeMethods.LocalFree(pointer);
            }
        }
        catch
        {
            return null;
        }
    }

    public PowerPlan? FindBoostPlan()
    {
        var plans = EnumeratePlans();
        return plans.FirstOrDefault(p => p.Id == UltimatePerformance)
               ?? plans.FirstOrDefault(p => p.Id == HighPerformance);
    }

    public PowerPlan? FindPlan(Guid id)
    {
        return EnumeratePlans().FirstOrDefault(p => p.Id == id);
    }

    public IReadOnlyList<PowerPlan> EnumeratePlans()
    {
        var result = new List<PowerPlan>();
        if (!OperatingSystem.IsWindows())
        {
            return result;
        }

        try
        {
            for (uint index = 0; index < 128; index++)
            {
                var buffer = Marshal.AllocHGlobal(16);
                try
                {
                    uint size = 16;
                    var rc = NativeMethods.PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, AccessScheme, index, buffer, ref size);
                    if (rc != ErrorSuccess)
                    {
                        break;
                    }

                    var id = Marshal.PtrToStructure<Guid>(buffer);
                    result.Add(new PowerPlan(id, TryReadFriendlyName(id) ?? id.ToString()));
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }
        catch
        {
            // Return what was read so far.
        }

        return result;
    }

    public bool TrySetActive(Guid planId, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Power plans are supported on Windows only.";
            return false;
        }

        try
        {
            var id = planId;
            var rc = NativeMethods.PowerSetActiveScheme(IntPtr.Zero, ref id);
            if (rc == ErrorSuccess)
            {
                return true;
            }

            error = DescribeError(rc);
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string? TryReadFriendlyName(Guid id)
    {
        try
        {
            uint size = 0;
            var rc = NativeMethods.PowerReadFriendlyName(IntPtr.Zero, ref id, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref size);
            if (size == 0)
            {
                return null;
            }

            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                rc = NativeMethods.PowerReadFriendlyName(IntPtr.Zero, ref id, IntPtr.Zero, IntPtr.Zero, buffer, ref size);
                if (rc != ErrorSuccess)
                {
                    return null;
                }

                var name = Marshal.PtrToStringUni(buffer);
                return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            return null;
        }
    }

    private static string DescribeError(uint code)
    {
        return code switch
        {
            5 => "access denied",
            87 => "invalid parameter",
            _ => $"Windows error {code}",
        };
    }
}
