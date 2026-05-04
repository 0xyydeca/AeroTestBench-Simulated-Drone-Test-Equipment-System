#include <aerosim/motor_model.hpp>

#include <algorithm>

namespace aerosim {

double MotorModel::thrust_newtons(double throttle_0_to_1, const VehicleParameters& params) const
{
    const double u = std::clamp(throttle_0_to_1, 0.0, 1.0);
    return u * params.max_thrust_n;
}

double MotorModel::rpm(double throttle_0_to_1, const VehicleParameters& params) const
{
    const double u = std::clamp(throttle_0_to_1, 0.0, 1.0);
    return u * params.max_motor_rpm;
}

} // namespace aerosim
