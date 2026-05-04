using AeroTestBench.Core.Drivers;

namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>Simulated gyro — rates loosely tied to speed change (teaching fusion boundary).</summary>
public sealed class SimulatedGyroscopeDriver : IGyroscopeDriver
{
    private readonly SimulatedHalState _state;

    public SimulatedGyroscopeDriver(SimulatedHalState state) => _state = state;

    public string DriverName => "SimulatedGyro";

    public GyroscopeSample Read()
    {
        var wz = (_state.Random.NextDouble() - 0.5) * 0.08 + _state.SpeedMetersPerSecond * 0.01;
        var wx = (_state.Random.NextDouble() - 0.5) * 0.03;
        var wy = (_state.Random.NextDouble() - 0.5) * 0.03;
        return new GyroscopeSample(wx, wy, wz);
    }
}
