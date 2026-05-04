#pragma once

#include "vec3.hpp"

namespace aerosim {

/**
 * Truth state of the vehicle at one instant (before sensor noise).
 *
 * This is what a perfect observer would see. Educational simulators often split
 * **truth** (physics integration) from **sensors** (noisy measurements) so you can
 * test estimators and controllers separately.
 */
class VehicleState {
public:
    /// Position in meters; **z** is altitude above the origin (flat Earth).
    Vec3 position{};

    /// Velocity in m/s (inertial frame, same axes as position).
    Vec3 velocity{};

    /// Acceleration in m/s² from last dynamics step (useful for logging and IMU emulation).
    Vec3 acceleration{};

    /// Battery state of charge, **0..1** (1 = full). Not a voltage model in this beginner core.
    double battery_soc{1.0};

    /// Lumped "motor / electronics" temperature in °C (very crude thermal mass toy model).
    double temperature_c{25.0};

    /// Propeller speed in RPM (derived from throttle — not a first-principles blade model).
    double motor_rpm{0.0};

    /**
     * Altitude tracking error used for logging: setpoint altitude minus **true** altitude (m).
     * The PID loop may use a **noisy** altitude; this field stores the error against truth for
     * analysis and CSV export.
     */
    double control_error_altitude_m{0.0};
};

} // namespace aerosim
