#include <aerosim/sensor_model.hpp>

namespace aerosim {

double SensorModel::gaussian(std::mt19937& rng, double mean, double sigma)
{
    std::normal_distribution<double> dist(mean, sigma);
    return dist(rng);
}

SensorModel::NoisySensors SensorModel::observe(
    const VehicleState& truth, const NoiseSigmas& sigmas, std::mt19937& rng) const
{
    NoisySensors s;
    s.altimeter_m = truth.position.z + gaussian(rng, 0.0, sigmas.altimeter_m);

    s.gps_position_m = {
        truth.position.x + gaussian(rng, 0.0, sigmas.gps_horizontal_m),
        truth.position.y + gaussian(rng, 0.0, sigmas.gps_horizontal_m),
        truth.position.z + gaussian(rng, 0.0, sigmas.gps_vertical_m),
    };

    s.accelerometer_m_s2 = {
        truth.acceleration.x + gaussian(rng, 0.0, sigmas.accelerometer_m_s2),
        truth.acceleration.y + gaussian(rng, 0.0, sigmas.accelerometer_m_s2),
        truth.acceleration.z + gaussian(rng, 0.0, sigmas.accelerometer_m_s2),
    };

    const Vec3 true_gyro{0.0, 0.0, 0.0};
    s.gyroscope_rad_s = {
        true_gyro.x + gaussian(rng, 0.0, sigmas.gyroscope_rad_s),
        true_gyro.y + gaussian(rng, 0.0, sigmas.gyroscope_rad_s),
        true_gyro.z + gaussian(rng, 0.0, sigmas.gyroscope_rad_s),
    };

    s.temperature_c = truth.temperature_c + gaussian(rng, 0.0, sigmas.temperature_c);
    s.vertical_speed_ms = truth.velocity.z + gaussian(rng, 0.0, sigmas.vertical_speed_ms);

    const double vnorm = truth.velocity.length();
    s.speed_ms = vnorm + gaussian(rng, 0.0, sigmas.speed_ms);

    s.battery_soc = truth.battery_soc + gaussian(rng, 0.0, sigmas.battery_soc);
    s.motor_rpm = truth.motor_rpm + gaussian(rng, 0.0, sigmas.motor_rpm);
    return s;
}

} // namespace aerosim
