#pragma once

#include "sensor_model.hpp"
#include "vehicle_state.hpp"

#include <vector>

namespace aerosim {

/**
 * One row of the time series produced by `SimulationRunner` for analysis and CSV export.
 *
 * We keep **truth** and **sensors** side-by-side so students can plot error vs time easily.
 * **Filtered** fields are the signals passed to altitude PID (altimeter) and logged smoothed
 * speed (moving average of noisy **‖v‖**).
 */
struct SimulationSample {
    double time_s{0};
    VehicleState truth{};
    SensorModel::NoisySensors sensors{};
    /// Low-pass of noisy altimeter — **feedback** used by `AltitudeHoldController`.
    double filtered_altimeter_m{0};
    /// Moving average of noisy scalar speed **‖v‖**.
    double filtered_speed_ms{0};
    /// Normalized command **u = thrust / max_thrust** (handy for plots; same as inner PID output before N scaling).
    double throttle{0};
    /// Vertical thrust from `AltitudeHoldController` this step [N].
    double thrust_command_n{0};
};

/**
 * In-memory container for an entire run (fixed `dt`, uniform sampling on the time axis).
 */
class SimulationResult {
public:
    void clear();
    void append(const SimulationSample& row);

    const std::vector<SimulationSample>& samples() const { return samples_; }
    std::vector<SimulationSample>& samples() { return samples_; }

private:
    std::vector<SimulationSample> samples_;
};

} // namespace aerosim
