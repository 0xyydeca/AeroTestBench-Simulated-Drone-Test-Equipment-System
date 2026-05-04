#pragma once

#include <mutex>
#include <string>

namespace aerotb::embedded {

/// Portfolio / teaching FSM — mirrors the C# simulator policy at a high level.
enum class DeviceState {
    Booting,
    Idle,
    Armed,
    Flight,
    Fault,
    SafeMode,
    Shutdown,
};

class DeviceStateMachine {
public:
    DeviceState state() const;

    void notify_control_loop_tick_completed();

    /// START from Booting or Idle → Armed.
    bool try_start_arm(std::string& response);

    bool try_takeoff(std::string& response);
    bool try_land(std::string& response);
    bool try_shutdown(std::string& response);

    bool try_clear_faults_return_idle(std::string& response);

    void force_safe_mode_watchdog();
    void force_safe_mode_thermal();
    void on_low_battery_injected_while_airborne();
    void on_motor_failure_injected();

private:
    mutable std::mutex mu_;
    DeviceState state_{DeviceState::Booting};
    std::string last_reason_;
};

} // namespace aerotb::embedded
