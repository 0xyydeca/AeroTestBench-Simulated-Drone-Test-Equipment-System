using AeroTestBench.Core.Diagnostics;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Tests;

public sealed class DiagnosticEvaluatorTests
{
    private static TelemetryFrame Frame(double batteryPercent) =>
        new(
            1,
            DateTimeOffset.UtcNow,
            "DEV-1",
            batteryPercent,
            30,
            50,
            5,
            10,
            20,
            1000,
            FaultType.None);

    [Fact]
    public void EvaluatePowerBus_passes_when_battery_healthy()
    {
        var result = DiagnosticEvaluator.EvaluatePowerBus("PWR-1", Frame(50));
        Assert.True(result.Passed);
        Assert.Equal(TestOutcome.Pass, result.Outcome);
        Assert.Equal("PWR-1", result.TestId);
    }

    [Fact]
    public void EvaluatePowerBus_fails_when_battery_low()
    {
        var result = DiagnosticEvaluator.EvaluatePowerBus("PWR-1", Frame(10));
        Assert.False(result.Passed);
        Assert.Equal(TestOutcome.Fail, result.Outcome);
    }
}
