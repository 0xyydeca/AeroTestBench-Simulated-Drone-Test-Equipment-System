using AeroTestBench.Core.Models;

namespace AeroTestBench.Dashboard.Models;

/// <summary>
/// Matches the JSON shape returned by <c>GET /telemetry/latest</c> on <see cref="AeroTestBench.Api"/>.
/// The API wraps the shared <see cref="TelemetryFrame"/> so clients know whether a sample exists yet.
/// </summary>
public sealed class TelemetryLatestDto
{
    public bool Available { get; set; }
    public string? Message { get; set; }
    public TelemetryFrame? Telemetry { get; set; }
}

/// <summary>Matches <c>GET /status</c> — high-level bench summary for dashboards.</summary>
public sealed class SystemStatusDto
{
    public bool TelemetryAvailable { get; set; }
    public long? LatestTelemetrySequence { get; set; }
    public int StoredTestResultCount { get; set; }
    public bool HasLatestDiagnostic { get; set; }
    public string? LastDeviceCommandReply { get; set; }
    public DateTimeOffset? LastDeviceCommandAtUtc { get; set; }
    public string? InformationalMessage { get; set; }
}

/// <summary>Matches <c>GET /test-results</c> wrapper list.</summary>
public sealed class TestResultsDto
{
    public List<TestResult> Items { get; set; } = new();
    public string? Message { get; set; }
}

/// <summary>
/// Body for <c>POST /commands</c>. The API forwards the built command line to the device simulator over TCP.
/// </summary>
public sealed class CommandRequestDto
{
    public string Command { get; set; } = "";
    public string? Argument { get; set; }
}

/// <summary>Success response from <c>POST /commands</c>.</summary>
public sealed class CommandResponseDto
{
    public string Command { get; set; } = "";
    public string DeviceReply { get; set; } = "";
}
