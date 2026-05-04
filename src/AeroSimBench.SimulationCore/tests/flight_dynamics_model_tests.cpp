/**
 * Unit-style checks for FlightDynamicsModel (assert + exit code).
 * Civilian / educational scope only.
 */
#include <aerosim/flight_dynamics_model.hpp>

#include <cmath>
#include <cstdlib>
#include <iostream>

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
    p.drag_cd = 0.6;
    p.frontal_area_m2 = 0.04;
    p.air_density_kg_m3 = 1.225;
    p.max_thrust_n = 30.0;
    p.battery_energy_joules = 100'000.0;
    p.peak_electrical_power_w = 500.0;
    p.ambient_temperature_c = 20.0;
    p.thermal_gain_c_per_w = 0.001;
    p.max_motor_rpm = 7000.0;
    return p;
}

} // namespace

int main()
{
    using namespace aerosim;

    const auto params = make_params();
    EnvironmentState env;
    env.wind_velocity_ms = {0, 0, 0};
    env.gravity_m_s2 = 9.81;
    FlightDynamicsModel dyn;
    const double dt = 0.005;

    // --- 1) Zero thrust: vehicle should descend (or at least not climb) from rest at altitude ---
    {
        VehicleState s;
        s.position.z = 12.0;
        s.velocity = {};
        s.battery_soc = 1.0;
        s.temperature_c = 22.0;
        const double z0 = s.position.z;
        double vz_while_airborne = 0.0;
        for (int i = 0; i < 400; ++i)
        {
            dyn.step(s, params, env, 0.0, dt);
            if (i == 40 && s.position.z > 0.5)
                vz_while_airborne = s.velocity.z;
        }
        require(s.position.z < z0 - 0.5, "zero thrust: should descend from altitude under gravity");
        require(
            vz_while_airborne < -0.02, "zero thrust: downward vertical speed while still above ground");
        require(s.position.z >= 0.0, "altitude clamp: z >= 0");
        require(s.battery_soc >= 0.0 && s.battery_soc <= 1.0, "SOC bounds");
    }

    // --- 2) Thrust greater than weight -> net upward acceleration / climb ---
    {
        VehicleState s;
        s.position.z = 0.0;
        s.velocity = {};
        s.battery_soc = 1.0;
        s.temperature_c = 22.0;
        const double weight = params.mass_kg * env.gravity_m_s2;
        const double thrust = weight * 1.35;
        dyn.step(s, params, env, thrust, dt);
        require(dyn.last_diagnostics().net_vertical_force_n > 0.0, "net vertical force should be positive");
        require(s.velocity.z > 0.01, "should gain upward velocity when thrust exceeds weight");
    }

    // --- 3) Drag magnitude increases with airspeed (horizontal), same thrust ---
    {
        VehicleState slow;
        slow.velocity = {2.0, 0.0, 0.0};
        slow.position.z = 5.0;
        slow.battery_soc = 1.0;
        slow.temperature_c = 22.0;
        dyn.step(slow, params, env, 0.0, dt);
        const double drag_slow = dyn.last_diagnostics().drag_force.length();

        VehicleState fast;
        fast.velocity = {35.0, 0.0, 0.0};
        fast.position.z = 5.0;
        fast.battery_soc = 1.0;
        fast.temperature_c = 22.0;
        dyn.step(fast, params, env, 0.0, dt);
        const double drag_fast = dyn.last_diagnostics().drag_force.length();

        require(drag_fast > drag_slow * 1.5, "drag should grow substantially with speed (quadratic law)");
    }

    // --- 4) Battery SOC decreases over time when thrusting ---
    {
        VehicleState s;
        s.position.z = 3.0;
        s.velocity = {};
        s.battery_soc = 1.0;
        s.temperature_c = 22.0;
        const double thrust = params.mass_kg * env.gravity_m_s2 * 1.05;
        const double soc0 = s.battery_soc;
        for (int i = 0; i < 500; ++i)
            dyn.step(s, params, env, thrust, dt);
        require(s.battery_soc < soc0, "battery should discharge under sustained thrust");
        require(s.battery_soc >= 0.0 && s.battery_soc <= 1.0, "SOC should remain in [0,1]");
    }

    // --- Finite velocity / temperature guards ---
    {
        VehicleState s;
        s.position.z = 1.0;
        s.velocity = {};
        s.battery_soc = 0.5;
        s.temperature_c = 22.0;
        for (int i = 0; i < 200; ++i)
            dyn.step(s, params, env, params.max_thrust_n * 0.4, dt);
        require(std::isfinite(s.velocity.x) && std::isfinite(s.velocity.y) && std::isfinite(s.velocity.z), "velocity finite");
        require(std::isfinite(s.temperature_c), "temperature finite");
        require(s.temperature_c >= -60.0 && s.temperature_c <= 120.0, "temperature clamp band");
    }

    std::cout << "OK aerosim_flight_dynamics_tests\n";
    return 0;
}
