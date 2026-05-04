/**
 * Tests for PidController + AltitudeHoldController (civilian altitude hold).
 */
#include <aerosim/altitude_hold_controller.hpp>
#include <aerosim/environment_state.hpp>
#include <aerosim/flight_dynamics_model.hpp>
#include <aerosim/sensor_model.hpp>
#include <aerosim/vehicle_parameters.hpp>
#include <aerosim/vehicle_state.hpp>

#include <cmath>
#include <cstdlib>
#include <iostream>
#include <random>

namespace {

void require(bool ok, const char* msg)
{
    if (!ok)
    {
        std::cerr << "FAIL: " << msg << '\n';
        std::exit(1);
    }
}

aerosim::VehicleParameters make_params()
{
    aerosim::VehicleParameters p;
    p.mass_kg = 1.0;
    p.drag_cd = 0.5;
    p.frontal_area_m2 = 0.04;
    p.air_density_kg_m3 = 1.225;
    p.max_thrust_n = 25.0;
    p.battery_energy_joules = 200'000.0;
    p.peak_electrical_power_w = 400.0;
    p.ambient_temperature_c = 20.0;
    p.thermal_gain_c_per_w = 0.0005;
    p.max_motor_rpm = 7000.0;
    return p;
}

} // namespace

int main()
{
    using namespace aerosim;

    const double dt = 0.01;

    // --- 1) Below target → thrust command increases when further below ---
    {
        AltitudeHoldController low;
        low.pid().set_gains(0.08, 0.0, 0.0);
        low.pid().set_output_limits(0.0, 1.0);
        low.set_thrust_limits_newtons(0.0, 25.0);
        low.set_altitude_setpoint_m(10.0);
        low.reset();
        const double t_far = low.thrust_command_newtons(3.0, dt);

        AltitudeHoldController high;
        high.pid().set_gains(0.08, 0.0, 0.0);
        high.pid().set_output_limits(0.0, 1.0);
        high.set_thrust_limits_newtons(0.0, 25.0);
        high.set_altitude_setpoint_m(10.0);
        high.reset();
        const double t_near = high.thrust_command_newtons(8.0, dt);

        require(t_far > t_near, "below target: more deficit → higher thrust command");
    }

    // --- 2) Above target → thrust lower than when slightly below (P output floors at 0 for large negative error) ---
    {
        AltitudeHoldController below;
        below.pid().set_gains(0.08, 0.0, 0.0);
        below.pid().set_output_limits(0.0, 1.0);
        below.set_thrust_limits_newtons(0.0, 25.0);
        below.set_altitude_setpoint_m(10.0);
        below.reset();
        const double t_below = below.thrust_command_newtons(9.0, dt); // error +1 → positive u

        AltitudeHoldController above;
        above.pid().set_gains(0.08, 0.0, 0.0);
        above.pid().set_output_limits(0.0, 1.0);
        above.set_thrust_limits_newtons(0.0, 25.0);
        above.set_altitude_setpoint_m(10.0);
        above.reset();
        const double t_above = above.thrust_command_newtons(10.5, dt); // error -0.5 → u floored to 0

        require(t_below > t_above, "above setpoint should not command more thrust than when slightly below");
    }

    // --- 3) Closed loop: altitude error magnitude decreases over time (zero sensor noise) ---
    {
        const auto params = make_params();
        EnvironmentState env;
        FlightDynamicsModel dyn;
        AltitudeHoldController ah;
        ah.pid().set_gains(0.55, 0.12, 0.28);
        ah.pid().set_output_limits(0.0, 1.0);
        ah.set_thrust_limits_from_vehicle(params);
        ah.set_altitude_setpoint_m(6.0);
        ah.reset();

        SensorModel sm;
        SensorModel::NoiseSigmas nz{}; // zero noise
        std::mt19937 rng{1};

        VehicleState s;
        s.position.z = 0.0;
        s.velocity = {};
        s.battery_soc = 1.0;
        s.temperature_c = 22.0;

        const double sp = 6.0;
        double sum_early = 0;
        double sum_late = 0;
        const int n = 4000;
        for (int i = 0; i < n; ++i)
        {
            const auto noisy = sm.observe(s, nz, rng);
            const double thrust = ah.thrust_command_newtons(noisy.altimeter_m, dt);
            dyn.step(s, params, env, thrust, dt);
            const double err = std::abs(sp - s.position.z);
            if (i < 200)
                sum_early += err;
            if (i >= n - 200)
                sum_late += err;
        }
        require(sum_late / 200.0 < sum_early / 200.0, "mean |error| should shrink from early to late window");
    }

    // --- 4) Output clamped to safe min/max thrust ---
    {
        AltitudeHoldController ah;
        ah.pid().set_gains(1.0e6, 0.0, 0.0);
        ah.pid().set_output_limits(0.0, 1.0);
        ah.set_thrust_limits_newtons(2.0, 18.0);
        ah.set_altitude_setpoint_m(1.0e6);
        ah.reset();
        const double t = ah.thrust_command_newtons(0.0, dt);
        require(t <= 18.0 + 1e-9 && t >= 2.0 - 1e-9, "thrust must respect min/max clamp");
    }

    std::cout << "OK aerosim_altitude_hold_tests\n";
    return 0;
}
