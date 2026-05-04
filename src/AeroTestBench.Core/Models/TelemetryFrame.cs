using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Models;

/// <summary>
/// One complete <b>telemetry sample</b> from the simulated drone-like device.
/// It bundles everything the test station cares about for one instant in time: power, motion,
/// environment, position, motor speed, and whether a simulated fault is active.
/// </summary>
public sealed record TelemetryFrame(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string DeviceId,
    double BatteryPercent,
    double TemperatureCelsius,
    double AltitudeMeters,
    double SpeedMetersPerSecond,
    double LatitudeDegrees,
    double LongitudeDegrees,
    double MotorRpm,
    FaultType ActiveFault)
{
    /// <summary>Creates a copy with a different fault flag (handy when simulating fault injection).</summary>
    public TelemetryFrame WithFault(FaultType fault) => this with { ActiveFault = fault };
}
