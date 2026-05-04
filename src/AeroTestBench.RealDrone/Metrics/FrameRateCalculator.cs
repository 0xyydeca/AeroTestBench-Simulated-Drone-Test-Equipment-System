namespace AeroTestBench.RealDrone.Metrics;

/// <summary>
/// Derives **mean** stream cadence (Hz) from measured inter-frame gaps, and provides fallbacks when you only
/// know **how many frames** exist and **how long** the clip is (common for beginner phone recordings).
/// </summary>
public static class FrameRateCalculator
{
    /// <summary>Mean FPS from a list of positive inter-frame gaps in milliseconds.</summary>
    public static double MeanFpsFromInterFrameGapsMs(IReadOnlyList<double> gapsMs)
    {
        if (gapsMs.Count == 0)
            return 0.0;

        var meanGap = gapsMs.Average();
        return meanGap > 1e-6 ? 1000.0 / meanGap : 0.0;
    }

    /// <summary>Average spacing between frames in milliseconds (useful before converting to FPS).</summary>
    public static double MeanInterFrameMsFromGaps(IReadOnlyList<double> gapsMs) =>
        gapsMs.Count > 0 ? gapsMs.Average() : 0.0;

    /// <summary>
    /// When per-frame timestamps are missing or unreliable, estimate average FPS as <c>frame_count / duration</c>.
    /// This is a **container-level** guess — variable frame-rate (VFR) screen recordings can violate it.
    /// </summary>
    public static double EstimatedFpsFromFrameCountAndDuration(long frameCount, double durationSeconds)
    {
        if (frameCount <= 0 || durationSeconds < 1e-6)
            return 0.0;
        return frameCount / durationSeconds;
    }
}
