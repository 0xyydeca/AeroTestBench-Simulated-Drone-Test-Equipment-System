namespace AeroTestBench.Core.Drivers;

/// <summary>
/// Abstraction for <b>motor / ESC feedback</b>. Production code often asks a driver for RPM and health flags
/// instead of poking PWM registers directly—this is the same idea, just simulated.
/// </summary>
public interface IMotorDriver
{
    string DriverName { get; }

    MotorMeasurement Read();
}
