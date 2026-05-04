using System.Collections.Generic;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Security;
using AeroTestBench.Core.Validation;

namespace AeroTestBench.TestStation;

/// <summary>
/// Acts like a simple piece of <b>lab ATE</b>: every telemetry sample is filed, checked against limits,
/// and the pass/fail decision is recorded for traceability.
/// </summary>
public sealed class TestEquipmentController
{
    private readonly object _sync = new();
    private readonly TelemetryStore _telemetryStore;
    private readonly TestResultStore _testResults;
    private readonly TelemetryValidator _validator;
    private readonly IStationLogger _logger;

    private bool _isRunning;
    private bool _faultsClearedAck;
    private int _malformedDatagrams;
    private int _authenticationRejectedDatagrams;
    private int _unsignedRejectedDatagrams;
    private int _replayRejectedDatagrams;
    private readonly Dictionary<string, long> _lastAcceptedSequenceByDeviceId = new(StringComparer.Ordinal);

    public TestEquipmentController(
        TelemetryStore telemetryStore,
        TestResultStore testResults,
        TelemetryValidator validator,
        IStationLogger logger)
    {
        _telemetryStore = telemetryStore;
        _testResults = testResults;
        _validator = validator;
        _logger = logger;
    }

    /// <summary>
    /// Per <see cref="TelemetryFrame.DeviceId"/>, accepts the frame only when <c>Sequence</c> is strictly greater than
    /// the last accepted sequence (rejects duplicates and older values — replay protection).
    /// </summary>
    /// <returns>True when the frame should be processed; false when it was a replay (caller should notify).</returns>
    public bool TryAcceptTelemetryForReplayPolicy(TelemetryFrame frame)
    {
        lock (_sync)
        {
            if (_lastAcceptedSequenceByDeviceId.TryGetValue(frame.DeviceId, out var lastAccepted))
            {
                if (frame.Sequence <= lastAccepted)
                    return false;

                if (frame.Sequence > lastAccepted + 1)
                {
                    var gap = frame.Sequence - lastAccepted - 1;
                    _logger.LogUdpSequenceGap(lastAccepted, frame.Sequence, gap);
                }
            }

            _lastAcceptedSequenceByDeviceId[frame.DeviceId] = frame.Sequence;
            return true;
        }
    }

    /// <summary>Invoked after <see cref="TryAcceptTelemetryForReplayPolicy"/> returns true.</summary>
    public void OnTelemetryReceived(TelemetryFrame frame)
    {
        _logger.LogTelemetryReceived(frame);

        _telemetryStore.UpdateLatest(frame);

        var limitResult = _validator.ValidateAgainstLimits(frame);
        _testResults.Add(limitResult);
        _logger.LogLimitCheck(limitResult);

        if (!limitResult.Passed)
            _logger.LogFaultTroubleshooting(frame, limitResult);
    }

    /// <summary>UDP payload was not valid JSON for a <see cref="TelemetryFrame"/>.</summary>
    public void NotifyMalformedDatagram(string rawText)
    {
        int total;
        lock (_sync)
            total = ++_malformedDatagrams;

        _logger.LogMalformedDatagram(total, rawText);
    }

    /// <summary>Declared authenticated envelope but MAC or inner payload checks failed.</summary>
    public void NotifyAuthenticationRejected(AuthenticatedTelemetryVerifyFailure failure, string rawText)
    {
        int total;
        lock (_sync)
            total = ++_authenticationRejectedDatagrams;

        _logger.LogTelemetryAuthenticationRejected(failure, total, rawText);
    }

    /// <summary>Bench requires HMAC envelopes; datagram was plaintext or not the auth schema.</summary>
    public void NotifyUnsignedTelemetryRejected(string rawText)
    {
        int total;
        lock (_sync)
            total = ++_unsignedRejectedDatagrams;

        _logger.LogUnsignedTelemetryRejected(total, rawText);
    }

    /// <summary>Sequence did not advance past the last accepted value for this <see cref="TelemetryFrame.DeviceId"/>.</summary>
    public void NotifyReplayRejected(TelemetryFrame frame, string rawText)
    {
        long lastAccepted;
        int total;
        lock (_sync)
        {
            _ = _lastAcceptedSequenceByDeviceId.TryGetValue(frame.DeviceId, out lastAccepted);
            total = ++_replayRejectedDatagrams;
        }

        _logger.LogReplayRejected(frame.Sequence, lastAccepted, frame.DeviceId, total, rawText);
    }

    /// <summary>Stores a diagnostic outcome the same way as automated limit checks.</summary>
    public void RecordDiagnosticResult(TestResult result)
    {
        _testResults.Add(result);
        _logger.LogDiagnostic(result);
    }

    public void RequestStart()
    {
        lock (_sync)
            _isRunning = true;
    }

    public void RequestStop()
    {
        lock (_sync)
            _isRunning = false;
    }

    public void AcknowledgeFaultReset()
    {
        lock (_sync)
            _faultsClearedAck = true;
    }

    public TelemetryFrame? GetLatestTelemetry() => _telemetryStore.LatestSimulatedUdp;

    /// <summary>Latest real-drone **video import** session row, or null if <c>--real-drone-video</c> was not used.</summary>
    public RealDroneTelemetry? GetLatestRealDroneStreamTelemetry() => _telemetryStore.LatestRealDroneStream;

    public IReadOnlyList<TestResult> GetRecentTestResults() => _testResults.GetRecent();

    public string BuildStatusLine()
    {
        lock (_sync)
        {
            var latest = _telemetryStore.LatestSimulatedUdp;
            var recent = _testResults.GetRecent();
            var last = recent.Count > 0 ? recent[^1] : null;
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "OK STATUS running={0} droppedUdp={1} replayRejected={2} faultsClearedAck={3} lastSeq={4} lastOutcome={5}",
                _isRunning,
                _malformedDatagrams,
                _replayRejectedDatagrams,
                _faultsClearedAck,
                latest?.Sequence,
                last?.Outcome.ToString() ?? "n/a");
        }
    }
}
