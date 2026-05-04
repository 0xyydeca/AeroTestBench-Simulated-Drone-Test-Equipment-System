namespace AeroTestBench.Core.Drivers;

/// <summary>Hardware abstraction for an accelerometer + IMU temperature channel.</summary>
public interface IAccelerometerDriver
{
    string DriverName { get; }

    AccelerometerSample Read();
}
