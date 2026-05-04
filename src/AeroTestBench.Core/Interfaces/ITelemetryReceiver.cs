using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Interfaces;

/// <summary>
/// Anything that wants to <b>consume</b> decoded telemetry (logging, validation, diagnostics, APIs).
/// </summary>
public interface ITelemetryReceiver
{
    /// <summary>Called after a UDP datagram was successfully decoded into a <see cref="TelemetryFrame"/>.</summary>
    void Accept(TelemetryFrame frame);
}
