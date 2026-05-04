using AeroTestBench.Core.Models;
using AeroTestBench.Core.Security;

namespace AeroTestBench.TestStation;

/// <summary>Small logging surface so we can swap console logging for files later without rewriting the bench.</summary>
public interface IStationLogger
{
    void LogTelemetryReceived(TelemetryFrame frame);

    /// <summary>Logs a mapped **real-drone video** session row (never labeled as synthetic UDP).</summary>
    void LogRealDroneStreamTelemetry(RealDroneTelemetry telemetry);

    /// <summary>Real-drone video import failed before a session row could be built.</summary>
    void LogRealDroneImportFailed(string videoPath, string message);

    void LogLimitCheck(TestResult result);

    void LogMalformedDatagram(int totalDropped, string preview);

    /// <summary>HMAC verification failed on a datagram that declared the authenticated telemetry schema.</summary>
    void LogTelemetryAuthenticationRejected(AuthenticatedTelemetryVerifyFailure failure, int totalRejected, string preview);

    /// <summary>Unsigned or non-auth telemetry received while the bench is configured for authenticated-only UDP.</summary>
    void LogUnsignedTelemetryRejected(int totalRejected, string preview);

    /// <summary>Telemetry sequence did not advance strictly past the last accepted value for this device (replay or reorder).</summary>
    void LogReplayRejected(long frameSequence, long lastAcceptedSequence, string deviceId, int totalRejected, string preview);

    void LogUdpError(string message);

    void LogDiagnostic(TestResult result);

    /// <summary>Structured troubleshooting when a limits check fails (fault, range, or both).</summary>
    void LogFaultTroubleshooting(TelemetryFrame frame, TestResult validationResult);

    /// <summary>Monotonic sequence gap suggests one or more UDP datagrams never arrived at the bench.</summary>
    void LogUdpSequenceGap(long previousSequence, long currentSequence, long missingCount);
}
