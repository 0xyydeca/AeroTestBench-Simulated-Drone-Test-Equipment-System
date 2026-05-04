using System.Globalization;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Security;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.TestStation;

/// <summary>Structured logging for the test station (console + rolling file via shared Serilog pipeline).</summary>
public sealed class ConsoleStationLogger : IStationLogger
{
    private readonly ILogger<ConsoleStationLogger> _log;

    public ConsoleStationLogger(ILogger<ConsoleStationLogger> log) => _log = log;

    public void LogTelemetryReceived(TelemetryFrame frame)
    {
        _log.LogInformation(
            "[SYNTHETIC UDP / SIMULATED DRONE] Seq={Sequence} DeviceId={DeviceId} BatteryPercent={Battery:F1} TemperatureC={Temp:F1} AltitudeM={Alt:F1} MotorRpm={Rpm:F0} ActiveFault={Fault}",
            frame.Sequence,
            frame.DeviceId,
            frame.BatteryPercent,
            frame.TemperatureCelsius,
            frame.AltitudeMeters,
            frame.MotorRpm,
            frame.ActiveFault);
    }

    /// <inheritdoc />
    public void LogRealDroneStreamTelemetry(RealDroneTelemetry telemetry)
    {
        _log.LogInformation(
            "[REAL DRONE STREAM / VIDEO IMPORT] Source={Source} SessionId={SessionId} Status={Status} Score={Score}/100 " +
            "Duration_s={Dur} EstFps={Est} ExpectedFps={Exp} Res={W}x{H} Dropouts={Drops} LongestMs={LongMs} Notes={Notes}",
            telemetry.Source,
            telemetry.SessionId,
            telemetry.ConnectionStatus,
            telemetry.StreamQualityScore,
            telemetry.VideoDurationSeconds?.ToString("F2", CultureInfo.InvariantCulture) ?? "n/a",
            telemetry.EstimatedFps?.ToString("F2", CultureInfo.InvariantCulture) ?? "n/a",
            telemetry.ExpectedFps?.ToString("F2", CultureInfo.InvariantCulture) ?? "n/a",
            telemetry.ResolutionWidth?.ToString(CultureInfo.InvariantCulture) ?? "?",
            telemetry.ResolutionHeight?.ToString(CultureInfo.InvariantCulture) ?? "?",
            telemetry.DropoutCount,
            telemetry.LongestDropoutMs.ToString("F1", CultureInfo.InvariantCulture),
            telemetry.Notes ?? string.Empty);
    }

    /// <inheritdoc />
    public void LogRealDroneImportFailed(string videoPath, string message)
    {
        _log.LogWarning("[REAL DRONE STREAM / VIDEO IMPORT] FAILED path={Path} — {Message}", videoPath, message);
    }

    public void LogLimitCheck(TestResult result)
    {
        if (result.Passed)
        {
            _log.LogInformation(
                "Test result PASS: TestId={TestId} Name={Name} — {Detail}",
                result.TestId,
                result.Name,
                result.Detail);
        }
        else
        {
            _log.LogWarning(
                "Test result FAIL: TestId={TestId} Name={Name} Outcome={Outcome} — {Detail}",
                result.TestId,
                result.Name,
                result.Outcome,
                result.Detail);
        }
    }

    public void LogMalformedDatagram(int totalDropped, string preview)
    {
        var shortPreview = preview.Length <= 120 ? preview : preview[..120] + "…";
        _log.LogWarning(
            "Invalid telemetry received: totalMalformedDatagrams={TotalDropped} preview={Preview}",
            totalDropped,
            shortPreview);
    }

    public void LogTelemetryAuthenticationRejected(
        AuthenticatedTelemetryVerifyFailure failure,
        int totalRejected,
        string preview)
    {
        var shortPreview = preview.Length <= 120 ? preview : preview[..120] + "…";
        _log.LogWarning(
            "Telemetry authentication failed: failure={Failure} totalAuthRejected={TotalRejected} preview={Preview}",
            failure,
            totalRejected,
            shortPreview);
    }

    public void LogUnsignedTelemetryRejected(int totalRejected, string preview)
    {
        var shortPreview = preview.Length <= 120 ? preview : preview[..120] + "…";
        _log.LogWarning(
            "Unsigned or non-auth telemetry rejected (authenticated-only mode): totalUnsignedRejected={TotalRejected} preview={Preview}",
            totalRejected,
            shortPreview);
    }

    public void LogReplayRejected(
        long frameSequence,
        long lastAcceptedSequence,
        string deviceId,
        int totalRejected,
        string preview)
    {
        var shortPreview = preview.Length <= 120 ? preview : preview[..120] + "…";
        _log.LogWarning(
            "Telemetry replay rejected: seq={FrameSeq} lastAccepted={LastAccepted} deviceId={DeviceId} totalReplayRejected={TotalRejected} preview={Preview}",
            frameSequence,
            lastAcceptedSequence,
            deviceId,
            totalRejected,
            shortPreview);
    }

    public void LogUdpError(string message) =>
        _log.LogError("UDP network or receive error: {Message}", message);

    public void LogDiagnostic(TestResult result)
    {
        if (result.Passed)
        {
            _log.LogInformation(
                "Diagnostic PASS: TestId={TestId} — {Detail}",
                result.TestId,
                result.Detail);
        }
        else
        {
            _log.LogWarning(
                "Diagnostic FAIL: TestId={TestId} Outcome={Outcome} — {Detail}",
                result.TestId,
                result.Outcome,
                result.Detail);
        }
    }

    public void LogFaultTroubleshooting(TelemetryFrame frame, TestResult validationResult)
    {
        var faultSummary = frame.ActiveFault == FaultType.None
            ? "No ActiveFault (numeric limits only)."
            : string.Format(CultureInfo.InvariantCulture, "ActiveFault={0}", frame.ActiveFault);

        _log.LogWarning(
            "Troubleshooting: limits outcome={Outcome} at {CompletedUtc}. {FaultSummary}. Detail={Detail}. Passed={Passed}. Seq={Sequence}",
            validationResult.Outcome,
            validationResult.CompletedAtUtc,
            faultSummary,
            validationResult.Detail,
            validationResult.Passed,
            frame.Sequence);
    }

    public void LogUdpSequenceGap(long previousSequence, long currentSequence, long missingCount)
    {
        _log.LogWarning(
            "Possible lost UDP packet(s): sequence jumped from {Previous} to {Current} (missing about {Missing}).",
            previousSequence,
            currentSequence,
            missingCount);
    }
}
