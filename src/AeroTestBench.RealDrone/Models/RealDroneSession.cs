namespace AeroTestBench.RealDrone.Models;

/// <summary>
/// Identifies one bench-side analysis run (e.g. one imported recording or one live probe attempt).
/// </summary>
public sealed record RealDroneSession(
    Guid SessionId,
    string SourceDescription,
    string? SourceFilePath,
    DateTimeOffset StartedAtUtc,
    double NominalFramesPerSecondHint);
