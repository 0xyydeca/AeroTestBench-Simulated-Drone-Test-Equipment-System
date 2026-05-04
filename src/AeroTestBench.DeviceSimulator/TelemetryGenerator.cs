using AeroTestBench.Core.Drivers;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Builds each <see cref="TelemetryFrame"/> by reading split HAL drivers (accelerometer, gyro, GPS, battery, motor)
/// the way embedded firmware composes one telemetry record from several bus transactions.
/// </summary>
public sealed class TelemetryGenerator
{
    private readonly IAccelerometerDriver _accelerometer;
    private readonly IGyroscopeDriver _gyroscope;
    private readonly IGpsDriver _gps;
    private readonly IBatteryDriver _battery;
    private readonly IMotorDriver _motor;
    private readonly string _deviceId;
    private long _sequence;

    public TelemetryGenerator(
        IAccelerometerDriver accelerometer,
        IGyroscopeDriver gyroscope,
        IGpsDriver gps,
        IBatteryDriver battery,
        IMotorDriver motor,
        string deviceId)
    {
        _accelerometer = accelerometer;
        _gyroscope = gyroscope;
        _gps = gps;
        _battery = battery;
        _motor = motor;
        _deviceId = deviceId;
    }

    /// <summary>Last IMU snapshot (gyro is read each tick for HAL realism; not all axes are on the UDP wire).</summary>
    public GyroscopeSample LastGyro { get; private set; }

    /// <summary>Last accelerometer snapshot.</summary>
    public AccelerometerSample LastAccelerometer { get; private set; }

    /// <summary>Last motor snapshot (RPM is on the wire; health is driver-local detail).</summary>
    public MotorMeasurement LastMotor { get; private set; }

    /// <summary>Last battery snapshot (percent on the wire; V/I are driver-local detail).</summary>
    public BatterySample LastBattery { get; private set; }

    /// <summary>Creates the next frame with <see cref="FaultType.None"/>; faults are layered on later.</summary>
    public TelemetryFrame CreateNextFrame()
    {
        _sequence++;

        var a = _accelerometer.Read();
        var g = _gyroscope.Read();
        var p = _gps.Read();
        var b = _battery.Read();
        var m = _motor.Read();

        LastAccelerometer = a;
        LastGyro = g;
        LastBattery = b;
        LastMotor = m;

        return new TelemetryFrame(
            _sequence,
            DateTimeOffset.UtcNow,
            _deviceId,
            b.Percent,
            a.DieTemperatureCelsius,
            p.AltitudeMeters,
            p.SpeedMetersPerSecond,
            p.LatitudeDegrees,
            p.LongitudeDegrees,
            m.MotorRpm,
            ActiveFault: FaultType.None);
    }
}
