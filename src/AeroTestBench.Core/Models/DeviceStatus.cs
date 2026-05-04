using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Models;

/// <summary>
/// A <b>summary snapshot</b> of how the test equipment + link look right now.
/// This is what you might show on a dashboard or return from a REST "status" endpoint.
/// </summary>
/// <param name="State">High-level bench / device lifecycle state.</param>
/// <param name="Summary">Short explanation for operators (optional).</param>
/// <param name="UpdatedAtUtc">When this snapshot was built (always use UTC in logs and APIs).</param>
/// <param name="LastTelemetrySequence">Last accepted telemetry sequence, if we have one.</param>
/// <param name="DroppedUdpFrames">Count of malformed UDP datagrams.</param>
public sealed record DeviceStatus(
    DeviceState State,
    string? Summary,
    DateTimeOffset UpdatedAtUtc,
    long? LastTelemetrySequence,
    int DroppedUdpFrames);
