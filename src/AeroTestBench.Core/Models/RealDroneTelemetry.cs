using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Models;

/// <summary>
/// **Session-level** telemetry derived from analyzing a real KY UFO / phone recording (one row per import run).
/// This is distinct from <see cref="TelemetryFrame"/> (simulated aircraft physics at UDP rate) and must never
/// be mixed without labeling the <see cref="Source"/>.
/// </summary>
public sealed record RealDroneTelemetry(
    Guid SessionId,
    DateTimeOffset TimestampUtc,
    string Source,
    double? VideoDurationSeconds,
    double? EstimatedFps,
    double? ExpectedFps,
    int DropoutCount,
    double LongestDropoutMs,
    int? ResolutionWidth,
    int? ResolutionHeight,
    int StreamQualityScore,
    RealDroneConnectionStatus ConnectionStatus,
    string? Notes)
{
    /// <summary>Fixed product string for KY UFO F2000 real-drone observation imports.</summary>
    public const string KyUfoF2000RealDroneSource = "KY_UFO_F2000_REAL_DRONE";
}
