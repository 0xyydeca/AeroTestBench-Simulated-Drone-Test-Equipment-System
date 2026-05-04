namespace AeroTestBench.Core.Drivers;

/// <summary>One read from a 3-axis accelerometer with die temperature (simulated IMU).</summary>
public readonly record struct AccelerometerSample(
    double Ax,
    double Ay,
    double Az,
    double DieTemperatureCelsius);

/// <summary>Angular rates (rad/s) from a gyroscope.</summary>
public readonly record struct GyroscopeSample(double WxRadS, double WyRadS, double WzRadS);

/// <summary>Battery state from a fuel gauge / BMS.</summary>
public readonly record struct BatterySample(double Percent, double VoltageVolts, double CurrentAmperes);

/// <summary>GPS / GNSS fix snapshot.</summary>
public readonly record struct GpsSample(
    double LatitudeDegrees,
    double LongitudeDegrees,
    double AltitudeMeters,
    double SpeedMetersPerSecond);
