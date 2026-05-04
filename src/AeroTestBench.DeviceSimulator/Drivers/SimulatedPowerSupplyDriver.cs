using AeroTestBench.Core.Drivers;

namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>
/// Pretend battery / power monitor driver. Voltage and current are derived coarsely from the simulated pack %
/// so beginners see believable triplets (not independent random noise on every field).
/// </summary>
public sealed class SimulatedPowerSupplyDriver : IPowerSupplyDriver
{
    private readonly Random _random;
    private double _batteryPercent = 82;

    public SimulatedPowerSupplyDriver(Random random) => _random = random;

    /// <inheritdoc />
    public string DriverName => "SimulatedPowerMonitor";

    /// <inheritdoc />
    public PowerSupplyMeasurement Read()
    {
        _batteryPercent = Clamp(_batteryPercent + (_random.NextDouble() - 0.48) * 2, 15, 100);

        double volts;
        if (NativeDriverInterop.TryGetNativeBatteryVoltage() is { } nativeVolts)
        {
            volts = nativeVolts + (_random.NextDouble() - 0.5) * 0.02;
        }
        else
        {
            // Very simple “lookup”: higher state-of-charge → higher resting voltage (demo only, not a real fuel gauge).
            volts = 10.5 + _batteryPercent / 100.0 * (12.6 - 10.5);
            volts += (_random.NextDouble() - 0.5) * 0.05;
        }

        var amps = 2.0 + _random.NextDouble() * 6.0;

        return new PowerSupplyMeasurement(_batteryPercent, volts, amps);
    }

    private static double Clamp(double value, double min, double max) =>
        Math.Min(max, Math.Max(min, value));
}
