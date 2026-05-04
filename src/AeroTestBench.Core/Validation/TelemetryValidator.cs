using System.Globalization;
using System.Text;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Validation;

/// <summary>
/// Checks a <see cref="TelemetryFrame"/> against numeric <b>limits</b> (like a mini limits file on real ATE).
/// If anything is out of range—or a simulated fault is active—we return <see cref="TestOutcome.Fail"/>.
/// </summary>
public sealed class TelemetryValidator
{
    /// <summary>Stable id used in logs and traceability when this validator runs as a test step.</summary>
    public const string TelemetryLimitsTestId = "TELEM-LIMITS";

    /// <summary>Human-readable name for reports.</summary>
    public const string TelemetryLimitsTestName = "Telemetry limit check";

    private readonly TelemetryValidationThresholds _thresholds;

    /// <summary>Creates a validator with custom min/max limits.</summary>
    public TelemetryValidator(TelemetryValidationThresholds thresholds) =>
        _thresholds = thresholds;

    /// <summary>Shared instance using <see cref="TelemetryValidationThresholds.Default"/>.</summary>
    public static TelemetryValidator Default { get; } = new(TelemetryValidationThresholds.Default);

    /// <summary>
    /// Validates battery %, temperature, motor RPM, altitude, speed, latitude, longitude,
    /// and simulated <see cref="FaultType"/> (anything other than <see cref="FaultType.None"/> fails).
    /// </summary>
    /// <returns>One <see cref="TestResult"/> with PASS or FAIL (never indeterminate for this implementation).</returns>
    public TestResult ValidateAgainstLimits(TelemetryFrame frame)
    {
        var issues = new StringBuilder();

        // Fault latch is evaluated first so bench logs and reports clearly show "device reported fault" before numeric excursions.
        if (frame.ActiveFault != FaultType.None)
        {
            issues.AppendFormat(
                CultureInfo.InvariantCulture,
                "FAIL: ActiveFault={0} (injected or onboard fault state). Test station treats any non-None fault as an automatic limits failure. ",
                frame.ActiveFault);
        }

        if (frame.Sequence < 0)
            issues.Append("Sequence must be zero or positive. ");

        if (string.IsNullOrWhiteSpace(frame.DeviceId))
            issues.Append("DeviceId is required. ");

        AppendRangeIssue(
            issues,
            "Battery %",
            frame.BatteryPercent,
            _thresholds.MinBatteryPercent,
            _thresholds.MaxBatteryPercent);

        AppendRangeIssue(
            issues,
            "Temperature (°C)",
            frame.TemperatureCelsius,
            _thresholds.MinTemperatureCelsius,
            _thresholds.MaxTemperatureCelsius);

        AppendRangeIssue(
            issues,
            "Motor RPM",
            frame.MotorRpm,
            _thresholds.MinMotorRpm,
            _thresholds.MaxMotorRpm);

        AppendRangeIssue(
            issues,
            "Altitude (m)",
            frame.AltitudeMeters,
            _thresholds.MinAltitudeMeters,
            _thresholds.MaxAltitudeMeters);

        AppendRangeIssue(
            issues,
            "Speed (m/s)",
            frame.SpeedMetersPerSecond,
            _thresholds.MinSpeedMetersPerSecond,
            _thresholds.MaxSpeedMetersPerSecond);

        AppendRangeIssue(
            issues,
            "Latitude (°)",
            frame.LatitudeDegrees,
            _thresholds.MinLatitudeDegrees,
            _thresholds.MaxLatitudeDegrees);

        AppendRangeIssue(
            issues,
            "Longitude (°)",
            frame.LongitudeDegrees,
            _thresholds.MinLongitudeDegrees,
            _thresholds.MaxLongitudeDegrees);

        var completed = DateTimeOffset.UtcNow;
        if (issues.Length == 0)
        {
            return new TestResult(
                TelemetryLimitsTestId,
                TelemetryLimitsTestName,
                TestOutcome.Pass,
                "All checked fields are inside thresholds; ActiveFault is None.",
                completed);
        }

        return new TestResult(
            TelemetryLimitsTestId,
            TelemetryLimitsTestName,
            TestOutcome.Fail,
            issues.ToString().Trim(),
            completed);
    }

    private static void AppendRangeIssue(
        StringBuilder builder,
        string label,
        double value,
        double min,
        double max)
    {
        if (value < min || value > max)
        {
            builder.AppendFormat(
                CultureInfo.InvariantCulture,
                "{0}={1:0.###} is outside [{2:0.###}, {3:0.###}]. ",
                label,
                value,
                min,
                max);
        }
    }
}
