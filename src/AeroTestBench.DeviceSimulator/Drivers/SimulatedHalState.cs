namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>
/// Shared drift state for the split HAL drivers (one coherent physics step per control tick).
/// </summary>
public sealed class SimulatedHalState
{
    public SimulatedHalState(Random random) => Random = random;

    public Random Random { get; }

    public double TemperatureCelsius = 32;
    public double AltitudeMeters = 18;
    public double SpeedMetersPerSecond = 0.4;
    public double LatitudeDegrees = 37.7749;
    public double LongitudeDegrees = -122.4194;
    public double BatteryPercent = 92;
    public double VoltageVolts = 12.45;
    public double CurrentAmperes = 2.1;
    public double MotorRpmProxy = 1800;

    public static double Clamp(double value, double min, double max) =>
        Math.Min(max, Math.Max(min, value));
}
