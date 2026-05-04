#include <aerosim/moving_average_filter.hpp>

#include <algorithm>

namespace aerosim {

MovingAverageFilter::MovingAverageFilter(std::size_t window)
    : window_(std::max<std::size_t>(1, window))
    , buf_(window_, 0.0)
{
}

void MovingAverageFilter::reset()
{
    idx_ = 0;
    count_ = 0;
    sum_ = 0.0;
    std::fill(buf_.begin(), buf_.end(), 0.0);
}

double MovingAverageFilter::push(double x)
{
    if (count_ < window_)
    {
        sum_ += x;
        buf_[count_] = x;
        ++count_;
        return sum_ / static_cast<double>(count_);
    }

    sum_ -= buf_[idx_];
    sum_ += x;
    buf_[idx_] = x;
    idx_ = (idx_ + 1) % window_;
    return sum_ / static_cast<double>(window_);
}

} // namespace aerosim
