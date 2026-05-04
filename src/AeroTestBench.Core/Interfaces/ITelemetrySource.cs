using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Interfaces;

/// <summary>
/// Anything that can <b>produce</b> telemetry frames (for example, a simulated hardware driver).
/// The test station usually consumes telemetry instead of implementing this, but the device side does.
/// </summary>
public interface ITelemetrySource
{
    /// <summary>Reads the freshest telemetry snapshot available right now.</summary>
    TelemetryFrame ReadTelemetry();
}
