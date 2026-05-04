#pragma once

#include "vec3.hpp"

namespace aerosim {

/**
 * Exogenous environment inputs that the vehicle does not control.
 *
 * **Wind** is modeled as a uniform vector in the inertial frame (civilian weather disturbance).
 * There is **no** terrain following, gust spectra, or micro-scale turbulence in this beginner core.
 */
class EnvironmentState {
public:
    /// Wind velocity [m/s] in the same frame as the vehicle (constant until you change it).
    Vec3 wind_velocity_ms{0.0, 0.0, 0.0};

    /// Gravitational acceleration magnitude [m/s²] (positive number; direction handled in model).
    double gravity_m_s2{9.81};
};

} // namespace aerosim
