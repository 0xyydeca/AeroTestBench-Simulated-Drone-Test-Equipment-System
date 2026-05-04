using AeroTestBench.Core.Models;
using AeroTestBench.Api.Models;

namespace AeroTestBench.Api.Services;

/// <summary>In-memory bench snapshot exposed over HTTP (telemetry, validation results, diagnostics).</summary>
public interface IBenchStateService
{
    TelemetryLatestResponse GetLatestTelemetry();

    SystemStatusResponse GetSystemStatus();

    TestResultsResponse GetTestResults();

    DiagnosticLatestResponse GetLatestDiagnostic();

    void IngestTelemetry(TelemetryFrame frame);

    void AppendTestResult(TestResult result);

    void RecordDeviceCommandExchange(string commandLine, string deviceReply);

    void RecordDiagnosticFromRun(string commandSent, string rawDeviceResponse);
}
