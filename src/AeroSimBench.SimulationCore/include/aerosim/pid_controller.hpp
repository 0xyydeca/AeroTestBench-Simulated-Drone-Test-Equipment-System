#pragma once

namespace aerosim {

/**
 * Discrete-time **PID** for a **single-input single-output** loop.
 *
 * You choose what “current_value” means (here: **measured altitude** [m]). The controller tracks
 * a stored **setpoint** (your target). The output is a generic control effort in **[out_min, out_max]**
 * (often **[0, 1]** for a normalized motor command that another class maps to **Newtons**).
 *
 * **P** acts on present error, **I** on accumulated error, **D** on how fast error changes.
 * Gains must be tuned for your `dt` and plant scale — this class does not auto-tune.
 */
class PidController {
public:
    void set_gains(double kp, double ki, double kd);
    [[nodiscard]] double kp() const { return kp_; }
    [[nodiscard]] double ki() const { return ki_; }
    [[nodiscard]] double kd() const { return kd_; }

    /** Target for the loop (e.g. desired altitude [m]). */
    void set_setpoint(double setpoint) { setpoint_ = setpoint; }
    [[nodiscard]] double setpoint() const { return setpoint_; }

    /** Saturate the PID output (e.g. 0..1 before mapping to thrust). */
    void set_output_limits(double min_out, double max_out);

    /**
     * One control tick: `error = setpoint - current_value`, discrete PID, clamped output.
     * @return control effort in **[out_min, out_max]**
     */
    double update(double current_value, double dt);

    void reset();

private:
    double kp_{0};
    double ki_{0};
    double kd_{0};
    double setpoint_{0};
    double integral_{0};
    double prev_error_{0};
    bool has_prev_{false};
    double out_min_{0};
    double out_max_{1};
};

} // namespace aerosim
