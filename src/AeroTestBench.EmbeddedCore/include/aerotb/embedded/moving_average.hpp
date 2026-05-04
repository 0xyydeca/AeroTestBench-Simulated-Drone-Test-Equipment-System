#pragma once

#include <algorithm>
#include <cmath>
#include <cstddef>
#include <deque>
#include <optional>

namespace aerotb::embedded {

/// Outlier clamp + moving average for scalar telemetry (e.g. °C).
class MovingAverageTemperatureFilter {
public:
    explicit MovingAverageTemperatureFilter(std::size_t window = 5, double outlier_delta_c = 18.0)
        : cap_(std::max<std::size_t>(1, window))
        , outlier_delta_c_(outlier_delta_c)
    {
    }

    double update(double raw_celsius)
    {
        if (last_accepted_)
            raw_celsius = std::clamp(raw_celsius, *last_accepted_ - outlier_delta_c_, *last_accepted_ + outlier_delta_c_);
        last_accepted_ = raw_celsius;
        buf_.push_back(raw_celsius);
        while (buf_.size() > cap_)
            buf_.pop_front();

        double sum = 0;
        for (double v : buf_)
            sum += v;
        last_filtered_ = sum / static_cast<double>(buf_.size());
        return *last_filtered_;
    }

    bool try_register_sustained_overheat(double threshold_c, int required_consecutive_ticks)
    {
        if (!last_filtered_) {
            consecutive_ = 0;
            return false;
        }
        if (*last_filtered_ > threshold_c) {
            ++consecutive_;
            return consecutive_ >= required_consecutive_ticks;
        }
        consecutive_ = 0;
        return false;
    }

    void reset()
    {
        buf_.clear();
        last_accepted_.reset();
        last_filtered_.reset();
        consecutive_ = 0;
    }

private:
    std::size_t cap_;
    double outlier_delta_c_;
    std::deque<double> buf_;
    std::optional<double> last_accepted_;
    std::optional<double> last_filtered_;
    int consecutive_{0};
};

} // namespace aerotb::embedded
