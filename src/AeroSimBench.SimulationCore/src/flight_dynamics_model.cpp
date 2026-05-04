#include <aerosim/flight_dynamics_model.hpp>

#include <algorithm>
#include <cmath>

namespace aerosim {

void FlightDynamicsModel::clamp_altitude_and_vertical_velocity(VehicleState& state)
{
    if (state.position.z < 0.0)
    {
        state.position.z = 0.0;
        if (state.velocity.z < 0.0)
            state.velocity.z = 0.0;
    }
}

void FlightDynamicsModel::apply_battery_and_thermal(
    VehicleState& state, const VehicleParameters& params, double motor_thrust_z_n, double dt)
{
    const double tmax = std::max(params.max_thrust_n, 1e-9);
    const double u = std::clamp(motor_thrust_z_n / tmax, 0.0, 1.0);
    const double power_w = u * params.peak_electrical_power_w;
    const double energy_j = power_w * dt;

    const double delta_soc = (params.battery_energy_joules > 1e-12) ? (-energy_j / params.battery_energy_joules) : 0.0;
    state.battery_soc += delta_soc;

    const double tau = 0.05;
    const double delta_temp_heating = params.thermal_gain_c_per_w * power_w * dt;
    const double delta_temp_relax = tau * (params.ambient_temperature_c - state.temperature_c) * dt;
    state.temperature_c += delta_temp_heating + delta_temp_relax;
}

void FlightDynamicsModel::sanitize_kinematics(VehicleState& state)
{
    auto bad = [](double v) { return !std::isfinite(v); };
    if (bad(state.acceleration.x) || bad(state.acceleration.y) || bad(state.acceleration.z))
        state.acceleration = {};
    if (bad(state.velocity.x) || bad(state.velocity.y) || bad(state.velocity.z))
        state.velocity = {};
    if (bad(state.position.x) || bad(state.position.y) || bad(state.position.z))
    {
        state.position.x = 0.0;
        state.position.y = 0.0;
        state.position.z = std::max(0.0, state.position.z);
    }

    const double v_cap = 500.0; // educational guard rail [m/s]
    const double spd = state.velocity.length();
    if (spd > v_cap && spd > 1e-12)
        state.velocity = state.velocity * (v_cap / spd);
}

void FlightDynamicsModel::clamp_soc_and_temperature(VehicleState& state)
{
    state.battery_soc = std::clamp(state.battery_soc, 0.0, 1.0);
    state.temperature_c = std::clamp(state.temperature_c, -60.0, 120.0);
}

void FlightDynamicsModel::step(VehicleState& state, const VehicleParameters& params, const EnvironmentState& env,
    double motor_thrust_z_n, double dt)
{
    if (dt <= 0.0)
        return;

    const Vec3 grav = env_.gravity_force(params, env);
    const Vec3 drag = env_.drag_force(params, env, state);
    const Vec3 thrust{0.0, 0.0, motor_thrust_z_n};
    const Vec3 f_total = grav + drag + thrust;

    last_.gravity_force = grav;
    last_.drag_force = drag;
    last_.net_vertical_force_n = f_total.z;

    const double inv_m = 1.0 / std::max(params.mass_kg, 1e-9);
    state.acceleration = f_total * inv_m;

    state.velocity += state.acceleration * dt;
    state.position += state.velocity * dt;

    clamp_altitude_and_vertical_velocity(state);

    const double soc0 = state.battery_soc;
    const double temp0 = state.temperature_c;
    apply_battery_and_thermal(state, params, motor_thrust_z_n, dt);
    last_.delta_battery_soc = state.battery_soc - soc0;
    last_.delta_temperature_c = state.temperature_c - temp0;

    sanitize_kinematics(state);
    clamp_soc_and_temperature(state);
}

} // namespace aerosim
