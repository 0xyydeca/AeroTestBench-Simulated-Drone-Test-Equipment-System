#pragma once

#include <cstdint>
#include <string>

namespace aerotb::embedded {

/// Compact logical telemetry record (C++ teaching shape; wire JSON differs in the .NET path).
struct TelemetryPacketV1 {
    std::int64_t sequence{0};
    std::int64_t unix_ms{0};
    std::string device_id;
    double battery_percent{0};
    double temperature_c{0};
    double altitude_m{0};
    double speed_mps{0};
    double motor_rpm{0};
};

} // namespace aerotb::embedded
