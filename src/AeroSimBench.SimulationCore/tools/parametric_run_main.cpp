/**
 * One-shot **parametric** simulation for **Monte Carlo** drivers (Python, shell).
 *
 * Reads numeric options from argv (`--key value`), runs `SimulationRunner` for a fixed number of
 * steps, then prints **one JSON object** on stdout (machine-readable). Human-readable errors go to
 * stderr. Intended for `analysis/run_monte_carlo.py`.
 *
 * Civilian / educational use only.
 */
#include <aerosim/simulation_runner.hpp>

#include <cmath>
#include <cstdlib>
#include <iomanip>
#include <iostream>
#include <map>
#include <sstream>
#include <string>

namespace {

[[noreturn]] void usage()
{
    std::cerr
        << "Usage: aerosim_parametric_run [options]\n"
        << "  Options (each requires a value):\n"
        << "    --run-id <int>            Monte Carlo index (echoed in JSON)\n"
        << "    --seed <uint32>           RNG seed for sensor noise\n"
        << "    --steps <int>             Number of fixed steps (default 3000)\n"
        << "    --dt <double>             Step period [s] (default 0.01)\n"
        << "    --setpoint-m <double>     Altitude setpoint [m] (default 8)\n"
        << "    --mass-kg <double>        Vehicle mass\n"
        << "    --drag-cd <double>        Drag coefficient Cd\n"
        << "    --battery-energy-j <double>  Battery energy bucket [J]\n"
        << "    --wind-speed-ms <double>  Wind +X component [m/s]\n"
        << "    --noise-scale <double>    Multiplies default sensor σ (0 = perfect sensors)\n"
        << "    --kp --ki --kd <double>   PID gains (inner normalized loop)\n"
        << "    --early-stop-soc <double>  If >= 0, stop when battery_soc <= this (after step);\n"
        << "                               `flight_duration_s` becomes **actual** elapsed time.\n"
        << "  Example:\n"
        << "    aerosim_parametric_run --run-id 0 --seed 1 --mass-kg 1.1 --noise-scale 0.5 \\\n"
        << "      --kp 0.6 --ki 0.12 --kd 0.3\n";
    std::exit(2);
}

std::map<std::string, std::string> parse_args(int argc, char** argv)
{
    std::map<std::string, std::string> m;
    for (int i = 1; i < argc; ++i)
    {
        std::string a = argv[i];
        if (a.size() < 3 || a[0] != '-' || a[1] != '-')
            usage();
        if (i + 1 >= argc)
            usage();
        const std::string key = a.substr(2);
        m[key] = argv[i + 1];
        ++i;
    }
    return m;
}

double parse_double(const std::map<std::string, std::string>& m, const char* key, double def)
{
    const auto it = m.find(key);
    if (it == m.end())
        return def;
    try
    {
        return std::stod(it->second);
    }
    catch (...)
    {
        std::cerr << "Invalid double for --" << key << '\n';
        std::exit(2);
    }
}

int parse_int(const std::map<std::string, std::string>& m, const char* key, int def)
{
    const auto it = m.find(key);
    if (it == m.end())
        return def;
    try
    {
        return std::stoi(it->second);
    }
    catch (...)
    {
        std::cerr << "Invalid int for --" << key << '\n';
        std::exit(2);
    }
}

std::uint32_t parse_u32(const std::map<std::string, std::string>& m, const char* key, std::uint32_t def)
{
    const auto it = m.find(key);
    if (it == m.end())
        return def;
    try
    {
        const unsigned long v = std::stoul(it->second);
        return static_cast<std::uint32_t>(v);
    }
    catch (...)
    {
        std::cerr << "Invalid uint32 for --" << key << '\n';
        std::exit(2);
    }
}

void apply_noise_scale(aerosim::SensorModel::NoiseSigmas& nz, double scale)
{
    // Keep in sync with defaults in `sensor_model.hpp` (multiplicative uncertainty study).
    nz.altimeter_m = 0.05 * scale;
    nz.gps_horizontal_m = 0.3 * scale;
    nz.gps_vertical_m = 0.15 * scale;
    nz.accelerometer_m_s2 = 0.05 * scale;
    nz.gyroscope_rad_s = 0.01 * scale;
    nz.temperature_c = 0.1 * scale;
    nz.vertical_speed_ms = 0.02 * scale;
    nz.speed_ms = 0.05 * scale;
    nz.battery_soc = 0.001 * scale;
    nz.motor_rpm = 5.0 * scale;
}

static bool finite3(double x, double y, double z)
{
    return std::isfinite(x) && std::isfinite(y) && std::isfinite(z);
}

} // namespace

