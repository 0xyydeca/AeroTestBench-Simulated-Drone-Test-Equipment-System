namespace AeroTestBench.Core.Drivers;

/// <summary>
/// Abstraction for <b>power monitoring</b> (battery state, bus voltage, current draw). Bench software often reads
/// these values through a driver that hides ADC scaling and calibration tables.
/// </summary>
public interface IPowerSupplyDriver
{
    string DriverName { get; }

    PowerSupplyMeasurement Read();
}
