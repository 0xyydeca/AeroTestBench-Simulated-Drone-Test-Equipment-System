#pragma once

#include "environment_state.hpp"
#include "vehicle_parameters.hpp"
#include "vehicle_state.hpp"

namespace aerosim {

/**
 * Computes **gravity** and **aerodynamic drag** in a simple point-mass model.
 *
 * Drag uses air-relative velocity: v_air = v_vehicle - v_wind. This is the same *idea* as
 * wind-tunnel relative flow, but massively simplified (no angle-of-attack tables).
 */
class EnvironmentModel {
public:
    /** Downward force from gravity: (0, 0, -m*g) using `env.gravity_m_s2`. */
    Vec3 gravity_force(const VehicleParameters& params, const EnvironmentState& env) const;

    /**
     * Drag opposing **air-relative** velocity:
     * F_d = -0.5 * rho * Cd * A * |v_air| * v_air
     * (quadratic drag — reasonable first pass for small drones at modest speeds).
     */
    Vec3 drag_force(const VehicleParameters& params, const EnvironmentState& env, const VehicleState& state) const;
};

} // namespace aerosim
