using System.Runtime.Versioning;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace GameOptimizer.Core;

/// <summary>
/// Records frame presents of a running game from the standard Windows graphics ETW providers
/// (Microsoft-Windows-DXGI and Microsoft-Windows-D3D9) and calculates average FPS, 1% low FPS
/// and frame time. Needs administrator rights (the app manifest requests them).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EtwFpsCapture : IFpsCapture
{
    private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3d9Provider = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    private const ulong PresentKeyword = 0x8000000000000002UL;

    private readonly object _gate = new();
    private readonly Dictionary<int, List<double>> _framesByPid = new();
    private Dictionary<int, string> _targets = new();
    private TraceEventSession? _session;
    private Task? _pump;
    private bool _disposed;

    public bool TryStart(IReadOnlyDictionary<int, string> targets, out string? error)
    {
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows only.";
            return false;
        }

        if (targets == null || targets.Count == 0)
        {
            error = "No running game to record.";
            return false;
        }

        try
        {
            lock (_gate)
            {
                _targets = targets.ToDictionary(t => t.Key, t => t.Value);
                _framesByPid.Clear();
            }

            // A fresh name for every capture, so a session left behind by a crash never blocks a new one.
            var sessionName = "GameOptimizer-Fps-" + Environment.ProcessId + "-" + (DateTime.UtcNow.Ticks % 1_000_000);
            var session = new TraceEventSession(sessionName);
            session.EnableProvider(DxgiProvider, TraceEventLevel.Verbose, PresentKeyword);
            session.EnableProvider(D3d9Provider, TraceEventLevel.Verbose, PresentKeyword);
            session.Source.AllEvents += OnEvent;
            _session = session;
            _pump = Task.Run(() =>
            {
                try
                {
                    session.Source.Process();
                }
                catch
                {
                    // The session was stopped or lost. Stop() reports whatever was captured.
                }
            });
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            try
            {
                _session?.Dispose();
            }
            catch
            {
                // Best effort.
            }

            _session = null;
            _pump = null;
            return false;
        }
    }

    /// <summary>
    /// Returns the frames per second over the last second of captured frames, for the live FPS overlay.
    /// Returns null when no recent frames exist (for example the game is minimized).
    /// </summary>
    public double? GetLiveFps()
    {
        lock (_gate)
        {
            var bestPid = -1;
            var bestCount = 1;
            foreach (var pair in _framesByPid)
            {
                if (pair.Value.Count > bestCount)
                {
                    bestCount = pair.Value.Count;
                    bestPid = pair.Key;
                }
            }

            if (bestPid < 0 || !_framesByPid.TryGetValue(bestPid, out var stamps) || stamps.Count < 2)
            {
                return null;
            }

            var last = stamps[^1];
            var windowStart = last - 1000.0;
            var count = 0;
            for (var i = stamps.Count - 1; i >= 0 && stamps[i] >= windowStart; i--)
            {
                count++;
            }

            var span = last - Math.Max(windowStart, stamps[^Math.Min(count, stamps.Count)]);
            if (count < 2 || span <= 0)
            {
                return null;
            }

            // Use the real span so a short burst of frames does not report a too-high number.
            span = Math.Min(1000.0, span);
            return span >= 250.0 ? (count - 1) * 1000.0 / span : null;
        }
    }

    public FpsCaptureResult? Stop()
    {
        try
        {
            try
            {
                _session?.Dispose();
            }
            catch
            {
                // Best effort.
            }

            try
            {
                _pump?.Wait(2500);
            }
            catch
            {
                // Best effort.
            }

            _session = null;
            _pump = null;
        }
        catch
        {
            // Still report the frames that were collected.
        }

        lock (_gate)
        {
            var bestPid = -1;
            var bestCount = 1;
            foreach (var pair in _framesByPid)
            {
                if (pair.Value.Count > bestCount)
                {
                    bestCount = pair.Value.Count;
                    bestPid = pair.Key;
                }
            }

            if (bestPid < 0 || !_framesByPid.TryGetValue(bestPid, out var stamps) || stamps.Count < 2)
            {
                return null;
            }

            var frameTimes = new List<double>(stamps.Count - 1);
            for (var i = 1; i < stamps.Count; i++)
            {
                var delta = stamps[i] - stamps[i - 1];
                if (delta > 0 && delta < 10000)
                {
                    frameTimes.Add(delta);
                }
            }

            if (frameTimes.Count == 0)
            {
                return null;
            }

            var name = _targets.TryGetValue(bestPid, out var targetName) ? targetName : "game";
            var summary = FpsMath.Summarize(bestPid, name, frameTimes);
            return new FpsCaptureResult(summary, FpsMath.PerSecond(frameTimes));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _session?.Dispose();
        }
        catch
        {
            // Best effort.
        }

        try
        {
            _pump?.Wait(1500);
        }
        catch
        {
            // Best effort.
        }

        _session = null;
        _pump = null;
    }

    private void OnEvent(TraceEvent data)
    {
        try
        {
            var id = (int)data.ID;
            var isPresentStart = data.ProviderGuid == DxgiProvider
                ? id == 0x2A || id == 0x37 // DXGI Present_Start and PresentMultiplaneOverlay_Start
                : data.ProviderGuid == D3d9Provider && id == 0x01; // D3D9 Present_Start
            if (!isPresentStart)
            {
                return;
            }

            var pid = data.ProcessID;
            lock (_gate)
            {
                if (!_targets.ContainsKey(pid))
                {
                    return;
                }

                if (!_framesByPid.TryGetValue(pid, out var list))
                {
                    list = new List<double>();
                    _framesByPid[pid] = list;
                }

                if (list.Count < 2_000_000)
                {
                    list.Add(data.TimeStampRelativeMSec);
                }
            }
        }
        catch
        {
            // One bad event never stops the capture.
        }
    }
}
