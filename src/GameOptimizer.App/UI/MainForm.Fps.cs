using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    // ---- Auto RAM clean while a game runs ----

    private async Task MaybeAutoCleanAsync(LiveSnapshot snapshot)
    {
        if (!_settings.AutoCleanEnabled || _autoCleaning || _busy || _benchmarking)
        {
            return;
        }

        if (_settings.MonitoredGames.Count == 0)
        {
            return;
        }

        var gameRunning = _settings.MonitoredGames.Any(g => snapshot.AllProcessNames.Contains(g));
        if (!gameRunning)
        {
            _lastAutoClean = DateTime.MinValue;
            return;
        }

        if (_lastAutoClean == DateTime.MinValue)
        {
            _lastAutoClean = DateTime.UtcNow;
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Clamp(_settings.AutoCleanMinutes, 1, 60));
        if (DateTime.UtcNow - _lastAutoClean < interval)
        {
            return;
        }

        _autoCleaning = true;
        try
        {
            var whitelist = EnabledWhitelist();
            var games = _settings.MonitoredGames.ToList();
            var result = await Task.Run(() => _engine.CleanMemory(whitelist, games, automatic: true));
            _lastAutoClean = DateTime.UtcNow;
            _ramResultText = Theme.FormatMemoryResult(result);
            _ramResultPositive = result.FreedMb > 0;
            UpdateRamResultLabel();
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Warning, "Auto RAM clean failed: " + ex.Message);
        }
        finally
        {
            _autoCleaning = false;
        }
    }

    // ---- FPS logging ----

    private Dictionary<int, string> CurrentGameTargets()
    {
        var targets = new Dictionary<int, string>();
        if (_lastSnapshot == null)
        {
            return targets;
        }

        foreach (var game in _settings.MonitoredGames)
        {
            foreach (var process in _lastSnapshot.Processes)
            {
                if (string.Equals(process.Name, game, StringComparison.OrdinalIgnoreCase) && !targets.ContainsKey(process.Pid))
                {
                    targets[process.Pid] = process.Name;
                }
            }
        }

        return targets;
    }

    private void StartFpsLogging()
    {
        if (_benchmarking)
        {
            return;
        }

        try
        {
            var targets = CurrentGameTargets();
            if (targets.Count == 0)
            {
                SafeLog(LogLevel.Info, "FPS logging skipped: no game from your list is running.");
                return;
            }

            var capture = new EtwFpsCapture();
            if (capture.TryStart(targets, out var error))
            {
                _fpsCapture = capture;
                SafeLog(LogLevel.Info, "FPS logging started for " + string.Join(", ", targets.Values.Distinct()) + ".");
            }
            else
            {
                capture.Dispose();
                SafeLog(LogLevel.Warning, "FPS logging could not start: " + (error ?? "unknown error"));
            }
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Warning, "FPS logging could not start: " + ex.Message);
        }
    }

    private FpsCaptureResult? StopFpsLogging(bool save)
    {
        var capture = _fpsCapture;
        _fpsCapture = null;
        DisposeFpsOverlay();
        if (capture == null)
        {
            return null;
        }

        FpsCaptureResult? result;
        try
        {
            result = capture.Stop();
            capture.Dispose();
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Warning, "FPS logging failed: " + ex.Message);
            return null;
        }

        if (result == null || result.Summary.Frames < 2)
        {
            if (save)
            {
                SafeLog(LogLevel.Info, "FPS logging: no frames were captured.");
            }

            return null;
        }

        if (save)
        {
            var text = FpsLogWriter.Format(result.Summary);
            var folder = Path.Combine(AppPaths.Folder, "fps");
            if (FpsLogWriter.TrySave(result, folder, DateTime.Now, out var path, out var error))
            {
                _lastFpsFile = path;
                SafeLog(LogLevel.Success, $"{text} Saved to {path}.");
                if (_benchmarkLabel != null)
                {
                    _benchmarkLabel.Text = text;
                }
            }
            else
            {
                SafeLog(LogLevel.Success, text + $" (The log file could not be saved: {error})");
            }
        }

        return result;
    }

    // ---- Before / after benchmark ----

    private async Task<FpsCaptureResult?> CaptureForAsync(IReadOnlyDictionary<int, string> targets, TimeSpan duration)
    {
        using var capture = new EtwFpsCapture();
        if (!capture.TryStart(targets, out var error))
        {
            SafeLog(LogLevel.Warning, "FPS capture could not start: " + (error ?? "unknown error"));
            return null;
        }

        var end = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < end && !_closing && !IsDisposed)
        {
            var left = end - DateTime.UtcNow;
            await Task.Delay(left > TimeSpan.FromMilliseconds(500) ? TimeSpan.FromMilliseconds(500) : left);
        }

        return capture.Stop();
    }

    private async Task RunBenchmarkAsync()
    {
        if (_busy || _benchmarking || _closing)
        {
            return;
        }

        if (CurrentDetectedGames().Count == 0)
        {
            const string startFirst = "Start your game first (it must be in your Auto-Detect list), then run the benchmark.";
            SafeLog(LogLevel.Warning, "Benchmark: " + startFirst);
            _benchmarkLabel.Text = startFirst;
            return;
        }

        var targets = CurrentGameTargets();
        if (targets.Count == 0)
        {
            SafeLog(LogLevel.Warning, "Benchmark: wait for the process list to refresh, then try again.");
            return;
        }

        _benchmarking = true;
        try
        {
            if (_engine.IsActive)
            {
                await RestoreAsync(manual: true);
            }

            if (_busy || _closing)
            {
                return;
            }

            SafeLog(LogLevel.Info, "Benchmark started: 30 seconds with Game Mode off, then 30 seconds with Game Mode on. Keep the game in focus.");
            _benchmarkLabel.Text = "Measuring: Game Mode off (30 s)...";
            SetBusy(true, "Benchmark: Game Mode off (30 s)...");
            var off = await CaptureForAsync(targets, TimeSpan.FromSeconds(30));
            SetBusy(false);
            if (_closing || IsDisposed)
            {
                return;
            }

            _benchmarkLabel.Text = "Measuring: Game Mode on (30 s)...";
            await ActivateAsync(autoStarted: false, autoGame: null);
            if (!_engine.IsActive)
            {
                const string failed = "Benchmark stopped: Game Mode could not start.";
                SafeLog(LogLevel.Warning, failed);
                _benchmarkLabel.Text = failed;
                return;
            }

            if (_busy)
            {
                SetBusy(false);
            }

            SetBusy(true, "Benchmark: Game Mode on (30 s)...");
            var on = await CaptureForAsync(targets, TimeSpan.FromSeconds(30));
            SetBusy(false);
            await RestoreAsync(manual: true);

            if (off == null || on == null)
            {
                const string noData = "Benchmark finished, but no frames were captured. Keep the game in focus and running while the benchmark runs.";
                _benchmarkLabel.Text = noData;
                SafeLog(LogLevel.Warning, noData);
                return;
            }

            var deltaAvg = on.Summary.AverageFps - off.Summary.AverageFps;
            var deltaLow = on.Summary.OnePercentLowFps - off.Summary.OnePercentLowFps;
            var text = $"Benchmark for {on.Summary.ProcessName}: Game Mode off {off.Summary.AverageFps:0} FPS average / {off.Summary.OnePercentLowFps:0} FPS 1% low; " +
                       $"Game Mode on {on.Summary.AverageFps:0} FPS average / {on.Summary.OnePercentLowFps:0} FPS 1% low " +
                       $"({deltaAvg:+0.0;-0.0;0.0} average, {deltaLow:+0.0;-0.0;0.0} 1% low).";
            _benchmarkLabel.Text = text;
            SafeLog(LogLevel.Success, text);
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Error, "Benchmark failed: " + ex.Message);
            _benchmarkLabel.Text = "Benchmark failed: " + ex.Message;
        }
        finally
        {
            _benchmarking = false;
            if (_busy)
            {
                SetBusy(false);
            }

            UpdateModeUi();
        }
    }
}
