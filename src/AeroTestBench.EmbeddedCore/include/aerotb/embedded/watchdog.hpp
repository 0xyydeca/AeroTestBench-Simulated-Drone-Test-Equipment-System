#pragma once

#include <chrono>
#include <optional>

namespace aerotb::embedded {

/// Monitors wall-clock silence between completed control-loop iterations.
class ControlLoopWatchdog {
public:
    explicit ControlLoopWatchdog(std::chrono::milliseconds max_silence = std::chrono::milliseconds{100})
        : max_silence_(max_silence)
    {
    }

    template <typename Clock = std::chrono::steady_clock>
    bool evaluate_at_iteration_start(typename Clock::time_point now) const
    {
        if (!last_complete_)
            return false;
        return (now - *last_complete_) > max_silence_;
    }

    template <typename Clock = std::chrono::steady_clock>
    void mark_iteration_complete(typename Clock::time_point now)
    {
        last_complete_ = now;
    }

    void reset() { last_complete_.reset(); }

private:
    std::chrono::milliseconds max_silence_;
    std::optional<std::chrono::steady_clock::time_point> last_complete_;
};

} // namespace aerotb::embedded
