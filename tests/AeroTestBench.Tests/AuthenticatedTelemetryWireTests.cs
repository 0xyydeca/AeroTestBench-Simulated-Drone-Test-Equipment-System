using System.Text;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Security;
using AeroTestBench.Core.Telemetry;

namespace AeroTestBench.Tests;

public sealed class AuthenticatedTelemetryWireTests
{
    private static readonly byte[] UnitTestKey = Encoding.UTF8.GetBytes("unit-test-hmac-key-32bytes!");

    [Fact]
    public void CreateSignedDatagram_verifies_roundtrip()
    {
        var packetId = Guid.Parse("a1b2c3d4-e5f6-4789-a012-3456789abcde");
        var frame = new TelemetryFrame(
            7,
            DateTimeOffset.Parse("2026-04-30T12:00:00.000+00:00"),
            "AUTH-DEV",
            55.5,
            30,
            10,
            1.2,
            12.3,
            -45.6,
            2100,
            FaultType.None);

        var line = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, UnitTestKey, packetId);

        Assert.True(TelemetryTransport.IsAuthenticatedEnvelopeShape(line));
        Assert.True(AuthenticatedTelemetryWire.TryVerifyDatagram(line, UnitTestKey, out var decoded, out var failure));
        Assert.Null(failure);
        Assert.NotNull(decoded);
        Assert.Equal(7, decoded.Sequence);
        Assert.Equal("AUTH-DEV", decoded.DeviceId);
        Assert.Equal(FaultType.None, decoded.ActiveFault);
        Assert.Equal(55.5, decoded.BatteryPercent, 5);
    }

    [Fact]
    public void Wrong_key_rejects_with_bad_mac_failure()
    {
        var frame = new TelemetryFrame(
            1,
            DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            "X",
            80,
            25,
            0,
            0,
            0,
            0,
            1000,
            FaultType.None);

        var line = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, UnitTestKey, Guid.NewGuid());
        var wrongKey = Encoding.UTF8.GetBytes("wrong-key-not-32bytes-minimum!!");

        Assert.False(AuthenticatedTelemetryWire.TryVerifyDatagram(line, wrongKey, out _, out var failure));
        Assert.Equal(AuthenticatedTelemetryVerifyFailure.BadMacOrWrongKey, failure);
    }

    [Fact]
    public void Tampered_packet_id_rejects_with_bad_mac()
    {
        var packetId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var frame = new TelemetryFrame(
            2,
            DateTimeOffset.Parse("2026-01-02T00:00:00Z"),
            "Y",
            81,
            26,
            1,
            1,
            1,
            1,
            1100,
            FaultType.None);

        var line = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, UnitTestKey, packetId);
        // System.Text.Json emits packetId as hyphenated GUID ("D"); "N" never matches, so tampering must use the same shape.
        var tampered = line.Replace(packetId.ToString("D"), "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", StringComparison.Ordinal);

        Assert.False(AuthenticatedTelemetryWire.TryVerifyDatagram(tampered, UnitTestKey, out _, out var failure));
        Assert.Equal(AuthenticatedTelemetryVerifyFailure.BadMacOrWrongKey, failure);
    }

    [Fact]
    public void TryDecodeUdpDatagram_authenticated_only_rejects_plain_json()
    {
        var frame = new TelemetryFrame(
            3,
            DateTimeOffset.Parse("2026-01-03T00:00:00Z"),
            "Z",
            82,
            27,
            2,
            2,
            2,
            2,
            1200,
            FaultType.None);
        var plain = TelemetryJsonSerializer.SerializeWire(frame);
        var options = TelemetryUdpIngressOptions.AuthenticatedOnly;

        Assert.False(TelemetryTransport.TryDecodeUdpDatagram(plain, in options, out _, out var authFailure));
        Assert.Null(authFailure);
    }

    [Fact]
    public void TryDecodeUdp_datagram_with_allow_plain_accepts_signed_then_plain()
    {
        var key = TelemetrySecurityConstants.DemoSharedKeyUtf8;
        var frame = new TelemetryFrame(
            4,
            DateTimeOffset.Parse("2026-01-04T00:00:00Z"),
            "P",
            83,
            28,
            3,
            3,
            3,
            3,
            1300,
            FaultType.None);
        var signed = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, key.Span, Guid.NewGuid());
        var plain = TelemetryJsonSerializer.SerializeWire(frame);
        var options = new TelemetryUdpIngressOptions(key, allowPlaintextFallback: true);

        Assert.True(TelemetryTransport.TryDecodeUdpDatagram(signed, in options, out var a, out _));
        Assert.NotNull(a);

        Assert.True(TelemetryTransport.TryDecodeUdpDatagram(plain, in options, out var b, out _));
        Assert.NotNull(b);
        Assert.Equal(a!.Sequence, b!.Sequence);
    }
}
