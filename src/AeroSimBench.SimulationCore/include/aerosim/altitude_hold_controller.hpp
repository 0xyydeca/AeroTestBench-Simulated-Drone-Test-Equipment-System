#pragma once

#include "pid_controller.hpp"
#include "vehicle_parameters.hpp"

namespace aerosim {

/**
 * **Altitude hold** using an inner `PidController` whose output is a **normalized command** in
 * **[0, 1]**, mapped linearly to **[min_thrust_n, max_thrust_n]** (Newton thrust along +Z).
 *
 * This separates **control law** (PID on altitude error) from **actuator** (how many Newtons
 * the propulsion stack can produce). Civilian / educational use only.
 */
class AltitudeHoldController {
public:
    /** Direct access for tuning `kp`, `ki`, `kd`, setpoint, output limits on the inner PID. */
    PidController& pid() { return pid_; }
    const PidController& pid() const { return pid_; }

    void set_altitude_setpoint_m(double z_m) { pid_.set_setpoint(z_m); }
    [[nodiscard]] double altitude_setpoint_m() const { return pid_.setpoint(); }

    /** Defaults: min = 0, max = `params.max_thrust_n`. */
    void set_thrust_limits_from_vehicle(const VehicleParameters& params);

    void set_thrust_limits_newtons(double min_thrust_n, double max_thrust_n);

    /**
     * @param measured_altitude_m feedback altitude (often noisy) [m]
     * @param dt fixed step [s]
     * @return commanded vertical thrust [N], clamped to [min_thrust_n, max_thrust_n]
     */
    double thrust_command_newtons(double measured_altitude_m, double dt);

    void reset() { pid_.reset(); }

private:
    PidController pid_{};
    double min_thrust_n_{0.0};
    double max_thrust_n_{20.0};
};

} // namespace aerosim
