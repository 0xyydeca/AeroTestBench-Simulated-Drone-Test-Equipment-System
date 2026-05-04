#pragma once

#include "vec3.hpp"
#include "vehicle_state.hpp"

#include <random>

namespace aerosim {

/**
 * Produces **noisy** measurements from **true** `VehicleState` for control / estimation exercises.
 *
 * Each channel uses **additive Gaussian** noise with configurable standard deviation (SI units).
 * Seeds are supplied from outside (`std::mt19937&`) so Monte Carlo runs stay reproducible.
 *
 * **Gyroscope** truth is **{0,0,0} rad/s** in this vertical-only point-mass model (no attitude
 * dynamics); noise still models a realistic IMU readout stream.
 */
class SensorModel {
public:
    struct NoiseSigmas {
        /// Barometric / fused altimeter [m].
        double altimeter_m{0.05};
        /// GPS horizontal **x** and **y** position noise [m] (same σ for both).
        double gps_horizontal_m{0.3};
        /// GPS vertical (e.g. dilution of precision on **z**) [m].
        double gps_vertical_m{0.15};
        /// Accelerometer each axis [m/s²].
        double accelerometer_m_s2{0.05};
        /// Gyroscope each axis [rad/s].
        double gyroscope_rad_s{0.01};
        /// Board / motor lumped temperature [°C].
        double temperature_c{0.1};
        /// Vertical speed (e.g. baro derivative) [m/s].
        double vertical_speed_ms{0.02};
        /// Scalar speed **‖v‖** (e.g. GNSS/INS fusion toy) [m/s].
        double speed_ms{0.05};
        /// Auxiliary: battery SOC [0..1] channel noise.
        double battery_soc{0.001};
        /// Auxiliary: motor RPM noise.
        double motor_rpm{5.0};
    };

    struct NoisySensors {
        double altimeter_m{0};
        Vec3 gps_position_m{};
        Vec3 accelerometer_m_s2{};
        Vec3 gyroscope_rad_s{};
        double temperature_c{0};
        double vertical_speed_ms{0};
        double speed_ms{0};
        double battery_soc{0};
        double motor_rpm{0};
    };

    NoisySensors observe(const VehicleState& truth, const NoiseSigmas& sigmas, std::mt19937& rng) const;

private:
    static double gaussian(std::mt19937& rng, double mean, double sigma);
};

} // namespace aerosim
