using AeroTestBench.Core.Drivers;

namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>Simulated battery management — shares rail state with motor proxy in <see cref="SimulatedHalState"/>.</summary>
public sealed class SimulatedBatteryDriver : IBatteryDriver
{
    private readonly SimulatedHalState _state;

    public SimulatedBatteryDriver(SimulatedHalState state) => _state = state;

    public string DriverName => "SimulatedBms";

    public BatterySample Read()
    {
        _state.BatteryPercent = SimulatedHalState.Clamp(
            _state.BatteryPercent + (_state.Random.NextDouble() - 0.52) * 0.35,
            8,
            100);
        _state.VoltageVolts = SimulatedHalState.Clamp(10.5 + _state.BatteryPercent * 0.022, 10.2, 12.8);
        _state.CurrentAmperes = SimulatedHalState.Clamp(
            1.2 + _state.MotorRpmProxy / 9000.0 + (_state.Random.NextDouble() - 0.5) * 0.2,
            0.2,
            18);
        return new BatterySample(_state.BatteryPercent, _state.VoltageVolts, _state.CurrentAmperes);
    }
}
