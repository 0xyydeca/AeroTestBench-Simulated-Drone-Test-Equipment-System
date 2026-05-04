using AeroTestBench.Api.Models;
using AeroTestBench.Api.Options;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using Microsoft.Extensions.Options;

namespace AeroTestBench.Api.Services;

/// <summary>Thread-safe RAM store for the minimal API. Optional demo seed comes from <see cref="BenchOptions"/>.</summary>
public sealed class BenchStateService : IBenchStateService
{
    private const int MaxResults = 200;

    private readonly object _sync = new();
    private TelemetryFrame? _latestTelemetry;
    private readonly List<TestResult> _testResults = new();
    private DiagnosticSnapshot? _latestDiagnostic;
    private string? _lastDeviceReply;
    private DateTimeOffset? _lastDeviceReplyAt;

    public BenchStateService(IOptions<BenchOptions> benchOptions)
    {
        if (benchOptions.Value.SeedDemoDataOnStartup)
            SeedDemo();
    }

    /// <inheritdoc />
    public TelemetryLatestResponse GetLatestTelemetry()
    {
        lock (_sync)
        {
            if (_latestTelemetry is null)
            {
                return new TelemetryLatestResponse
                {
                    Available = false,
                    Message =
                        "No telemetry is available yet. Start the device simulator and test station so UDP JSON " +
                        "reaches the bench, or POST ingested telemetry if you add a bench bridge.",
                    Telemetry = null
                };
            }

            return new TelemetryLatestResponse
            {
                Available = true,
                Message = null,
                Telemetry = _latestTelemetry
            };
        }
    }

    /// <inheritdoc />
    public SystemStatusResponse GetSystemStatus()
    {
        lock (_sync)
        {
            var hasTelem = _latestTelemetry is not null;
            return new SystemStatusResponse
            {
                TelemetryAvailable = hasTelem,
                LatestTelemetrySequence = _latestTelemetry?.Sequence,
                StoredTestResultCount = _testResults.Count,
                HasLatestDiagnostic = _latestDiagnostic is not null,
                LastDeviceCommandReply = _lastDeviceReply,
                LastDeviceCommandAtUtc = _lastDeviceReplyAt,
                InformationalMessage = hasTelem
                    ? null
                    : "Waiting for first telemetry sample. The API process does not receive UDP directly; use the test station or ingestion."
            };
        }
    }

    /// <inheritdoc />
    public TestResultsResponse GetTestResults()
    {
        lock (_sync)
        {
            var copy = _testResults.ToArray();
            return new TestResultsResponse
            {
                Items = copy,
                Message = copy.Length == 0
                    ? "No test results stored in the API yet. They appear here when the bench pushes them or when you run diagnostics via POST /commands."
                    : null
            };
        }
    }

    /// <inheritdoc />
    public DiagnosticLatestResponse GetLatestDiagnostic()
    {
        lock (_sync)
        {
            if (_latestDiagnostic is null)
            {
                return new DiagnosticLatestResponse
                {
                    Available = false,
                    Message =
                        "No diagnostic snapshot yet. POST /commands with RUN_DIAGNOSTIC after the device has sent at least one telemetry frame.",
                    Diagnostic = null
                };
            }

            return new DiagnosticLatestResponse
            {
                Available = true,
                Message = null,
                Diagnostic = _latestDiagnostic
            };
        }
    }

    /// <inheritdoc />
    public void IngestTelemetry(TelemetryFrame frame)
    {
        lock (_sync)
            _latestTelemetry = frame;
    }

    /// <inheritdoc />
    public void AppendTestResult(TestResult result)
    {
        lock (_sync)
        {
            _testResults.Add(result);
            while (_testResults.Count > MaxResults)
                _testResults.RemoveAt(0);
        }
    }

    /// <inheritdoc />
    public void RecordDeviceCommandExchange(string commandLine, string deviceReply)
    {
        lock (_sync)
        {
            _lastDeviceReply = deviceReply;
            _lastDeviceReplyAt = DateTimeOffset.UtcNow;
        }
    }

    /// <inheritdoc />
    public void RecordDiagnosticFromRun(string commandSent, string rawDeviceResponse)
    {
        var passed = rawDeviceResponse.Contains("PASS", StringComparison.OrdinalIgnoreCase)
                     && !rawDeviceResponse.Contains("FAIL", StringComparison.OrdinalIgnoreCase);

        lock (_sync)
        {
            _latestDiagnostic = new DiagnosticSnapshot
            {
                RecordedAtUtc = DateTimeOffset.UtcNow,
                CommandSent = commandSent,
                RawDeviceResponse = rawDeviceResponse,
                Passed = passed
            };
        }
    }

    private void SeedDemo()
    {
        lock (_sync)
        {
            _latestTelemetry = new TelemetryFrame(
                0,
                DateTimeOffset.UtcNow,
                "API-SEED",
                88,
                33,
                15,
                0.5,
                37.7749,
                -122.4194,
                1900,
                FaultType.None);

            _testResults.Add(
                new TestResult(
                    "BOOT-001",
                    "API self-check",
                    TestOutcome.Pass,
                    "Demo seed data — disable Bench:SeedDemoDataOnStartup to start empty.",
                    DateTimeOffset.UtcNow));
        }
    }
}
