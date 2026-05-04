/**
 * Minimal CLI demo: altitude-hold on a toy multicopter model, CSV export for plotting.
 * Civilian / educational use only.
 */
#include <aerosim/csv_result_writer.hpp>
#include <aerosim/simulation_runner.hpp>

#include <iostream>

int main(int argc, char** argv)
{
    const char* out_path = "aerosimbench_demo.csv";
    if (argc >= 2)
        out_path = argv[1];

    aerosim::SimulationRunner runner;
    runner.set_time_step(0.01); // 100 Hz fixed step
    runner.set_altitude_setpoint_m(8.0);
    runner.set_random_seed(12345);

    // Light breeze (+X); purely illustrative weather disturbance.
    runner.environment().wind_velocity_ms = {1.2, 0.0, 0.0};

    aerosim::VehicleState state;
    state.position.z = 0.0;
    state.velocity = {};
    state.battery_soc = 1.0;
    state.temperature_c = 22.0;

    aerosim::SimulationResult result;
    runner.run(3000, state, result, 0.0); // 30 s wall clock at 100 Hz

    if (!aerosim::CsvResultWriter::write_csv(out_path, result))
    {
        std::cerr << "Failed to write CSV: " << out_path << '\n';
        return 1;
    }

    std::cout << "Wrote " << result.samples().size() << " samples to " << out_path << '\n';
    return 0;
}
