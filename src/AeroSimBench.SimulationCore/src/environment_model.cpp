#include <aerosim/environment_model.hpp>

namespace aerosim {

Vec3 EnvironmentModel::gravity_force(const VehicleParameters& params, const EnvironmentState& env) const
{
    // Negative Z = downward force in our +Z-up world.
    return {0.0, 0.0, -params.mass_kg * env.gravity_m_s2};
}

Vec3 EnvironmentModel::drag_force(const VehicleParameters& params, const EnvironmentState& env,
    const VehicleState& state) const
{
    const Vec3 v_air = state.velocity - env.wind_velocity_ms;
    const double speed = v_air.length();
    if (speed < 1e-6)
        return {};

    const double q = 0.5 * params.air_density_kg_m3 * params.drag_cd * params.frontal_area_m2;
    // Vector drag: magnitude grows with v^2, direction opposite v_air.
    const double drag_mag = q * speed * speed;
    const Vec3 direction = v_air * (1.0 / speed);
    return direction * (-drag_mag);
}

} // namespace aerosim
