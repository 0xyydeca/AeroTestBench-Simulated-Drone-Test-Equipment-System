using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Video;

namespace AeroTestBench.RealDrone.Metrics;

/// <summary>
/// Orchestrates gap filling (<see cref="FrameTimestampExtractor"/>), dropout tagging (<see cref="DropoutDetector"/>),
/// rolling instantaneous FPS, and session aggregates (<see cref="StreamQualityMetric"/>).
/// </summary>
public sealed class StreamQualityAnalyzer
{
    /// <summary>Moving window size for rolling mean FPS (Hz).</summary>
    public int RollingWindow { get; init; } = 5;

    /// <summary>Dropout heuristic configuration shared with <see cref="DropoutDetector"/>.</summary>
    public DropoutDetector DropoutDetector { get; init; } = new();

    /// <summary>
    /// Normalizes inter-frame gaps from timestamps, enriches each <see cref="VideoFrameMetric"/>, and produces a session summary.
    /// Optional video container hints decorate <see cref="StreamQualityMetric"/> for reporting only.
    /// </summary>
    public (IReadOnlyList<VideoFrameMetric> EnrichedFrames, StreamQualityMetric Summary) Analyze(
        IReadOnlyList<VideoFrameMetric> frames,
        double nominalFramesPerSecondHint,
        int? videoWidthPixels = null,
        int? videoHeightPixels = null,
        TimeSpan? containerDuration = null)
    {
        if (frames.Count == 0)
        {
            return (
                Array.Empty<VideoFrameMetric>(),
                new StreamQualityMetric(
                    MeanInterFrameMs: 0,
                    MeanFps: 0,
                    P95InterFrameMs: 0,
                    SuspectedDropoutCount: 0,
                    FrameCount: 0,
                    AnalysisWallDuration: TimeSpan.Zero,
                    VideoWidthPixels: videoWidthPixels,
                    VideoHeightPixels: videoHeightPixels,
                    ContainerDuration: containerDuration));
        }

        var withGaps = FrameTimestampExtractor.ApplyInterFrameSpacing(frames);
        var gaps = new List<double>();
        var window = new Queue<double>(RollingWindow);
        var enriched = new List<VideoFrameMetric>(withGaps.Count);

        foreach (var f in withGaps)
        {
            var suspected = DropoutDetector.IsSuspectedDropout(f.InterFrameMsSincePrevious, nominalFramesPerSecondHint);
            if (f.InterFrameMsSincePrevious is { } g)
                gaps.Add(g);

            var instFps = f.InterFrameMsSincePrevious is > 0 ? 1000.0 / f.InterFrameMsSincePrevious.Value : 0.0;
            if (instFps > 0)
            {
                window.Enqueue(instFps);
                while (window.Count > RollingWindow)
                    window.Dequeue();
            }

            var rolling = window.Count > 0 ? window.Average() : 0.0;

            enriched.Add(f with
            {
                SuspectedDropout = suspected,
                RollingMeanFpsHz = rolling,
            });
        }

        var meanGap = gaps.Count > 0 ? gaps.Average() : 0.0;
        var meanFps = FrameRateCalculator.MeanFpsFromInterFrameGapsMs(gaps);
        var p95 = Percentile(gaps, 0.95);
        var drops = enriched.Count(x => x.SuspectedDropout);
        var wall = ComputeAnalysisWallDuration(enriched);

        var summary = new StreamQualityMetric(
            MeanInterFrameMs: meanGap,
            MeanFps: meanFps,
            P95InterFrameMs: p95,
            SuspectedDropoutCount: drops,
            FrameCount: enriched.Count,
            AnalysisWallDuration: wall,
            VideoWidthPixels: videoWidthPixels,
            VideoHeightPixels: videoHeightPixels,
            ContainerDuration: containerDuration);

        return (enriched, summary);
    }

    /// <summary>
    /// Prefer **media timeline** length when OpenCV filled every <see cref="VideoFrameMetric.MediaTimestampMsSinceStart"/>;
    /// otherwise use wall-clock span (decode / enumeration time).
    /// </summary>
    private static TimeSpan ComputeAnalysisWallDuration(IReadOnlyList<VideoFrameMetric> enriched)
    {
        if (enriched.Count == 0)
            return TimeSpan.Zero;

        if (FrameTimestampExtractor.HasCompleteMediaTimeline(enriched))
        {
            var m0 = enriched[0].MediaTimestampMsSinceStart!.Value;
            var m1 = enriched[^1].MediaTimestampMsSinceStart!.Value;
            var spanMs = m1 - m0;
            if (spanMs > 0)
                return TimeSpan.FromMilliseconds(spanMs);
        }

        return enriched[^1].ReceivedAtUtc - enriched[0].ReceivedAtUtc;
    }

    private static double Percentile(IReadOnlyList<double> values, double p)
    {
        if (values.Count == 0)
            return 0;
        var sorted = values.OrderBy(static x => x).ToArray();
        var rank = (sorted.Length - 1) * p;
        var lo = (int)Math.Floor(rank);
        var hi = (int)Math.Ceiling(rank);
        lo = Math.Clamp(lo, 0, sorted.Length - 1);
        hi = Math.Clamp(hi, 0, sorted.Length - 1);
        var w = rank - lo;
        return sorted[lo] * (1 - w) + sorted[hi] * w;
    }
}
