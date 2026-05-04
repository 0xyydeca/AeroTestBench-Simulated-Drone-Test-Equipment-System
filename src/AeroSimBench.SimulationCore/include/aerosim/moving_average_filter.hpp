#pragma once

#include <cstddef>
#include <vector>

namespace aerosim {

/**
 * Simple causal **moving average** over the last **N** samples (equal weights).
 * First **N−1** outputs average over the samples collected so far (growing window).
 */
class MovingAverageFilter {
public:
    explicit MovingAverageFilter(std::size_t window);

    void reset();
    std::size_t window() const { return window_; }

    /** Push **x**; returns current average of the active window. */
    double push(double x);

private:
    std::size_t window_;
    std::vector<double> buf_;
    std::size_t idx_{0};
    std::size_t count_{0};
    double sum_{0};
};

} // namespace aerosim
