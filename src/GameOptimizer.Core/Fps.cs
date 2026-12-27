using System.Globalization;
using System.Text;

namespace GameOptimizer.Core;

/// <summary>Calculates average FPS, 1% low FPS and frame times from captured frame durations.</summary>
public static class FpsMath
{
    public static FpsSummary Summarize(int processId, string processName, IReadOnlyList<double> frameTimesMs)
    {
        var count = frameTimesMs.Count;
        if (count == 0)
        {
            return new FpsSummary(processId, processName, 0, 0, 0, 0, 0, 0);
        }

        var total = 0.0;
        var worst = 0.0;
        foreach (var frame in frameTimesMs)
        {
            var value = Math.Max(0.0001, frame);
            total += value;
            if (value > worst)
            {
                worst = value;
            }
        }

        var seconds = total / 1000.0;
        var averageFrame = total / count;
        var averageFps = seconds > 0 ? count / seconds : 0;

        // 1% low: average FPS during the slowest 1% of frames.
        var slowCount = Math.Max(1, (int)Math.Ceiling(count * 0.01));
        var sorted = frameTimesMs.Select(f => Math.Max(0.0001, f)).OrderByDescending(f => f).Take(slowCount).ToList();
        var slowAverage = sorted.Average();
        var onePercentLow = slowAverage > 0 ? 1000.0 / slowAverage : 0;

        return new FpsSummary(processId, processName, count, seconds, averageFps, onePercentLow, averageFrame, worst);
    }

    /// <summary>Groups frame times into one bucket per second for the CSV log.</summary>
    public static IReadOnlyList<FpsBucket> PerSecond(IReadOnlyList<double> frameTimesMs)
    {
        var buckets = new List<FpsBucket>();
        var second = 0;
        var frames = 0;
        var total = 0.0;
        var worst = 0.0;
        var elapsed = 0.0;

        foreach (var raw in frameTimesMs)
        {
            var frame = Math.Max(0.0001, raw);
            var frameSecond = (int)(elapsed / 1000.0);
            if (frameSecond > second)
            {
                if (frames > 0)
                {
                    buckets.Add(new FpsBucket(second, frames, 1000.0 * frames / total, total / frames, worst));
                }

                // Skip empty seconds so bucket numbers match the elapsed time.
                second = frameSecond;
                frames = 0;
                total = 0;
                worst = 0;
            }

            frames++;
            total += frame;
            if (frame > worst)
            {
                worst = frame;
            }

            elapsed += frame;
        }

        if (frames > 0)
        {
            buckets.Add(new FpsBucket(second, frames, 1000.0 * frames / total, total / frames, worst));
        }

        return buckets;
    }
}

/// <summary>Formats and saves FPS capture results.</summary>
public static class FpsLogWriter
{
    public static string Format(FpsSummary summary)
    {
        return $"FPS log ({summary.ProcessName}): average {summary.AverageFps:0} FPS, 1% low {summary.OnePercentLowFps:0} FPS, " +
               $"average frame {summary.AverageFrameMs:0.0} ms, worst frame {summary.WorstFrameMs:0.0} ms ({summary.Frames} frames in {summary.Seconds:0.0} s).";
    }

    public static string SafeGameName(string name)
    {
        // A fixed set so log names are the same on every system and safe on Windows.
        const string invalid = "<>:\"/\\|?*";
        var builder = new StringBuilder();
        foreach (var c in name.Trim())
        {
            builder.Append(invalid.Contains(c) || char.IsWhiteSpace(c) || char.IsControl(c) ? '_' : char.ToLowerInvariant(c));
        }

        var result = builder.ToString().Trim('_');
        return result.Length == 0 ? "game" : result;
    }

    /// <summary>Writes a small CSV file with a summary header and one row per second. Never throws.</summary>
    public static bool TrySave(FpsCaptureResult result, string folder, DateTime time, out string? path, out string? error)
    {
        path = null;
        error = null;
        try
        {
            Directory.CreateDirectory(folder);
            var name = $"fps-{SafeGameName(result.Summary.ProcessName)}-{time:yyyyMMdd-HHmmss}.csv";
            path = Path.Combine(folder, name);

            var sb = new StringBuilder();
            sb.AppendLine("# Game Optimizer FPS log");
            sb.AppendLine($"# Game: {result.Summary.ProcessName}");
            sb.AppendLine($"# Time: {time:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"# Average FPS: {result.Summary.AverageFps.ToString("0.0", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"# 1% low FPS: {result.Summary.OnePercentLowFps.ToString("0.0", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"# Average frame time (ms): {result.Summary.AverageFrameMs.ToString("0.00", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"# Worst frame time (ms): {result.Summary.WorstFrameMs.ToString("0.00", CultureInfo.InvariantCulture)}");
            sb.AppendLine("# Second,Frames,FPS,AvgFrameMs,MaxFrameMs");
            foreach (var bucket in result.Buckets)
            {
                sb.AppendLine(string.Join(",",
                    bucket.Second.ToString(CultureInfo.InvariantCulture),
                    bucket.Frames.ToString(CultureInfo.InvariantCulture),
                    bucket.Fps.ToString("0.0", CultureInfo.InvariantCulture),
                    bucket.AvgFrameMs.ToString("0.00", CultureInfo.InvariantCulture),
                    bucket.MaxFrameMs.ToString("0.00", CultureInfo.InvariantCulture)));
            }

            File.WriteAllText(path, sb.ToString());
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            path = null;
            return false;
        }
    }
}
