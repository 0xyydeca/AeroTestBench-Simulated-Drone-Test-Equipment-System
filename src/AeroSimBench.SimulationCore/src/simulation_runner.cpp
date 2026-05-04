#include <aerosim/simulation_runner.hpp>

namespace aerosim {

SimulationRunner::SimulationRunner()
{
    altitude_hold_.pid().set_gains(0.65, 0.15, 0.35);
    altitude_hold_.pid().set_output_limits(0.0, 1.0);
}

void SimulationRunner::set_time_step(double dt_s) { dt_s_ = dt_s; }

void SimulationRunner::set_random_seed(std::uint32_t seed) { rng_.seed(seed); }

void SimulationRunner::set_altimeter_low_pass_alpha(double alpha) { alt_lp_.set_alpha(alpha); }

void SimulationRunner::set_speed_moving_average_window(std::size_t window)
{
    speed_ma_ = MovingAverageFilter(window);
}

void SimulationRunner::run(
    std::size_t num_steps, VehicleState& state, SimulationResult& out, double start_time_s, double early_stop_min_soc)
{
    altitude_hold_.reset();
    alt_lp_.reset();
    speed_ma_.reset();
    out.clear();
    double t = start_time_s;

    altitude_hold_.set_thrust_limits_from_vehicle(params_);
    altitude_hold_.set_altitude_setpoint_m(altitude_setpoint_m_);

    for (std::size_t i = 0; i < num_steps; ++i)
    {
        const auto raw = sensors_.observe(state, noise_sigmas_, rng_);

        const double alt_f = alt_lp_.update(raw.altimeter_m);
        const double spd_f = speed_ma_.push(raw.speed_ms);

        const double thrust_z = altitude_hold_.thrust_command_newtons(alt_f, dt_s_);
        const double u_norm = (params_.max_thrust_n > 1e-9) ? thrust_z / params_.max_thrust_n : 0.0;
        state.motor_rpm = motor_.rpm(u_norm, params_);

        dynamics_.step(state, params_, env_, thrust_z, dt_s_);

        state.control_error_altitude_m = altitude_setpoint_m_ - state.position.z;

        SimulationSample row;
        row.time_s = t;
        row.truth = state;
        row.sensors = raw;
        row.filtered_altimeter_m = alt_f;
        row.filtered_speed_ms = spd_f;
        row.throttle = u_norm;
        row.thrust_command_n = thrust_z;
        out.append(row);

        t += dt_s_;

        if (early_stop_min_soc >= 0.0 && state.battery_soc <= early_stop_min_soc)
            break;
    }
}

} // namespace aerosim
