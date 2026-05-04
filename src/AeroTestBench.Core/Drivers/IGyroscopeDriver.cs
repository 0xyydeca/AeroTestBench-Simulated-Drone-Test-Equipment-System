namespace AeroTestBench.Core.Drivers;

/// <summary>Hardware abstraction for a rate gyro (3-axis).</summary>
public interface IGyroscopeDriver
{
    string DriverName { get; }

    GyroscopeSample Read();
}