int main(int argc, char** argv)
{
    if (argc < 2)
        usage();

    const auto args = parse_args(argc, argv);

    const int run_id = parse_int(args, "run-id", 0);
    const std::uint32_t seed = parse_u32(args, "seed", 42);
    const int steps = parse_int(args, "steps", 3000);
    if (steps <= 0)
    {
        std::cerr << "--steps must be positive\n";
        return 2;
    }

    const double dt = parse_double(args, "dt", 0.01);
    if (!(dt > 0.0))
    {
        std::cerr << "--dt must be positive\n";
        return 2;
    }

    const double setpoint_m = parse_double(args, "setpoint-m", 8.0);
    const double mass_kg = parse_double(args, "mass-kg", 1.2);
    const double drag_cd = parse_double(args, "drag-cd", 0.8);
    const double battery_energy_j = parse_double(args, "battery-energy-j", 50'000.0);
    const double wind_speed_ms = parse_double(args, "wind-speed-ms", 0.0);
    const double noise_scale = parse_double(args, "noise-scale", 1.0);
    if (noise_scale < 0.0)
    {
        std::cerr << "--noise-scale must be >= 0\n";
        return 2;
    }

    const double kp = parse_double(args, "kp", 0.65);
    const double ki = parse_double(args, "ki", 0.15);
    const double kd = parse_double(args, "kd", 0.35);
    const double early_stop_soc = parse_double(args, "early-stop-soc", -1.0);

    aerosim::SimulationRunner runner;
    runner.set_time_step(dt);
    runner.set_random_seed(seed);
    runner.set_altitude_setpoint_m(setpoint_m);

    runner.parameters().mass_kg = std::max(0.05, mass_kg);
    runner.parameters().drag_cd = std::max(0.01, drag_cd);
    runner.parameters().battery_energy_joules = std::max(100.0, battery_energy_j);

    runner.environment().wind_velocity_ms = {wind_speed_ms, 0.0, 0.0};

    apply_noise_scale(runner.noise_sigmas(), noise_scale);

    runner.altitude_hold().pid().set_gains(kp, ki, kd);
    runner.altitude_hold().pid().set_output_limits(0.0, 1.0);

    aerosim::VehicleState state;
    state.position.z = 0.0;
    state.velocity = {};
    state.battery_soc = 1.0;
    state.temperature_c = 22.0;

    aerosim::SimulationResult result;
    runner.run(static_cast<std::size_t>(steps), state, result, 0.0, early_stop_soc);

    const auto& samples = result.samples();
    if (samples.empty())
    {
        std::cerr << "No samples produced\n";
        return 3;
    }

    const std::size_t executed_steps = samples.size();
    const double flight_duration_s = static_cast<double>(executed_steps) * dt;
    const double final_altitude_error_m = samples.back().truth.control_error_altitude_m;
    const auto& last_pos = samples.back().truth.position;
    const double final_horizontal_position_error_m =
        std::sqrt(last_pos.x * last_pos.x + last_pos.y * last_pos.y);
    const bool early_stop_triggered =
        executed_steps < static_cast<std::size_t>(steps) && early_stop_soc >= 0.0;

    double min_battery_soc = 1.0;
    double max_temperature_c = -1e9;
    double sum_abs_control_error = 0.0;
    bool any_bad = false;

    for (const auto& row : samples)
    {
        const auto& t = row.truth;
        if (!finite3(t.position.x, t.position.y, t.position.z) || !finite3(t.velocity.x, t.velocity.y, t.velocity.z)
            || !finite3(t.acceleration.x, t.acceleration.y, t.acceleration.z))
            any_bad = true;

        min_battery_soc = std::min(min_battery_soc, t.battery_soc);
        max_temperature_c = std::max(max_temperature_c, t.temperature_c);
        sum_abs_control_error += std::abs(t.control_error_altitude_m);
    }

    const double avg_abs_control_error_m = sum_abs_control_error / static_cast<double>(samples.size());
    const double energy_used_soc_fraction = 1.0 - min_battery_soc;
    const bool mission_altitude_ok = std::abs(final_altitude_error_m) < 2.0;

    // Simple pass/fail for batch studies (documented in Python as well).
    const bool success = !any_bad && std::isfinite(final_altitude_error_m) && min_battery_soc > 0.02
        && max_temperature_c < 100.0 && std::isfinite(avg_abs_control_error_m);

    std::ostringstream json;
    json << std::setprecision(14) << std::fixed;
    json << '{';
    json << "\"run_id\":" << run_id << ',';
    json << "\"seed\":" << seed << ',';
    json << "\"success\":" << (success ? "true" : "false") << ',';
    json << "\"mission_altitude_ok\":" << (mission_altitude_ok ? "true" : "false") << ',';
    json << "\"flight_duration_s\":" << flight_duration_s << ',';
    json << "\"final_altitude_error_m\":" << final_altitude_error_m << ',';
    json << "\"final_horizontal_position_error_m\":" << final_horizontal_position_error_m << ',';
    json << "\"max_temperature_c\":" << max_temperature_c << ',';
    json << "\"min_battery_soc\":" << min_battery_soc << ',';
    json << "\"energy_used_soc_fraction\":" << energy_used_soc_fraction << ',';
    json << "\"avg_abs_control_error_m\":" << avg_abs_control_error_m << ',';
    json << "\"early_stop_triggered\":" << (early_stop_triggered ? "true" : "false") << ',';
    json << "\"mass_kg\":" << runner.parameters().mass_kg << ',';
    json << "\"wind_speed_ms\":" << wind_speed_ms << ',';
    json << "\"drag_cd\":" << runner.parameters().drag_cd << ',';
    json << "\"battery_energy_j\":" << runner.parameters().battery_energy_joules << ',';
    json << "\"noise_scale\":" << noise_scale << ',';
    json << "\"kp\":" << kp << ',';
    json << "\"ki\":" << ki << ',';
    json << "\"kd\":" << kd << ',';
    json << "\"setpoint_m\":" << setpoint_m;
    json << '}';

    std::cout << json.str() << '\n';
    return 0;
}
