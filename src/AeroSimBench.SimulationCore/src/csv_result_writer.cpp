#include <aerosim/csv_result_writer.hpp>

#include <fstream>
#include <iomanip>

namespace aerosim {

bool CsvResultWriter::write_csv(const std::string& path, const SimulationResult& result)
{
    std::ofstream out(path, std::ios::out | std::ios::trunc);
    if (!out)
        return false;

    out << std::fixed << std::setprecision(9);
    out << "time_s,"
           "truth_pos_x_m,truth_pos_y_m,truth_pos_z_m,"
           "truth_vel_x_ms,truth_vel_y_ms,truth_vel_z_ms,"
           "truth_acc_x_ms2,truth_acc_y_ms2,truth_acc_z_ms2,"
           "truth_battery_soc,truth_temp_c,truth_motor_rpm,truth_control_err_alt_m,"
           "noisy_altimeter_m,filtered_altimeter_m,"
           "noisy_gps_x_m,noisy_gps_y_m,noisy_gps_z_m,"
           "noisy_acc_x_ms2,noisy_acc_y_ms2,noisy_acc_z_ms2,"
           "noisy_gyro_x_rads,noisy_gyro_y_rads,noisy_gyro_z_rads,"
           "noisy_vz_ms,noisy_speed_ms,filtered_speed_ms,"
           "noisy_batt_soc,noisy_temp_c,noisy_motor_rpm,"
           "throttle_normalized,thrust_command_n\n";

    for (const auto& s : result.samples())
    {
        const auto& tr = s.truth;
        const auto& nz = s.sensors;
        out << s.time_s << ','
            << tr.position.x << ',' << tr.position.y << ',' << tr.position.z << ','
            << tr.velocity.x << ',' << tr.velocity.y << ',' << tr.velocity.z << ','
            << tr.acceleration.x << ',' << tr.acceleration.y << ',' << tr.acceleration.z << ','
            << tr.battery_soc << ',' << tr.temperature_c << ',' << tr.motor_rpm << ','
            << tr.control_error_altitude_m << ','
            << nz.altimeter_m << ',' << s.filtered_altimeter_m << ','
            << nz.gps_position_m.x << ',' << nz.gps_position_m.y << ',' << nz.gps_position_m.z << ','
            << nz.accelerometer_m_s2.x << ',' << nz.accelerometer_m_s2.y << ',' << nz.accelerometer_m_s2.z << ','
            << nz.gyroscope_rad_s.x << ',' << nz.gyroscope_rad_s.y << ',' << nz.gyroscope_rad_s.z << ','
            << nz.vertical_speed_ms << ',' << nz.speed_ms << ',' << s.filtered_speed_ms << ','
            << nz.battery_soc << ',' << nz.temperature_c << ',' << nz.motor_rpm << ','
            << s.throttle << ',' << s.thrust_command_n << '\n';
    }

    return static_cast<bool>(out);
}

} // namespace aerosim
