using System.Text;
using AeroTestBench.Core.Security;
using AeroTestBench.DeviceSimulator;

namespace AeroTestBench.Tests;

public sealed class SecureTcpCommandTests
{
    private static readonly byte[] UnitKey = Encoding.UTF8.GetBytes("unit-test-tcp-cmd-hmac-key-32b!");

    [Fact]
    public void Sign_verify_START_roundtrip()
    {
        var now = DateTimeOffset.Parse("2026-05-10T10:00:00Z");
        var line = SecureCommandWire.CreateSignedCommandLine("START", UnitKey, 1, now);
        long last = 0;
        Assert.True(SecureCommandWire.TryVerifyAndUnwrap(
            line,
            UnitKey,
            now,
            SecureCommandWire.DefaultMaxClockSkew,
            ref last,
            out var cmd,
            out var fail));
        Assert.Null(fail);
        Assert.Equal("START", cmd);
        Assert.Equal(1, last);
    }

    [Fact]
    public void Replay_sequence_rejected()
    {
        var now = DateTimeOffset.Parse("2026-05-10T10:00:00Z");
        var a = SecureCommandWire.CreateSignedCommandLine("START", UnitKey, 1, now);
        var b = SecureCommandWire.CreateSignedCommandLine("STOP", UnitKey, 2, now);
        long last = 0;
        Assert.True(SecureCommandWire.TryVerifyAndUnwrap(a, UnitKey, now, SecureCommandWire.DefaultMaxClockSkew, ref last, out _, out _));
        Assert.True(SecureCommandWire.TryVerifyAndUnwrap(b, UnitKey, now, SecureCommandWire.DefaultMaxClockSkew, ref last, out _, out _));
        Assert.False(SecureCommandWire.TryVerifyAndUnwrap(a, UnitKey, now, SecureCommandWire.DefaultMaxClockSkew, ref last, out _, out var replayFail));
        Assert.Equal(SecureCommandRejectReason.ReplayOrNonMonotonicSequence, replayFail);
    }

    [Fact]
    public void Stale_timestamp_rejected()
    {
        var issued = DateTimeOffset.Parse("2026-05-10T10:00:00Z");
        var verifyAt = issued.AddMinutes(10);
        var line = SecureCommandWire.CreateSignedCommandLine("STATUS", UnitKey, 1, issued);
        long last = 0;
        Assert.False(SecureCommandWire.TryVerifyAndUnwrap(
            line,
            UnitKey,
            verifyAt,
            TimeSpan.FromSeconds(60),
            ref last,
            out _,
            out var fail));
        Assert.Equal(SecureCommandRejectReason.StaleTimestamp, fail);
    }

    [Fact]
    public void Wrong_mac_key_rejected()
    {
        var now = DateTimeOffset.Parse("2026-05-10T10:00:00Z");
        var line = SecureCommandWire.CreateSignedCommandLine("START", UnitKey, 1, now);
        long last = 0;
        var wrong = Encoding.UTF8.GetBytes("wrong-key-32bytes-minimum-length!!");
        Assert.False(SecureCommandWire.TryVerifyAndUnwrap(
            line,
            wrong,
            now,
            SecureCommandWire.DefaultMaxClockSkew,
            ref last,
            out _,
            out var fail));
        Assert.Equal(SecureCommandRejectReason.BadMacOrWrongKey, fail);
    }

    [Fact]
    public void Disallowed_verb_cannot_be_signed()
    {
        Assert.Throws<ArgumentException>(() =>
            SecureCommandWire.CreateSignedCommandLine("HACK", UnitKey, 1, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void TcpSecureCommandSession_rejects_replayed_signed_line()
    {
        var opt = TcpCommandSecurityOptions.SignedOnly(new ReadOnlyMemory<byte>(UnitKey));
        var session = new TcpSecureCommandSession(opt);
        var random = new Random(1);
        var state = new DeviceRuntimeState();
        var injector = new FaultInjector(random, 0);
        var injection = new FaultInjectionService(injector, random, logger: null);
        var processor = new CommandProcessor(state, injection);

        var now = DateTimeOffset.UtcNow;
        var signed = SecureCommandWire.CreateSignedCommandLine("START", UnitKey, 1, now);
        Assert.Equal("OK STARTED", session.ProcessLine(signed, processor));
        Assert.Equal("ERROR REPLAY_COMMAND", session.ProcessLine(signed, processor));
    }
}
