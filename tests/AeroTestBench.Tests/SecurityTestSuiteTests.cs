using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.SecureBoot;
using AeroTestBench.Core.Security;
using AeroTestBench.Core.Validation;
using AeroTestBench.TestStation;

namespace AeroTestBench.Tests;

/// <summary>
/// Portfolio <b>security validation suite</b>: explicit positive/negative paths for telemetry auth,
/// TCP signed commands, replay, clock skew, allowlist, and secure boot (maps to verification and maturity narrative).
/// </summary>
public sealed class SecurityTestSuiteTests
{
    private static readonly byte[] TelemetryKey = Encoding.UTF8.GetBytes("unit-test-hmac-key-32bytes!");
    private static readonly byte[] CommandKey = Encoding.UTF8.GetBytes("unit-test-tcp-cmd-hmac-key-32b!");

    private static readonly JsonSerializerOptions CmdEnvelopeJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static string RepoFirmwareDir =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "firmware");

    [Fact]
    public void Security_suite_01_valid_signed_telemetry_packet_accepted()
    {
        var packetId = Guid.Parse("b1b2b3b4-b5b6-b7b8-b9b0-b1b2b3b4b5b6");
        var frame = new TelemetryFrame(
            501,
            DateTimeOffset.Parse("2026-06-01T08:00:00Z", CultureInfo.InvariantCulture),
            "SEC-SUITE-1",
            90,
            22,
            5,
            0,
            0,
            0,
            2000,
            FaultType.None);
        var line = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, TelemetryKey, packetId);

        Assert.True(
            AuthenticatedTelemetryWire.TryVerifyDatagram(line, TelemetryKey, out var decoded, out var failure),
            failure?.ToString());
        Assert.Null(failure);
        Assert.NotNull(decoded);
        Assert.Equal(501, decoded.Sequence);
        Assert.Equal("SEC-SUITE-1", decoded.DeviceId);
    }

    [Fact]
    public void Security_suite_02_tampered_signed_telemetry_packet_rejected()
    {
        var packetId = Guid.Parse("c1c2c3c4-c5c6-c7c8-c9c0-c1c2c3c4c5c6");
        var frame = new TelemetryFrame(
            502,
            DateTimeOffset.Parse("2026-06-01T09:00:00Z", CultureInfo.InvariantCulture),
            "SEC-SUITE-2",
            91,
            23,
            6,
            0,
            0,
            0,
            2100,
            FaultType.None);
        var line = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, TelemetryKey, packetId);
        var tampered = FlipOneCharacterInsideJsonMacField(line);

        Assert.False(
            AuthenticatedTelemetryWire.TryVerifyDatagram(tampered, TelemetryKey, out _, out var failure));
        Assert.Equal(AuthenticatedTelemetryVerifyFailure.BadMacOrWrongKey, failure);
    }

    [Fact]
    public void Security_suite_03_replayed_telemetry_sequence_rejected_after_newer_sample()
    {
        var packetId = Guid.Parse("d1d2d3d4-d5d6-d7d8-d9d0-d1d2d3d4d5d6");
        var frame = new TelemetryFrame(
            601,
            DateTimeOffset.Parse("2026-06-02T10:00:00Z", CultureInfo.InvariantCulture),
            "SEC-REPLAY",
            88,
            24,
            7,
            0,
            0,
            0,
            2200,
            FaultType.None);
        var frameNewer = frame with { Sequence = 602 };
        var datagramOlder = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, TelemetryKey, packetId);
        var datagramNewer = AuthenticatedTelemetryWire.CreateSignedDatagram(frameNewer, TelemetryKey, Guid.Parse("e1e2e3e4-e5e6-e7e8-e9e0-e1e2e3e4e5e6"));

        Assert.True(AuthenticatedTelemetryWire.TryVerifyDatagram(datagramOlder, TelemetryKey, out var a, out _));
        Assert.True(AuthenticatedTelemetryWire.TryVerifyDatagram(datagramNewer, TelemetryKey, out var b, out _));
        Assert.NotNull(a);
        Assert.NotNull(b);

        var controller = new TestEquipmentController(
            new TelemetryStore(),
            new TestResultStore(capacity: 20),
            TelemetryValidator.Default,
            new NullSuiteLogger());

        Assert.True(controller.TryAcceptTelemetryForReplayPolicy(a!));
        Assert.True(controller.TryAcceptTelemetryForReplayPolicy(b!));
        Assert.False(controller.TryAcceptTelemetryForReplayPolicy(a!), "identical older sequence after newer sample is a replay");
    }

    [Fact]
    public void Security_suite_04_expired_signed_command_rejected_stale_timestamp()
    {
        var issued = DateTimeOffset.Parse("2026-05-10T10:00:00Z", CultureInfo.InvariantCulture);
        var verifyAt = issued.AddMinutes(10);
        var line = SecureCommandWire.CreateSignedCommandLine("RESET_FAULTS", CommandKey, 1, issued);
        long last = 0;

        Assert.False(
            SecureCommandWire.TryVerifyAndUnwrap(
                line,
                CommandKey,
                verifyAt,
                TimeSpan.FromSeconds(60),
                ref last,
                out _,
                out var fail));
        Assert.Equal(SecureCommandRejectReason.StaleTimestamp, fail);
    }

    [Fact]
    public void Security_suite_05_unknown_signed_command_rejected_allowlist()
    {
        var now = DateTimeOffset.Parse("2026-05-10T12:00:00Z", CultureInfo.InvariantCulture);
        var tsMs = now.ToUnixTimeMilliseconds();
        const long seq = 1;
        const string cmd = "HACK";
        var canonical = BuildCmdCanonicalUtf8(seq, tsMs, cmd);
        Span<byte> mac = stackalloc byte[32];
        HMACSHA256.HashData(CommandKey, canonical, mac);
        var macB64 = Convert.ToBase64String(mac);

        var envelopeJson = JsonSerializer.Serialize(
            new
            {
                schema = TelemetrySecurityConstants.AuthenticatedCommandSchema,
                sequence = seq,
                timestampUtc = now,
                algorithm = SecureCommandWire.AlgorithmHmacSha256,
                commandLine = cmd,
                mac = macB64
            },
            CmdEnvelopeJsonOptions);

        long last = 0;
        Assert.False(
            SecureCommandWire.TryVerifyAndUnwrap(
                envelopeJson,
                CommandKey,
                now,
                SecureCommandWire.DefaultMaxClockSkew,
                ref last,
                out _,
                out var fail));
        Assert.Equal(SecureCommandRejectReason.UnknownVerb, fail);
    }

    [Fact]
    public void Security_suite_06_corrupted_firmware_rejected_digest_mismatch()
    {
        var dir = Path.GetFullPath(RepoFirmwareDir);
        Assert.True(Directory.Exists(dir), $"missing {dir}");
        var manifestPath = Path.Combine(dir, "manifest.json");
        Assert.True(SecureBootVerifier.TryLoadManifest(manifestPath, out var manifest, out var err) && manifest is not null, err);
        var pub = File.ReadAllText(Path.Combine(dir, "trusted_pubkey.pem"));

        var tampered = Encoding.UTF8.GetBytes("AeroTestBench secure-boot demo firmware payload v1-TAMPERED\n");
        var r = SecureBootVerifier.Verify(tampered, manifest!, pub);

        Assert.False(r.Allowed);
        Assert.Equal(SecureBootFailureStep.DigestMismatch, r.FailureStep);
    }

    [Fact]
    public void Security_suite_07_valid_committed_firmware_bundle_accepted()
    {
        var dir = Path.GetFullPath(RepoFirmwareDir);
        Assert.True(Directory.Exists(dir));
        var pub = File.ReadAllText(Path.Combine(dir, "trusted_pubkey.pem"));
        var r = SecureBootVerifier.VerifyBundle(dir, pub);
        Assert.True(r.Allowed, r.Detail);
    }

    /// <summary>Corrupts the Base64 MAC without breaking JSON structure (integrity failure).</summary>
    private static string FlipOneCharacterInsideJsonMacField(string envelopeLine)
    {
        const string needle = "\"mac\":\"";
        var start = envelopeLine.IndexOf(needle, StringComparison.Ordinal);
        Assert.True(start >= 0);
        start += needle.Length;
        var end = envelopeLine.IndexOf('"', start);
        Assert.True(end > start);
        var chars = envelopeLine.ToCharArray();
        // Avoid flipping trailing '=' padding — invalid Base64 fails as MalformedEnvelope before MAC comparison.
        var i = end - 1;
        while (i > start && chars[i] == '=')
            i--;
        Assert.True(i >= start);
        chars[i] = chars[i] == 'A' ? 'B' : 'A';
        return new string(chars);
    }

    private static byte[] BuildCmdCanonicalUtf8(long sequence, long timestampUnixMs, string commandLineTrimmed)
    {
        var prefix = string.Create(CultureInfo.InvariantCulture, $"CMDv1|{sequence}|{timestampUnixMs}|");
        var enc = Encoding.UTF8;
        var p = enc.GetByteCount(prefix);
        var c = enc.GetByteCount(commandLineTrimmed);
        var buf = new byte[p + c];
        enc.GetBytes(prefix, buf.AsSpan(0, p));
        enc.GetBytes(commandLineTrimmed, buf.AsSpan(p, c));
        return buf;
    }

    private sealed class NullSuiteLogger : IStationLogger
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

        public void LogTelemetryAuthenticationRejected(AuthenticatedTelemetryVerifyFailure failure, int totalRejected, string preview)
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
