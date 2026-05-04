using AeroTestBench.Core.Models;

namespace AeroTestBench.Api.Models;

/// <summary>GET /telemetry/latest payload when there is no frame yet.</summary>
public sealed class TelemetryLatestResponse
{
    public bool Available { get; init; }
    public string? Message { get; init; }
    public TelemetryFrame? Telemetry { get; init; }
}

/// <summary>GET /status aggregate for dashboards.</summary>
public sealed class SystemStatusResponse
{
    public bool TelemetryAvailable { get; init; }
    public long? LatestTelemetrySequence { get; init; }
    public int StoredTestResultCount { get; init; }
    public bool HasLatestDiagnostic { get; init; }
    public string? LastDeviceCommandReply { get; init; }
    public DateTimeOffset? LastDeviceCommandAtUtc { get; init; }
    public string? InformationalMessage { get; init; }
}

/// <summary>GET /test-results wrapper so empty lists still carry guidance.</summary>
public sealed class TestResultsResponse
{
    public IReadOnlyList<TestResult> Items { get; init; } = Array.Empty<TestResult>();
    public string? Message { get; init; }
}

/// <summary>Latest diagnostic information derived from device TCP replies.</summary>
public sealed class DiagnosticLatestResponse
{
    public bool Available { get; init; }
    public string? Message { get; init; }
    public DiagnosticSnapshot? Diagnostic { get; init; }
}

/// <summary>Lightweight diagnostic snapshot (device returns plain text, not a full structured report).</summary>
public sealed class DiagnosticSnapshot
{
    public DateTimeOffset RecordedAtUtc { get; init; }
    public string CommandSent { get; init; } = "";
    public string RawDeviceResponse { get; init; } = "";
    public bool Passed { get; init; }
}

/// <summary>POST /commands JSON body.</summary>
public sealed class CommandRequestDto
{
    /// <summary>One of: START, STOP, STATUS, RESET_FAULTS, RUN_DIAGNOSTIC.</summary>
    public string Command { get; set; } = "";

    /// <summary>Optional argument for future commands (e.g. SET_RATE). Ignored for the built-in set.</summary>
    public string? Argument { get; set; }
}

/// <summary>POST /commands success payload.</summary>
public sealed class CommandResponseDto
{
    public string Command { get; init; } = "";
    public string DeviceReply { get; init; } = "";
}
