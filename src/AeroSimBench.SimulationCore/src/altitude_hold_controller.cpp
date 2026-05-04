#include <aerosim/altitude_hold_controller.hpp>

#include <algorithm>

namespace aerosim {

void AltitudeHoldController::set_thrust_limits_from_vehicle(const VehicleParameters& params)
{
    min_thrust_n_ = 0.0;
    max_thrust_n_ = std::max(params.max_thrust_n, 1e-6);
}

void AltitudeHoldController::set_thrust_limits_newtons(double min_thrust_n, double max_thrust_n)
{
    min_thrust_n_ = min_thrust_n;
    max_thrust_n_ = std::max(max_thrust_n, min_thrust_n + 1e-9);
}

double AltitudeHoldController::thrust_command_newtons(double measured_altitude_m, double dt)
{
    const double u = pid_.update(measured_altitude_m, dt);
    return min_thrust_n_ + u * (max_thrust_n_ - min_thrust_n_);
}

} // namespace aerosim
