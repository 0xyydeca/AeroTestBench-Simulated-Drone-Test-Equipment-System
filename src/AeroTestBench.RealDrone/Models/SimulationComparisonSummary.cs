namespace AeroTestBench.RealDrone.Models;

/// <summary>
/// Result of aligning simulated <see cref="AeroTestBench.Core.Models.TelemetryFrame"/> samples with a
/// real-drone analysis timeline by timestamp (see <see cref="AeroTestBench.RealDrone.Analysis.SimulationComparisonService"/>).
/// </summary>
public sealed class SimulationComparisonSummary
{
    public int SimulatedSampleCount { get; init; }
    public int RealStreamSampleCount { get; init; }
    public int AlignedPairs { get; init; }
    public double MeanAbsTimeSkewMs { get; init; }
    public double MeanSimSpeedMetersPerSecond { get; init; }
    public double MeanRealStreamRollingFpsHz { get; init; }
}
