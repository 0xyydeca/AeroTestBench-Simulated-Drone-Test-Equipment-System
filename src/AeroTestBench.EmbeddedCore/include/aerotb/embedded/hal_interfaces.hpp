#pragma once

namespace aerotb::embedded {

/// Minimal HAL-style readouts for portfolio discussions (no vendor SDK).
struct AccelSample {
    double ax, ay, az;
    double die_temp_c;
};

struct GyroSample {
    double wx, wy, wz;
};

struct BatterySample {
    double percent;
    double volts;
    double amps;
};

struct GpsSample {
    double lat_deg;
    double lon_deg;
    double alt_m;
    double speed_mps;
};

class IAccelerometerDriver {
public:
    virtual ~IAccelerometerDriver() = default;
    virtual AccelSample read() = 0;
};

class IGyroscopeDriver {
public:
    virtual ~IGyroscopeDriver() = default;
    virtual GyroSample read() = 0;
};

class IBatteryDriver {
public:
    virtual ~IBatteryDriver() = default;
    virtual BatterySample read() = 0;
};

class IGpsDriver {
public:
    virtual ~IGpsDriver() = default;
    virtual GpsSample read() = 0;
};

} // namespace aerotb::embedded
