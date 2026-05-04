#include <aerosim/low_pass_filter.hpp>

#include <algorithm>
#include <cmath>

namespace aerosim {

LowPassFilter::LowPassFilter(double alpha)
{
    set_alpha(alpha);
}

void LowPassFilter::set_alpha(double alpha)
{
    if (!(alpha > 0.0) || std::isnan(alpha))
        alpha_ = 0.2;
    else
        alpha_ = std::min(1.0, std::max(1e-9, alpha));
}

void LowPassFilter::reset()
{
    have_y_ = false;
    y_ = 0.0;
}

double LowPassFilter::update(double x)
{
    if (!have_y_)
    {
        y_ = x;
        have_y_ = true;
        return y_;
    }
    y_ = alpha_ * x + (1.0 - alpha_) * y_;
    return y_;
}

} // namespace aerosim
