using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Telemetry;

namespace AeroTestBench.Tests;

public sealed class TelemetryTransportTests
{
    [Fact]
    public void TryDecodeAny_accepts_json_line()
    {
        var frame = new TelemetryFrame(
            1,
            DateTimeOffset.UtcNow,
            "T",
            80,
            30,
            10,
            1,
            0,
            0,
            1000,
            FaultType.None);
        var json = TelemetryJsonSerializer.SerializeWire(frame);
        Assert.True(TelemetryTransport.TryDecodeAny(json, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal("T", decoded.DeviceId);
    }

    [Fact]
    public void TryDecodeAny_accepts_v2_pipe_line()
    {
        var frame = new TelemetryFrame(
            2,
            DateTimeOffset.UtcNow,
            "P",
            81,
            31,
            11,
            2,
            1,
            1,
            1100,
            FaultType.None);
        var line = TelemetryFrameCodec.Encode(frame);
        Assert.True(TelemetryTransport.TryDecodeAny(line, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(2, decoded.Sequence);
    }
}
