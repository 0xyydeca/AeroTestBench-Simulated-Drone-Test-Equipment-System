#include <aerosim/pid_controller.hpp>

#include <algorithm>

namespace aerosim {

void PidController::set_gains(double kp, double ki, double kd)
{
    kp_ = kp;
    ki_ = ki;
    kd_ = kd;
}

void PidController::set_output_limits(double min_out, double max_out)
{
    out_min_ = min_out;
    out_max_ = max_out;
}

void PidController::reset()
{
    integral_ = 0;
    prev_error_ = 0;
    has_prev_ = false;
}

double PidController::update(double current_value, double dt)
{
    if (dt <= 0.0)
        return std::clamp(0.0, out_min_, out_max_);

    const double error = setpoint_ - current_value;
    integral_ += error * dt;

    double derivative = 0;
    if (has_prev_)
        derivative = (error - prev_error_) / dt;
    prev_error_ = error;
    has_prev_ = true;

    // Beginner core: output saturation only. Production controllers add anti-windup.
    return std::clamp(kp_ * error + ki_ * integral_ + kd_ * derivative, out_min_, out_max_);
}

} // namespace aerosim
