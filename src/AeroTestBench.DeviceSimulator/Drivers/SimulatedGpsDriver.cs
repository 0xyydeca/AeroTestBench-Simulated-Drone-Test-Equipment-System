using AeroTestBench.Core.Drivers;

namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>Simulated GNSS — shares position/velocity state with other HAL blocks.</summary>
public sealed class SimulatedGpsDriver : IGpsDriver
{
    private readonly SimulatedHalState _state;

    public SimulatedGpsDriver(SimulatedHalState state) => _state = state;

    public string DriverName => "SimulatedGnss";

    public GpsSample Read()
    {
        _state.AltitudeMeters = SimulatedHalState.Clamp(
            _state.AltitudeMeters + (_state.Random.NextDouble() - 0.5) * 2,
            5,
            120);
        _state.SpeedMetersPerSecond = SimulatedHalState.Clamp(
            _state.SpeedMetersPerSecond + (_state.Random.NextDouble() - 0.5) * 0.15,
            0,
            12);

        _state.LatitudeDegrees += (_state.Random.NextDouble() - 0.5) * 0.0002;
        _state.LongitudeDegrees += (_state.Random.NextDouble() - 0.5) * 0.0002;

        return new GpsSample(
            _state.LatitudeDegrees,
            _state.LongitudeDegrees,
            _state.AltitudeMeters,
            _state.SpeedMetersPerSecond);
    }
}
