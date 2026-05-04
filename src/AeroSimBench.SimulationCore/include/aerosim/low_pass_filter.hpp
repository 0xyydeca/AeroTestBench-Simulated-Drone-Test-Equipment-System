#pragma once

namespace aerosim {

/**
 * First-order **exponential low-pass**: \f$y_k = \alpha x_k + (1-\alpha) y_{k-1}\f$.
 *
 * **α** in **(0, 1]** — larger **α** tracks inputs faster; smaller **α** smooths more.
 * The first `update` after `reset()` sets **y = x** (no fade-up from zero).
 */
class LowPassFilter {
public:
    explicit LowPassFilter(double alpha);

    void set_alpha(double alpha);
    double alpha() const { return alpha_; }

    void reset();
    double update(double x);

private:
    double alpha_{0.2};
    double y_{0};
    bool have_y_{false};
};

} // namespace aerosim
