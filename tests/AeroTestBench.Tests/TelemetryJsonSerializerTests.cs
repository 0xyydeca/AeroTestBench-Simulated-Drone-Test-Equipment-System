using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Telemetry;

namespace AeroTestBench.Tests;

public sealed class TelemetryJsonSerializerTests
{
    [Fact]
    public void Wire_roundtrip_preserves_values_and_fault_string_names()
    {
        var original = new TelemetryFrame(
            7,
            DateTimeOffset.Parse("2025-06-01T12:00:00Z"),
            "JSON-DEV",
            55.5,
            40,
            25,
            1.5,
            12.3,
            -45.6,
            2100,
            FaultType.LowBattery);

        var json = TelemetryJsonSerializer.SerializeWire(original);
        Assert.Contains("LOW_BATTERY", json, StringComparison.Ordinal);

        Assert.True(TelemetryJsonSerializer.TryDeserialize(json, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(original.Sequence, decoded.Sequence);
        Assert.Equal(original.DeviceId, decoded.DeviceId);
        Assert.Equal(FaultType.LowBattery, decoded.ActiveFault);
        Assert.Equal(original.BatteryPercent, decoded.BatteryPercent, 2);
    }

    [Fact]
    public void TelemetryFrame_serializes_to_json_wire_form()
    {
        var frame = new TelemetryFrame(
            42,
            DateTimeOffset.Parse("2026-03-10T15:30:00Z"),
            "WIRE-1",
            72.25,
            22.5,
            100,
            8.1,
            33,
            -118.4,
            4500,
            FaultType.None);

        var json = TelemetryJsonSerializer.SerializeWire(frame);
        Assert.False(string.IsNullOrWhiteSpace(json));
        Assert.Contains("\"sequence\":42", json, StringComparison.Ordinal);
        Assert.Contains("WIRE-1", json, StringComparison.Ordinal);
        Assert.Contains("NONE", json, StringComparison.Ordinal);
    }

    [Fact]
    public void TelemetryFrame_roundtrips_serialize_then_deserialize()
    {
        var original = new TelemetryFrame(
            99,
            DateTimeOffset.Parse("2026-04-01T00:00:00+00:00"),
            "RT-DEV",
            60,
            31,
            12.5,
            4.4,
            -1.2,
            3.4,
            3200,
            FaultType.SensorDropout);

        var json = TelemetryJsonSerializer.SerializeWire(original);
        Assert.True(TelemetryJsonSerializer.TryDeserialize(json, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(original.Sequence, decoded.Sequence);
        Assert.Equal(original.DeviceId, decoded.DeviceId);
        Assert.Equal(original.TimestampUtc, decoded.TimestampUtc);
        Assert.Equal(original.ActiveFault, decoded.ActiveFault);
        Assert.Equal(original.BatteryPercent, decoded.BatteryPercent, 5);
        Assert.Equal(original.TemperatureCelsius, decoded.TemperatureCelsius, 5);
        Assert.Equal(original.MotorRpm, decoded.MotorRpm, 3);
    }
}
