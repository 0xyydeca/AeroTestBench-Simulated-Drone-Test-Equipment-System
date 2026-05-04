#pragma once

#include "vehicle_parameters.hpp"

namespace aerosim {

/**
 * Relates **normalized throttle** [0,1] to **vertical thrust** [N] and a representative **RPM**.
 *
 * This is not a motor-timing / ESC model — just a smooth map so the flight dynamics can feel
 * "drone-like" for teaching. Civilian use only (no guidance or targeting hooks).
 */
class MotorModel {
public:
    /** Thrust along +Z [N], capped by `max_thrust_n`. */
    double thrust_newtons(double throttle_0_to_1, const VehicleParameters& params) const;

    /** Simple RPM curve: linear in throttle for readability in CSV plots. */
    double rpm(double throttle_0_to_1, const VehicleParameters& params) const;
};

} // namespace aerosim
