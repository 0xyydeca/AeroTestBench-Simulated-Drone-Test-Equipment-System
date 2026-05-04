/**
 * Unit tests: `SensorModel` Gaussian channels, `MovingAverageFilter`, `LowPassFilter`.
 */
#include <aerosim/low_pass_filter.hpp>
#include <aerosim/moving_average_filter.hpp>
#include <aerosim/sensor_model.hpp>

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

} // namespace

int main()
{
    // --- 1) Sensor readings scatter around truth (altimeter, GPS z, temperature) ---
    {
        std::mt19937 rng(2026);
        aerosim::SensorModel sm;
        aerosim::SensorModel::NoiseSigmas sig;
        sig.altimeter_m = 0.4;
        sig.gps_vertical_m = 0.25;
        sig.temperature_c = 0.5;
        sig.gps_horizontal_m = 0.0;
        sig.accelerometer_m_s2 = 0.0;
        sig.gyroscope_rad_s = 0.0;
        sig.vertical_speed_ms = 0.0;
        sig.speed_ms = 0.0;
        sig.battery_soc = 0.0;
        sig.motor_rpm = 0.0;

        aerosim::VehicleState truth;
        truth.position = {1.0, -2.0, 12.5};
        truth.velocity = {0, 0, 0};
        truth.acceleration = {0, 0, 0};
        truth.temperature_c = 31.0;

        constexpr int N = 3000;
        double sum_alt = 0, sumsq_alt = 0;
        double sum_gpsz = 0, sumsq_gpsz = 0;
        double sum_temp = 0, sumsq_temp = 0;

        for (int i = 0; i < N; ++i)
        {
            const auto y = sm.observe(truth, sig, rng);
            sum_alt += y.altimeter_m;
            sumsq_alt += y.altimeter_m * y.altimeter_m;
            sum_gpsz += y.gps_position_m.z;
            sumsq_gpsz += y.gps_position_m.z * y.gps_position_m.z;
            sum_temp += y.temperature_c;
            sumsq_temp += y.temperature_c * y.temperature_c;
        }

        const auto mean_var = [](double sum, double sumsq, int n) {
            const double m = sum / static_cast<double>(n);
            const double v = sumsq / static_cast<double>(n) - m * m;
            return std::pair<double, double>(m, v);
        };

        const auto [m_alt, v_alt] = mean_var(sum_alt, sumsq_alt, N);
        const auto [m_gz, v_gz] = mean_var(sum_gpsz, sumsq_gpsz, N);
        const auto [m_tp, v_tp] = mean_var(sum_temp, sumsq_temp, N);

        require(std::abs(m_alt - truth.position.z) < 0.03, "altimeter mean should track truth altitude");
        require(std::abs(m_gz - truth.position.z) < 0.03, "GPS z mean should track truth altitude");
        require(std::abs(m_tp - truth.temperature_c) < 0.04, "temperature mean should track truth");

        require(v_alt > 0.08, "altimeter readings should vary (variance)");
        require(v_gz > 0.03, "GPS z readings should vary");
        require(v_tp > 0.1, "temperature readings should vary");
    }

    // --- 2) Moving average reduces noise variance around a constant ---
    {
        std::mt19937 rng(99);
        std::normal_distribution<double> dist(5.0, 1.0);
        aerosim::MovingAverageFilter ma(24);
        constexpr int burn = 500;
        constexpr int M = 4000;
        double sum_raw = 0, sumsq_raw = 0;
        double sum_f = 0, sumsq_f = 0;
        for (int i = 0; i < burn + M; ++i)
        {
            const double x = dist(rng);
            const double y = ma.push(x);
            if (i < burn)
                continue;
            sum_raw += x;
            sumsq_raw += x * x;
            sum_f += y;
            sumsq_f += y * y;
        }
        const double m_raw = sum_raw / M;
        const double v_raw = sumsq_raw / M - m_raw * m_raw;
        const double m_f = sum_f / M;
        const double v_f = sumsq_f / M - m_f * m_f;
        require(v_f < v_raw * 0.55, "moving average should reduce noise variance");
        require(std::abs(m_f - 5.0) < 0.08, "moving average mean should stay near signal mean");
    }

    // --- 3) Low-pass smooths a sudden step (no instant full-scale jump) ---
    {
        aerosim::LowPassFilter lp(0.12);
        lp.reset();
        for (int i = 0; i < 80; ++i)
            lp.update(0.0);
        const double y_step1 = lp.update(1.0);
        require(y_step1 < 0.45, "low-pass should not jump to 1 on first step after plateau");
        double y = y_step1;
        for (int i = 0; i < 400; ++i)
            y = lp.update(1.0);
        require(std::abs(y - 1.0) < 0.02, "low-pass should settle near sustained input");
    }

    std::cout << "OK aerosim_sensor_filter_tests\n";
    return 0;
}
