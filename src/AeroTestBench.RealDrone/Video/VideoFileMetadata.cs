namespace AeroTestBench.RealDrone.Video;

/// <summary>
/// Rich **read-only** metadata for a local recording (ffprobe JSON + optional OpenCV probe).
/// Used for dashboards, dropout heuristics (nominal FPS), and CSV summaries — not for flight control.
/// </summary>
/// <param name="FilePath">Path that was analyzed (as supplied by the caller).</param>
/// <param name="WidthPixels">Video width when known.</param>
/// <param name="HeightPixels">Video height when known.</param>
/// <param name="DurationSeconds">Container / stream duration in seconds (best-effort).</param>
/// <param name="ReportedAverageFrameRate">Average FPS reported by the container (e.g. r_frame_rate), may be wrong for VFR phone captures.</param>
/// <param name="EstimatedFpsFromContent">Heuristic FPS: prefer <c>frame_count / duration</c> when both are trustworthy, else OpenCV FPS, else null.</param>
/// <param name="TotalFrameCount">Total frames when the demuxer reports it, or OpenCV's frame-count property (can be approximate).</param>
public sealed record VideoFileMetadata(
    string? FilePath,
    int? WidthPixels,
    int? HeightPixels,
    double? DurationSeconds,
    double? ReportedAverageFrameRate,
    double? EstimatedFpsFromContent,
    long? TotalFrameCount)
{
    /// <summary>Interop convenience: same seconds as <see cref="DurationSeconds"/>, as a <see cref="TimeSpan"/>.</summary>
    public TimeSpan? ContainerDuration =>
        DurationSeconds is { } s && s > 0 ? TimeSpan.FromSeconds(s) : null;

    /// <summary>
    /// Single number to feed <see cref="Metrics.DropoutDetector"/> and rolling-FPS math when you do not have a ground-truth FPS from the drone app.
    /// </summary>
    public double ResolveNominalFpsHint(double fallbackWhenUnknown = 30.0) =>
        EstimatedFpsFromContent is { } e && e > 1e-3 ? e
        : ReportedAverageFrameRate is { } r && r > 1e-3 ? r
        : fallbackWhenUnknown;
}
