using System.Globalization;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Validation;

namespace AeroTestBench.Core.Diagnostics;

/// <summary>
/// Example <b>diagnostic recipes</b> (like small test programs) that combine telemetry checks.
/// They are static for simplicity so unit tests can call them without wiring a full bench object graph.
/// </summary>
public static class DiagnosticEvaluator
{
    /// <summary>
    /// Ensures general telemetry limits pass and battery is above a conservative demo threshold.
    /// </summary>
    public static TestResult EvaluatePowerBus(string diagnosticId, TelemetryFrame latest)
    {
        var limits = TelemetryValidator.Default.ValidateAgainstLimits(latest);
        if (limits.Outcome == TestOutcome.Fail)
        {
            return new TestResult(
                diagnosticId,
                "Power bus sanity",
                TestOutcome.Fail,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Telemetry limits failed first: {0}",
                    limits.Detail),
                DateTimeOffset.UtcNow);
        }

        const double minimumHealthyBatteryPercent = 20;
        if (latest.BatteryPercent < minimumHealthyBatteryPercent)
        {
            return new TestResult(
                diagnosticId,
                "Power bus sanity",
                TestOutcome.Fail,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Battery below {0}%.",
                    minimumHealthyBatteryPercent),
                DateTimeOffset.UtcNow);
        }

        return new TestResult(
            diagnosticId,
            "Power bus sanity",
            TestOutcome.Pass,
            "Battery and overall telemetry look healthy for this demo diagnostic.",
            DateTimeOffset.UtcNow);
    }
}
