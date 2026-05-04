#pragma once

#include <aerotb/embedded/device_state.hpp>
#include <aerotb/embedded/moving_average.hpp>

namespace aerotb::embedded::safety {

/// If sustained thermal policy trips while flying, request SAFE_MODE at the FSM.
inline void apply_thermal_policy(DeviceStateMachine& fsm, MovingAverageTemperatureFilter& filt, double threshold_c,
    int consecutive_ticks)
{
    if (fsm.state() != DeviceState::Flight)
        return;
    if (filt.try_register_sustained_overheat(threshold_c, consecutive_ticks))
        fsm.force_safe_mode_thermal();
}

} // namespace aerotb::embedded::safety
