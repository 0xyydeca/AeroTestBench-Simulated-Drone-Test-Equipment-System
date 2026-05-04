namespace AeroTestBench.Core.Drivers;

/// <summary>
/// Abstraction for <b>sensor hardware</b> (temperature, altitude, speed, GPS) as seen by flight or test firmware.
/// Real products wrap vendor SDKs or SPI/I2C reads behind an interface so application code stays testable.
/// </summary>
public interface ISensorDriver
{
    /// <summary>Human-readable label for logs (for example, "SimulatedBno055").</summary>
    string DriverName { get; }

    /// <summary>Captures one coherent snapshot from the simulated sensor front-end.</summary>
    SensorMeasurement Read();
}
