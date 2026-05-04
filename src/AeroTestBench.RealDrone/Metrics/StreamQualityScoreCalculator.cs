using AeroTestBench.RealDrone.Models;

namespace AeroTestBench.RealDrone.Metrics;

/// <summary>
/// Derives a simple **0–100 stream quality score** and dropout gap statistics from analyzed frames.
/// This is a **heuristic** for lab reports—not a broadcast-industry MOS score and not flight-safety data.
/// </summary>
public static class StreamQualityScoreCalculator
{
    /// <summary>
    /// Largest inter-frame gap (ms) among frames already flagged <see cref="VideoFrameMetric.SuspectedDropout"/>.
    /// Returns 0 when there are no suspected dropouts.
    /// </summary>
    public static double LongestSuspectedDropoutGapMs(IReadOnlyList<VideoFrameMetric> frames)
    {
        var max = 0.0;
        foreach (var f in frames)
        {
            if (f.SuspectedDropout && f.InterFrameMsSincePrevious is { } ms)
                max = Math.Max(max, ms);
        }

        return max;
    }

    /// <summary>
    /// Maps cadence + dropout heuristics to a **0 (poor)** … **100 (smooth)** integer score.
    /// Penalizes dropout rate, long stalls vs expected frame period, and high P95 jitter vs the mean gap.
    /// </summary>
    public static int ComputeScore(StreamQualityMetric summary, double nominalFpsHint, double longestSuspectedDropoutGapMs)
    {
        if (summary.FrameCount <= 1)
            return 0;

        var expectedPeriodMs = nominalFpsHint > 1e-6 ? 1000.0 / nominalFpsHint : 33.0;
        var gaps = summary.FrameCount - 1;
        var dropoutRate = gaps > 0 ? (double)summary.SuspectedDropoutCount / gaps : 0.0;

        // Each suspected dropout in roughly every 20 frames costs up to ~2 points (capped).
        var dropoutPenalty = Math.Min(50, dropoutRate * 40.0 * 100.0);

        // A single stall many times longer than one frame period drags the score down quickly (capped).
        var stallRatio = longestSuspectedDropoutGapMs / Math.Max(expectedPeriodMs, 1.0);
        var stallPenalty = Math.Min(45, stallRatio * 12.0);

        // If P95 gaps are much larger than the mean gap, the timeline is "bursty" (capped).
        var jitterRatio = summary.MeanInterFrameMs > 1e-6 ? summary.P95InterFrameMs / summary.MeanInterFrameMs : 1.0;
        var jitterPenalty = Math.Min(25, Math.Max(0, jitterRatio - 1.4) * 35.0);

        var raw = 100.0 - dropoutPenalty - stallPenalty - jitterPenalty;
        return (int)Math.Clamp(Math.Round(raw), 0, 100);
    }
}
