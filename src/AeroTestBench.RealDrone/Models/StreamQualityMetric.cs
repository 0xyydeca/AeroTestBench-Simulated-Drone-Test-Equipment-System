namespace AeroTestBench.RealDrone.Models;

/// <summary>
/// <b>Session-level</b> summary of stream health after processing many <see cref="VideoFrameMetric"/> rows.
/// Use this for dashboards, CSV headers, and comparison reports.
/// </summary>
public sealed record StreamQualityMetric(
    double MeanInterFrameMs,
    double MeanFps,
    double P95InterFrameMs,
    int SuspectedDropoutCount,
    int FrameCount,
    TimeSpan AnalysisWallDuration,
    int? VideoWidthPixels,
    int? VideoHeightPixels,
    TimeSpan? ContainerDuration);
