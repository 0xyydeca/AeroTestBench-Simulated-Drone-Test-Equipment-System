using AeroTestBench.Core.Enums;
using AeroTestBench.DeviceSimulator;

namespace AeroTestBench.Tests;

public sealed class CommandProcessorTests
{
    private static (CommandProcessor Processor, FaultInjector Injector, FaultInjectionService Injection) CreateSystem()
    {
        var random = new Random(42);
        var state = new DeviceRuntimeState();
        var injector = new FaultInjector(random, 0);
        var injection = new FaultInjectionService(injector, random);
        var processor = new CommandProcessor(state, injection);
        return (processor, injector, injection);
    }

    [Fact]
    public void Inject_fault_low_battery_latches_until_clear()
    {
        var (p, injector, _) = CreateSystem();
        Assert.Equal("OK FAULT_INJECTED", p.ProcessLine("INJECT_FAULT LOW_BATTERY"));
        Assert.NotEqual(FaultType.None, injector.ActiveFault);

        Assert.Equal("OK FAULTS_CLEARED", p.ProcessLine("CLEAR_FAULTS"));
        Assert.Equal(FaultType.None, injector.ActiveFault);
    }

    [Fact]
    public void Clear_faults_alias_reset_faults()
    {
        var (p, injector, _) = CreateSystem();
        p.ProcessLine("INJECT_FAULT SENSOR_DROPOUT");
        Assert.Equal("OK FAULTS_RESET", p.ProcessLine("RESET_FAULTS"));
        Assert.Equal(FaultType.None, injector.ActiveFault);
    }

    [Fact]
    public void Inject_fault_unknown_returns_error()
    {
        var (p, _, _) = CreateSystem();
        Assert.Equal("ERROR UNKNOWN_FAULT", p.ProcessLine("INJECT_FAULT NOT_A_REAL_FAULT"));
    }

    [Fact]
    public void Inject_fault_udp_loss_sets_probability()
    {
        var (p, _, inj) = CreateSystem();
        Assert.Equal("OK FAULT_INJECTED", p.ProcessLine("INJECT_FAULT UDP_LOSS 0.5"));
        Assert.Equal(0.5, inj.UdpLossProbability);
    }

    [Fact]
    public void Inject_fault_tcp_timeout_sets_delay_ms()
    {
        var (p, _, inj) = CreateSystem();
        Assert.Equal("OK FAULT_INJECTED", p.ProcessLine("INJECT_FAULT TCP_TIMEOUT 8000"));
        Assert.Equal(8000, inj.TcpCommandDelayMs);
    }

    [Fact]
    public void Start_returns_ok_started()
    {
        var (p, _, _) = CreateSystem();
        Assert.Equal("OK STARTED", p.ProcessLine("START"));
    }

    [Fact]
    public void Stop_returns_ok_stopped()
    {
        var (p, _, _) = CreateSystem();
        Assert.Equal("OK STOPPED", p.ProcessLine("STOP"));
    }

    [Fact]
    public void Status_reflects_running_after_start_and_stopped_after_stop()
    {
        var (p, _, _) = CreateSystem();
        Assert.Equal("OK STARTED", p.ProcessLine("START"));
        Assert.Equal("STATUS TELEMETRY_ON ARMED", p.ProcessLine("STATUS"));
        Assert.Equal("OK STOPPED", p.ProcessLine("STOP"));
        Assert.Equal("STATUS TELEMETRY_OFF SHUTDOWN", p.ProcessLine("STATUS"));
    }

    [Fact]
    public void Flight_fsm_start_takeoff_land_sequence()
    {
        var (p, _, _) = CreateSystem();
        Assert.Equal("ERROR STATE_TRANSITION_DENIED from Booting", p.ProcessLine("TAKEOFF"));
        Assert.Equal("OK STARTED", p.ProcessLine("START"));
        Assert.Equal("OK FLIGHT", p.ProcessLine("TAKEOFF"));
        Assert.Equal("ERROR STATE_TRANSITION_DENIED from Flight", p.ProcessLine("START"));
        Assert.Equal("OK ARMED", p.ProcessLine("LAND"));
        Assert.Equal("ERROR STATE_TRANSITION_DENIED from Armed", p.ProcessLine("LAND"));
    }

    [Fact]
    public void Inject_low_battery_moves_armed_to_safe_mode()
    {
        var random = new Random(42);
        var state = new DeviceRuntimeState();
        var injector = new FaultInjector(random, 0);
        var injection = new FaultInjectionService(injector, random);
        var p = new CommandProcessor(state, injection);
        Assert.Equal("OK STARTED", p.ProcessLine("START"));
        Assert.Equal("OK FAULT_INJECTED", p.ProcessLine("INJECT_FAULT LOW_BATTERY"));
        Assert.Equal(DeviceFlightState.SafeMode, state.Flight.CurrentState);
        Assert.Equal("OK FAULTS_CLEARED", p.ProcessLine("CLEAR_FAULTS"));
        Assert.Equal(DeviceFlightState.Idle, state.Flight.CurrentState);
    }

    [Fact]
    public void Inject_motor_failure_in_flight_sets_fault_state()
    {
        var random = new Random(42);
        var state = new DeviceRuntimeState();
        var injector = new FaultInjector(random, 0);
        var injection = new FaultInjectionService(injector, random);
        var p = new CommandProcessor(state, injection);
        Assert.Equal("OK STARTED", p.ProcessLine("START"));
        Assert.Equal("OK FLIGHT", p.ProcessLine("TAKEOFF"));
        Assert.Equal("OK FAULT_INJECTED", p.ProcessLine("INJECT_FAULT MOTOR_FAILURE"));
        Assert.Equal(DeviceFlightState.Fault, state.Flight.CurrentState);
    }

    [Fact]
    public void Unknown_command_returns_error()
    {
        var (p, _, _) = CreateSystem();
        Assert.Equal("ERROR UNKNOWN_COMMAND", p.ProcessLine("NOT_A_REAL_VERB"));
    }
}
