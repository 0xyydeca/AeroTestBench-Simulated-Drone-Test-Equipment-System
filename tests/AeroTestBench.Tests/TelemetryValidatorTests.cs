using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Validation;

namespace AeroTestBench.Tests;

public sealed class TelemetryValidatorTests
{
    private static TelemetryFrame Nominal() =>
        new(
            1,
            DateTimeOffset.UtcNow,
            "DEV-1",
            BatteryPercent: 80,
            TemperatureCelsius: 30,
            AltitudeMeters: 50,
            SpeedMetersPerSecond: 5,
            LatitudeDegrees: 10,
            LongitudeDegrees: 20,
            MotorRpm: 3000,
            ActiveFault: FaultType.None);

    [Fact]
    public void Good_telemetry_passes()
    {
        var result = TelemetryValidator.Default.ValidateAgainstLimits(Nominal());
        Assert.Equal(TestOutcome.Pass, result.Outcome);
        Assert.True(result.Passed);
        Assert.Contains("ActiveFault is None", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Low_battery_fails()
    {
        var bad = Nominal() with { ActiveFault = FaultType.LowBattery, BatteryPercent = 3 };
        var result = TelemetryValidator.Default.ValidateAgainstLimits(bad);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
        Assert.False(result.Passed);
        Assert.Contains("LowBattery", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Overheating_fails()
    {
        var bad = Nominal() with { ActiveFault = FaultType.OverTemperature, TemperatureCelsius = 95 };
        var result = TelemetryValidator.Default.ValidateAgainstLimits(bad);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
        Assert.Contains("OverTemperature", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Motor_failure_fails()
    {
        var bad = Nominal() with { ActiveFault = FaultType.MotorAnomaly, MotorRpm = 5000 };
        var result = TelemetryValidator.Default.ValidateAgainstLimits(bad);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
        Assert.Contains("MotorAnomaly", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Sensor_dropout_fails()
    {
        var bad = Nominal() with { ActiveFault = FaultType.SensorDropout };
        var result = TelemetryValidator.Default.ValidateAgainstLimits(bad);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
        Assert.Contains("SensorDropout", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateAgainstLimits_fails_when_fault_active()
    {
        var bad = Nominal() with { ActiveFault = FaultType.LowBattery };
        var result = TelemetryValidator.Default.ValidateAgainstLimits(bad);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void ValidateAgainstLimits_fails_on_battery_out_of_range(double battery)
    {
        var frame = Nominal() with { BatteryPercent = battery };
        var result = TelemetryValidator.Default.ValidateAgainstLimits(frame);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
    }

    [Fact]
    public void ValidateAgainstLimits_fails_on_empty_device_id()
    {
        var frame = Nominal() with { DeviceId = "  " };
        var result = TelemetryValidator.Default.ValidateAgainstLimits(frame);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
    }
}
