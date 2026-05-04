using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Telemetry;

namespace AeroTestBench.Tests;

public sealed class TelemetryFrameCodecTests
{
    [Fact]
    public void Encode_decode_roundtrip_preserves_fields()
    {
        var original = new TelemetryFrame(
            42,
            DateTimeOffset.Parse("2024-01-02T03:04:05Z"),
            "DEV-1",
            82.5,
            31.2,
            120.5,
            4.25,
            37.123456,
            -122.987654,
            6000,
            FaultType.None);

        var line = TelemetryFrameCodec.Encode(original);
        Assert.True(TelemetryFrameCodec.TryDecode(line, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(original.Sequence, decoded.Sequence);
        Assert.Equal(original.TimestampUtc, decoded.TimestampUtc);
        Assert.Equal(original.DeviceId, decoded.DeviceId);
        Assert.Equal(original.BatteryPercent, decoded.BatteryPercent, 2);
        Assert.Equal(original.TemperatureCelsius, decoded.TemperatureCelsius, 2);
        Assert.Equal(original.AltitudeMeters, decoded.AltitudeMeters, 2);
        Assert.Equal(original.SpeedMetersPerSecond, decoded.SpeedMetersPerSecond, 3);
        Assert.Equal(original.LatitudeDegrees, decoded.LatitudeDegrees, 5);
        Assert.Equal(original.LongitudeDegrees, decoded.LongitudeDegrees, 5);
        Assert.Equal(original.MotorRpm, decoded.MotorRpm, 0);
        Assert.Equal(original.ActiveFault, decoded.ActiveFault);
    }

    [Theory]
    [InlineData("")]
    [InlineData("V1|1|0|DEV|1|1|1|1|1|1|1|0")]
    [InlineData("V2|x|0|DEV|1|1|1|1|1|1|1|0")]
    public void TryDecode_rejects_malformed_frames(string line)
    {
        Assert.False(TelemetryFrameCodec.TryDecode(line, out var frame));
        Assert.Null(frame);
    }
}
