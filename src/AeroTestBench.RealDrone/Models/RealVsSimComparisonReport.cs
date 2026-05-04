namespace AeroTestBench.RealDrone.Models;

/// <summary>
/// Session-level comparison between a **real** video/live analysis and a **simulated** telemetry timeline
/// for model validation (cadence, dropouts, quality heuristics — not pixel-vs-physics truth).
/// </summary>
public sealed class RealVsSimComparisonReport
{
    public required Guid SessionId { get; init; }

    public double? RealFps { get; init; }

    public double? SimulatedFps { get; init; }

    /// <summary><see cref="RealFps"/> minus <see cref="SimulatedFps"/> (positive means real stream faster than sim cadence).</summary>
    public double? FpsDifference { get; init; }

    public int RealDropoutCount { get; init; }

    public int SimulatedDropoutCount { get; init; }

    /// <summary><see cref="RealDropoutCount"/> minus <see cref="SimulatedDropoutCount"/>.</summary>
    public int DropoutDifference { get; init; }

    public int RealQualityScore { get; init; }

    public int SimulatedQualityScore { get; init; }

    public required string Summary { get; init; }

    public required string RecommendedModelAdjustments { get; init; }
}
