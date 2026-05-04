namespace AeroTestBench.Core.Models;

/// <summary>
/// Numeric <b>limits</b> used by <see cref="Validation.TelemetryValidator"/> to decide PASS vs FAIL.
/// Keeping limits in one object makes it easy to reuse the same rules in tests and production code.
/// </summary>
public sealed record TelemetryValidationThresholds(
    double MinBatteryPercent,
    double MaxBatteryPercent,
    double MinTemperatureCelsius,
    double MaxTemperatureCelsius,
    double MinMotorRpm,
    double MaxMotorRpm,
    double MinAltitudeMeters,
    double MaxAltitudeMeters,
    double MinSpeedMetersPerSecond,
    double MaxSpeedMetersPerSecond,
    double MinLatitudeDegrees,
    double MaxLatitudeDegrees,
    double MinLongitudeDegrees,
    double MaxLongitudeDegrees)
{
    /// <summary>Reasonable defaults for the educational simulator (not tied to any real aircraft).</summary>
    public static TelemetryValidationThresholds Default { get; } = new(
        MinBatteryPercent: 5,
        MaxBatteryPercent: 100,
        MinTemperatureCelsius: -20,
        MaxTemperatureCelsius: 85,
        MinMotorRpm: 0,
        MaxMotorRpm: 12_000,
        MinAltitudeMeters: -500,
        MaxAltitudeMeters: 15_000,
        MinSpeedMetersPerSecond: 0,
        MaxSpeedMetersPerSecond: 200,
        MinLatitudeDegrees: -90,
        MaxLatitudeDegrees: 90,
        MinLongitudeDegrees: -180,
        MaxLongitudeDegrees: 180);
}
