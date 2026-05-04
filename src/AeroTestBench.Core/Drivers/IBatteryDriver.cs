namespace AeroTestBench.Core.Drivers;

/// <summary>Hardware abstraction for battery / fuel gauge.</summary>
public interface IBatteryDriver
{
    string DriverName { get; }

    BatterySample Read();
}
