using AeroTestBench.Core.Drivers;

namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>
/// Pretend implementation of <see cref="ISensorDriver"/> that returns slowly drifting values.
/// In real life this class would wrap a vendor library or bus reads; here it teaches the driver boundary.
/// </summary>
public sealed class SimulatedSensorDriver : ISensorDriver
{
    private const double Lat0 = 37.7749;
    private const double Lon0 = -122.4194;

    private readonly Random _random;
    private double _temperature = 32;
    private double _altitude = 18;
    private double _speed = 0.4;

    public SimulatedSensorDriver(Random random) => _random = random;

    /// <inheritdoc />
    public string DriverName => "SimulatedSensorPack";

    /// <inheritdoc />
    public SensorMeasurement Read()
    {
        // When the optional C++ library is present, temperature comes from native GetSimulatedTemperature(); otherwise we drift in C#.
        if (NativeDriverInterop.TryGetNativeTemperature() is { } nativeTemp)
            _temperature = Clamp(nativeTemp, 20, 55);
        else
            _temperature = Clamp(_temperature + (_random.NextDouble() - 0.5) * 1.2, 20, 45);

        _altitude = Clamp(_altitude + (_random.NextDouble() - 0.5) * 2, 5, 120);
        _speed = Clamp(_speed + (_random.NextDouble() - 0.5) * 0.15, 0, 12);

        var lat = Lat0 + (_random.NextDouble() - 0.5) * 0.002;
        var lon = Lon0 + (_random.NextDouble() - 0.5) * 0.002;

        return new SensorMeasurement(_temperature, _altitude, _speed, lat, lon);
    }

    private static double Clamp(double value, double min, double max) =>
        Math.Min(max, Math.Max(min, value));
}
