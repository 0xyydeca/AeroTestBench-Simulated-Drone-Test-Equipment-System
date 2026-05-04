using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Interfaces;

/// <summary>
/// Runs named <b>diagnostics</b> (collections of checks) against the latest telemetry snapshot.
/// </summary>
public interface IDiagnosticService
{
    /// <summary>Executes the diagnostic identified by <paramref name="diagnosticId"/>.</summary>
    DiagnosticReport Run(string diagnosticId, TelemetryFrame telemetry);
}
