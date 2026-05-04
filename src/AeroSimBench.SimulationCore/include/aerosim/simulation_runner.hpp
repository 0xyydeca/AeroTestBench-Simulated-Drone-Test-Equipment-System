#pragma once

#include "altitude_hold_controller.hpp"
#include "environment_state.hpp"
#include "flight_dynamics_model.hpp"
#include "low_pass_filter.hpp"
#include "motor_model.hpp"
#include "moving_average_filter.hpp"
#include "sensor_model.hpp"
#include "simulation_result.hpp"
#include "vehicle_parameters.hpp"
#include "vehicle_state.hpp"

#include <cstddef>
#include <random>

namespace aerosim {

/**
 * Owns the **fixed time-step** loop: sensors → **AltitudeHoldController** (PID → thrust) →
 * dynamics → logging. Civilian altitude-hold only.
 *
 * **Altimeter** feedback is **low-pass** filtered; noisy scalar **speed** is **moving-average**
 * filtered for logging (PID does not use speed in this demo).
 */
class SimulationRunner {
public:
    SimulationRunner();

    /** Fixed integrator step [s] — must be > 0. */
    void set_time_step(double dt_s);
    double time_step() const { return dt_s_; }

    void set_altitude_setpoint_m(double z_sp) { altitude_setpoint_m_ = z_sp; }

    VehicleParameters& parameters() { return params_; }
    EnvironmentState& environment() { return env_; }
    AltitudeHoldController& altitude_hold() { return altitude_hold_; }
    SensorModel::NoiseSigmas& noise_sigmas() { return noise_sigmas_; }

    /** First-order low-pass **α** on noisy altimeter (0 < α ≤ 1). */
    void set_altimeter_low_pass_alpha(double alpha);
    /** Moving-average window length for noisy **‖v‖** (≥ 1). */
    void set_speed_moving_average_window(std::size_t window);

    LowPassFilter& altimeter_low_pass() { return alt_lp_; }
    MovingAverageFilter& speed_moving_average() { return speed_ma_; }

    /** RNG seed for repeatable sensor noise across runs. */
    void set_random_seed(std::uint32_t seed);

    /**
     * @param early_stop_min_soc if **>= 0**, stop after logging a step where **battery_soc <=** this
     *        threshold (endurance / depletion studies). If **< 0**, always run **num_steps** steps.
     */
    void run(std::size_t num_steps, VehicleState& state, SimulationResult& out, double start_time_s = 0.0,
        double early_stop_min_soc = -1.0);

private:
    double dt_s_{0.01};
    double altitude_setpoint_m_{5.0};

    VehicleParameters params_{};
    EnvironmentState env_{};
    MotorModel motor_{};
    FlightDynamicsModel dynamics_{};
    AltitudeHoldController altitude_hold_{};
    SensorModel sensors_{};
    SensorModel::NoiseSigmas noise_sigmas_{};

    LowPassFilter alt_lp_{0.25};
    MovingAverageFilter speed_ma_{8};

    std::mt19937 rng_{42};
};

} // namespace aerosim
