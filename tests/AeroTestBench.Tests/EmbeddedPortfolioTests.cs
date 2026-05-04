using AeroTestBench.Core.Embedded;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Tests;

public sealed class EmbeddedPortfolioTests
{
    [Fact]
    public void Telemetry_ring_buffer_capacity_and_order()
    {
        var rb = new TelemetryRingBuffer(100);
        Assert.Equal(0, rb.Count);
        for (var i = 1; i <= 105; i++)
        {
            var f = new TelemetryFrame(
                i,
                DateTimeOffset.UtcNow,
                "d",
                90,
                25,
                10,
                0,
                0,
                0,
                1000,
                FaultType.None);
            rb.Push(f);
        }

        Assert.Equal(100, rb.Count);
        var snap = rb.SnapshotNewestFirst(3);
        Assert.Equal(105, snap[0].Sequence);
        Assert.Equal(104, snap[1].Sequence);
        Assert.Equal(103, snap[2].Sequence);
    }

    [Fact]
    public void Moving_average_rejects_spike_then_sustained_overheat()
    {
        var f = new MovingAverageTemperatureFilter(5, 18.0);
        for (var i = 0; i < 4; i++)
            f.Update(30.0 + i * 0.1);
        f.Update(200.0);
        Assert.True(f.LastFilteredCelsius < 100, "outlier should clamp toward previous");

        f.ResetForTests();
        for (var i = 0; i < 4; i++)
        {
            f.Update(82.0);
            Assert.False(f.TryRegisterSustainedOverheat(80.0, 5));
        }

        f.Update(82.0);
        Assert.True(f.TryRegisterSustainedOverheat(80.0, 5));
    }

    [Fact]
    public void Watchdog_trips_after_silence()
    {
        var w = new ControlLoopWatchdog(100);
        var t0 = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        w.SetLastIterationCompleteUtcForTests(t0);
        Assert.False(w.EvaluateAtIterationStart(t0.AddMilliseconds(50)));
        Assert.True(w.EvaluateAtIterationStart(t0.AddMilliseconds(250)));
    }

    [Fact]
    public void Flight_state_machine_watchdog_and_thermal_hooks()
    {
        var fsm = new DeviceFlightStateMachine();
        fsm.NotifyControlLoopTickCompleted();
        Assert.Equal(DeviceFlightState.Idle, fsm.CurrentState);
        Assert.True(fsm.TryStartArm(out _));
        Assert.True(fsm.TryTakeoff(out _));
        fsm.ForceSafeModeFromWatchdog();
        Assert.Equal(DeviceFlightState.SafeMode, fsm.CurrentState);
    }
}
