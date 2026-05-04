namespace AeroTestBench.RealDrone.Models;

/// <summary>
/// One <b>observed video frame</b> from a recording or decoded stream, with timing fields used for
/// quality analysis. This is <b>not</b> flight telemetry from the drone flight controller—it is what
/// the bench <b>measured in software</b> when frames became available.
/// </summary>
/// <param name="FrameIndex">0-based order in this session.</param>
/// <param name="ReceivedAtUtc">When the bench code received or decoded this frame (wall clock).</param>
/// <param name="SourcePath">Optional path to the media file or an extracted image on disk.</param>
/// <param name="InterFrameMsSincePrevious">Milliseconds since the previous frame; null for the first frame.</param>
/// <param name="SuspectedDropout">Heuristic: gap much larger than expected from nominal FPS.</param>
/// <param name="RollingMeanFpsHz">Short moving average of instantaneous FPS from gaps (Hz, not airspeed).</param>
/// <param name="MediaTimestampMsSinceStart">
/// When OpenCV exposes <c>CAP_PROP_POS_MSEC</c>, this is the decoder's idea of **media time** (ms since file start).
/// When null, analysis falls back to wall-clock spacing (fine for slow disk decode labs; less like true RF timing).
/// </param>
public sealed record VideoFrameMetric(
    long FrameIndex,
    DateTimeOffset ReceivedAtUtc,
    string? SourcePath,
    double? InterFrameMsSincePrevious,
    bool SuspectedDropout,
    double RollingMeanFpsHz,
    double? MediaTimestampMsSinceStart = null);
