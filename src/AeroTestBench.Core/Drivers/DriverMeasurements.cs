using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Drivers;

/// <summary>One snapshot from the simulated navigation / environment sensor pack.</summary>
public readonly record struct SensorMeasurement(
    double TemperatureCelsius,
    double AltitudeMeters,
    double SpeedMetersPerSecond,
    double LatitudeDegrees,
    double LongitudeDegrees);

/// <summary>One snapshot from the simulated motor controller (ESC + motor feedback).</summary>
public readonly record struct MotorMeasurement(double MotorRpm, MotorHealthStatus Health);

/// <summary>One snapshot from the simulated battery management / power rail monitor.</summary>
public readonly record struct PowerSupplyMeasurement(
    double BatteryPercent,
    double VoltageVolts,
    double CurrentAmperes);
