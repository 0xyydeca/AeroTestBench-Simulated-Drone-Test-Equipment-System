/**
 * Minimal simulated "native driver" for learning only — not real hardware access.
 * Values are smooth waves so telemetry looks alive without linking a real HAL.
 */

#include "aero_native_driver.h"

#include <cmath>
#include <cstdint>

namespace {
std::uint64_t s_tick = 0;

double wave(double center, double amplitude, double phaseScale)
{
    const double t = static_cast<double>(s_tick) * phaseScale;
    return center + amplitude * std::sin(t);
}
} // namespace

AERO_API double GetSimulatedTemperature(void)
{
    ++s_tick;
    return wave(30.0, 8.0, 0.03);
}

AERO_API double GetSimulatedMotorRpm(void)
{
    return wave(2200.0, 600.0, 0.02);
}

AERO_API double GetSimulatedBatteryVoltage(void)
{
    return wave(11.4, 0.35, 0.025);
}
