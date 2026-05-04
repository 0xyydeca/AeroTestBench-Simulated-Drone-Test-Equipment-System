using AeroTestBench.Core.Drivers;
using AeroTestBench.Core.Enums;

namespace AeroTestBench.DeviceSimulator.Drivers;

/// <summary>
/// Pretend motor controller driver. RPM and health come from the same logical “hardware” snapshot so telemetry stays consistent.
/// </summary>
public sealed class SimulatedMotorDriver : IMotorDriver
{
    private readonly SimulatedHalState _state;

    public SimulatedMotorDriver(SimulatedHalState state) => _state = state;

    /// <inheritdoc />
    public string DriverName => "SimulatedEscMotor";

    /// <inheritdoc />
    public MotorMeasurement Read()
    {
        double rpm;
        if (NativeDriverInterop.TryGetNativeMotorRpm() is { } nativeRpm)
            rpm = SimulatedHalState.Clamp(nativeRpm, 800, 4000);
        else
        {
            rpm = SimulatedHalState.Clamp(
                _state.MotorRpmProxy + (_state.Random.NextDouble() - 0.5) * 80,
                800,
                3200);
        }

        _state.MotorRpmProxy = rpm;

        var health = rpm switch
        {
            < 1100 => MotorHealthStatus.Degraded,
            > 3000 => MotorHealthStatus.Degraded,
            _ => MotorHealthStatus.Healthy
        };

        return new MotorMeasurement(rpm, health);
    }
}
