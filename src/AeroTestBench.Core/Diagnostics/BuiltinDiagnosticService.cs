using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Interfaces;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Diagnostics;

/// <summary>
/// A tiny default implementation of <see cref="IDiagnosticService"/> that routes known ids to
/// <see cref="DiagnosticEvaluator"/>. You can replace this with a more advanced engine later.
/// </summary>
public sealed class BuiltinDiagnosticService : IDiagnosticService
{
    /// <inheritdoc />
    public DiagnosticReport Run(string diagnosticId, TelemetryFrame telemetry)
    {
        var started = DateTimeOffset.UtcNow;
        var steps = new List<TestResult>();

        if (diagnosticId.StartsWith("PWR", StringComparison.OrdinalIgnoreCase))
            steps.Add(DiagnosticEvaluator.EvaluatePowerBus(diagnosticId, telemetry));
        else
        {
            steps.Add(
                new TestResult(
                    diagnosticId,
                    "Unknown diagnostic",
                    TestOutcome.Indeterminate,
                    "No built-in handler registered for this id.",
                    DateTimeOffset.UtcNow));
        }

        var completed = DateTimeOffset.UtcNow;
        return new DiagnosticReport(diagnosticId, "Built-in diagnostic", started, completed, steps);
    }
}
