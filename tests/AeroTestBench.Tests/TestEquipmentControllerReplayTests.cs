using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Security;
using AeroTestBench.Core.Validation;
using AeroTestBench.TestStation;

namespace AeroTestBench.Tests;

public sealed class TestEquipmentControllerReplayTests
{
    private static TelemetryFrame F(string deviceId, long seq) =>
        new(
            seq,
            DateTimeOffset.Parse("2026-05-01T12:00:00Z"),
            deviceId,
            80,
            25,
            10,
            1,
            0,
            0,
            1000,
            FaultType.None);

    [Fact]
    public void Strict_monotonic_sequence_accepts_then_rejects_replay()
    {
        var c = NewController();
        var f1001 = F("UUT-1", 1001);
        var f1002 = F("UUT-1", 1002);

        Assert.True(c.TryAcceptTelemetryForReplayPolicy(f1001));
        Assert.True(c.TryAcceptTelemetryForReplayPolicy(f1002));
        Assert.False(c.TryAcceptTelemetryForReplayPolicy(f1001));
    }

    [Fact]
    public void Replay_notify_uses_last_accepted_sequence()
    {
        var c = NewController();
        Assert.True(c.TryAcceptTelemetryForReplayPolicy(F("UUT-1", 1001)));
        Assert.True(c.TryAcceptTelemetryForReplayPolicy(F("UUT-1", 1002)));
        var replay = F("UUT-1", 1001);
        Assert.False(c.TryAcceptTelemetryForReplayPolicy(replay));
        c.NotifyReplayRejected(replay, "{}");
    }

    [Fact]
    public void Independent_tracks_per_device_id()
    {
        var c = NewController();
        Assert.True(c.TryAcceptTelemetryForReplayPolicy(F("A", 10)));
        Assert.True(c.TryAcceptTelemetryForReplayPolicy(F("B", 10)));
        Assert.False(c.TryAcceptTelemetryForReplayPolicy(F("A", 9)));
        Assert.True(c.TryAcceptTelemetryForReplayPolicy(F("A", 11)));
    }

    private static TestEquipmentController NewController() =>
        new(
            new TelemetryStore(),
            new TestResultStore(capacity: 50),
            TelemetryValidator.Default,
            new NullStationLogger());

    private sealed class NullStationLogger : IStationLogger
    {
        public void LogTelemetryReceived(TelemetryFrame frame)
        {
        }

        public void LogLimitCheck(TestResult result)
        {
        }

        public void LogMalformedDatagram(int totalDropped, string preview)
        {
        }

        public void LogTelemetryAuthenticationRejected(
            AuthenticatedTelemetryVerifyFailure failure,
            int totalRejected,
            string preview)
        {
        }

        public void LogUnsignedTelemetryRejected(int totalRejected, string preview)
        {
        }

        public void LogReplayRejected(
            long frameSequence,
            long lastAcceptedSequence,
            string deviceId,
            int totalRejected,
            string preview)
        {
        }

        public void LogUdpError(string message)
        {
        }

        public void LogDiagnostic(TestResult result)
        {
        }

        public void LogFaultTroubleshooting(TelemetryFrame frame, TestResult validationResult)
        {
        }

        public void LogUdpSequenceGap(long previousSequence, long currentSequence, long missingCount)
        {
        }

        public void LogRealDroneStreamTelemetry(RealDroneTelemetry telemetry)
        {
        }

        public void LogRealDroneImportFailed(string videoPath, string message)
        {
        }
    }
}
