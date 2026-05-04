using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Models;

namespace AeroTestBench.RealDrone.Analysis;

/// <summary>Result of a live stream capture + quality pass + optional CSV export.</summary>
public sealed class LiveStreamAnalysisOutcome
{
    public required Uri EndpointUsed { get; init; }

    /// <summary><see langword="true"/> when <see cref="LiveStreamAnalyzerOptions.Endpoint"/> was null and a probe picked the URL.</summary>
    public bool UsedCandidateDiscovery { get; init; }

    public required RealDroneAnalysisResult Analysis { get; init; }

    /// <summary>Session row for benches / logging (<see cref="Telemetry.RealDroneTelemetryMapper"/>).</summary>
    public required RealDroneTelemetry SessionTelemetry { get; init; }

    public string? ExportedCsvPath { get; init; }
}
