using AeroTestBench.Core.Drivers;

namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>Simulated MEMS accelerometer + die temperature (maps to native optional temperature path).</summary>
public sealed class SimulatedAccelerometerDriver : IAccelerometerDriver
{
    private readonly SimulatedHalState _state;

    public SimulatedAccelerometerDriver(SimulatedHalState state) => _state = state;

    public string DriverName => "SimulatedAccel+Temp";

    public AccelerometerSample Read()
    {
        if (NativeDriverInterop.TryGetNativeTemperature() is { } nativeTemp)
            _state.TemperatureCelsius = SimulatedHalState.Clamp(nativeTemp, 20, 55);
        else
        {
            _state.TemperatureCelsius = SimulatedHalState.Clamp(
                _state.TemperatureCelsius + (_state.Random.NextDouble() - 0.5) * 1.2,
                20,
                45);
        }

        var n = _state.Random.NextDouble() * 0.02;
        return new AccelerometerSample(0.02 + n, -0.01 + n, 9.81 + n * 0.5, _state.TemperatureCelsius);
    }
}
