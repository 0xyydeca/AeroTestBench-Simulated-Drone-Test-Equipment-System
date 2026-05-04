using AeroTestBench.RealDrone.Video;

namespace AeroTestBench.RealDrone.Models;

/// <summary>
/// Full output of a <see cref="Analysis.RealDroneAnalyzer"/> run: frames, aggregate stream quality,
/// and an optional timeline of <see cref="RealDroneFrameTelemetry"/> suitable for CSV / comparison.
/// </summary>
public sealed class RealDroneAnalysisResult
{
    public required RealDroneSession Session { get; init; }

    /// <summary>Per-frame metrics (ordered by <see cref="VideoFrameMetric.FrameIndex"/>).</summary>
    public required IReadOnlyList<VideoFrameMetric> FrameMetrics { get; init; }

    /// <summary>Session-level quality summary.</summary>
    public required StreamQualityMetric StreamQuality { get; init; }

    /// <summary>Timeline mapped for bench interoperability (same ordering as frames).</summary>
    public required IReadOnlyList<RealDroneFrameTelemetry> TelemetryTimeline { get; init; }

    /// <summary>Optional container metadata when <see cref="VideoMetadataReader"/> succeeded.</summary>
    public VideoFileMetadata? FileMetadata { get; init; }

    /// <summary>Largest inter-frame gap (ms) among frames flagged <see cref="VideoFrameMetric.SuspectedDropout"/>.</summary>
    public double LongestSuspectedDropoutGapMs { get; init; }

    /// <summary>Heuristic 0–100 score from <see cref="AeroTestBench.RealDrone.Metrics.StreamQualityScoreCalculator"/> (higher is smoother).</summary>
    public int StreamQualityScore { get; init; }
}
