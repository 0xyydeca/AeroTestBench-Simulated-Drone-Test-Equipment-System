namespace AeroTestBench.RealDrone.Models;

/// <summary>Options for <see cref="Analysis.SimulationComparisonService.BuildRealVsSimComparisonReport"/>.</summary>
public sealed class RealVsSimComparisonOptions
{
    /// <summary>Nominal FPS hint when re-analyzing real frames loaded from CSV (dropout heuristic).</summary>
    public double RealNominalFramesPerSecondHint { get; init; } = 30.0;

    /// <summary>
    /// Nominal telemetry cadence (Hz) for simulated dropout heuristics. When null, inferred from median inter-arrival gap.
    /// </summary>
    public double? SimulatedNominalTelemetryHz { get; init; }
}
