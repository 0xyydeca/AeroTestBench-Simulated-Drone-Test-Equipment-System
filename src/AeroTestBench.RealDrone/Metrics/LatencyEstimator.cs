namespace AeroTestBench.RealDrone.Metrics;

/// <summary>
/// **Educational / diagnostic** helpers around timing. True one-way transport latency (radio → decoder → display)
/// cannot be recovered from a recorded MP4 alone; these methods expose **coarse proxies** derived from gap jitter.
/// </summary>
public static class LatencyEstimator
{
    /// <summary>
    /// Mean absolute deviation of gaps around their mean — a simple **jitter** scalar (ms), not milliseconds of RF delay.
    /// </summary>
    public static double MeanAbsoluteDeviationOfGapsMs(IReadOnlyList<double> gapsMs)
    {
        if (gapsMs.Count == 0)
            return 0.0;

        var mean = gapsMs.Average();
        return gapsMs.Select(g => Math.Abs(g - mean)).Average();
    }
}
