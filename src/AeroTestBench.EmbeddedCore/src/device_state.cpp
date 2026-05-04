#include <aerotb/embedded/device_state.hpp>

namespace aerotb::embedded {

DeviceState DeviceStateMachine::state() const
{
    std::lock_guard<std::mutex> lock(mu_);
    return state_;
}

void DeviceStateMachine::notify_control_loop_tick_completed()
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Booting) {
        state_ = DeviceState::Idle;
        last_reason_ = "boot_complete";
    }
}

bool DeviceStateMachine::try_start_arm(std::string& response)
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Booting || state_ == DeviceState::Idle) {
        state_ = DeviceState::Armed;
        last_reason_ = "START";
        response = "OK ARMED";
        return true;
    }
    if (state_ == DeviceState::Shutdown) {
        response = "ERROR STATE_SHUTDOWN_RECYCLE_WITH_RESET";
        return false;
    }
    response = "ERROR STATE_TRANSITION_DENIED";
    return false;
}

bool DeviceStateMachine::try_takeoff(std::string& response)
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Armed) {
        state_ = DeviceState::Flight;
        last_reason_ = "TAKEOFF";
        response = "OK FLIGHT";
        return true;
    }
    response = "ERROR STATE_TRANSITION_DENIED";
    return false;
}

bool DeviceStateMachine::try_land(std::string& response)
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Flight) {
        state_ = DeviceState::Armed;
        last_reason_ = "LAND";
        response = "OK ARMED";
        return true;
    }
    response = "ERROR STATE_TRANSITION_DENIED";
    return false;
}

bool DeviceStateMachine::try_shutdown(std::string& response)
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Shutdown) {
        response = "OK ALREADY_SHUTDOWN";
        return true;
    }
    state_ = DeviceState::Shutdown;
    last_reason_ = "STOP";
    response = "OK SHUTDOWN";
    return true;
}

bool DeviceStateMachine::try_clear_faults_return_idle(std::string& response)
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Fault || state_ == DeviceState::SafeMode || state_ == DeviceState::Shutdown) {
        state_ = DeviceState::Idle;
        last_reason_ = "CLEAR_FAULTS";
        response = "OK STATE_IDLE";
        return true;
    }
    response = "OK NO_STATE_CHANGE";
    return true;
}

void DeviceStateMachine::force_safe_mode_watchdog()
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Flight || state_ == DeviceState::Armed) {
        state_ = DeviceState::SafeMode;
        last_reason_ = "watchdog";
    }
}

void DeviceStateMachine::force_safe_mode_thermal()
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Flight) {
        state_ = DeviceState::SafeMode;
        last_reason_ = "thermal_ma";
    }
}

void DeviceStateMachine::on_low_battery_injected_while_airborne()
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Flight || state_ == DeviceState::Armed)
        state_ = DeviceState::SafeMode;
    last_reason_ = "inject_low_battery";
}

void DeviceStateMachine::on_motor_failure_injected()
{
    std::lock_guard<std::mutex> lock(mu_);
    if (state_ == DeviceState::Flight || state_ == DeviceState::Armed)
        state_ = DeviceState::Fault;
    last_reason_ = "inject_motor_failure";
}

} // namespace aerotb::embedded
