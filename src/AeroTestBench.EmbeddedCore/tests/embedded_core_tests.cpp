#include <aerotb/embedded/command_parser.hpp>
#include <aerotb/embedded/device_state.hpp>
#include <aerotb/embedded/moving_average.hpp>
#include <aerotb/embedded/ring_buffer.hpp>
#include <aerotb/embedded/safety_checks.hpp>
#include <aerotb/embedded/watchdog.hpp>

#include <chrono>
#include <cstdlib>
#include <iostream>

using namespace aerotb::embedded;

static void fail(const char* msg)
{
    std::cerr << "FAIL: " << msg << '\n';
    std::exit(1);
}

static void check(bool ok, const char* msg)
{
    if (!ok)
        fail(msg);
}

int main()
{
    // --- FSM transitions ---
    {
        DeviceStateMachine m;
        std::string r;
        m.notify_control_loop_tick_completed();
        check(m.state() == DeviceState::Idle, "boot→idle");
        check(m.try_start_arm(r), "start arm");
        check(m.state() == DeviceState::Armed, "armed");
        check(m.try_takeoff(r), "takeoff");
        check(m.state() == DeviceState::Flight, "flight");
        check(m.try_land(r), "land");
        check(m.state() == DeviceState::Armed, "land→armed");
        check(m.try_shutdown(r), "shutdown");
        check(m.state() == DeviceState::Shutdown, "shutdown state");
        check(m.try_clear_faults_return_idle(r), "clear from shutdown");
        check(m.state() == DeviceState::Idle, "idle after clear");
    }

    // --- Invalid command / parser ---
    {
        check(!parse_command_verb("XYZZY"), "unknown verb");
        check(parse_command_verb("  takeoff ") == ParsedVerb::Takeoff, "parse takeoff");
    }

    // --- Ring buffer ---
    {
        RingBuffer<int, 3> rb;
        rb.push(1);
        rb.push(2);
        rb.push(3);
        check(rb.count() == 3, "ring count");
        rb.push(4);
        check(rb.newest() == 4, "overwrite oldest");
    }

    // --- Moving average + sustained overheat ---
    {
        MovingAverageTemperatureFilter f(3, 50);
        f.update(88);
        f.update(89);
        check(!f.try_register_sustained_overheat(85, 2), "not yet sustained");
        f.update(90);
        check(f.try_register_sustained_overheat(85, 2), "sustained overheat");
    }

    // --- Watchdog ---
    {
        ControlLoopWatchdog wd(std::chrono::milliseconds{50});
        using Clock = std::chrono::steady_clock;
        auto t0 = Clock::now();
        wd.mark_iteration_complete(t0);
        check(!wd.evaluate_at_iteration_start(t0 + std::chrono::milliseconds{40}), "no trip inside window");
        check(wd.evaluate_at_iteration_start(t0 + std::chrono::milliseconds{200}), "trip after silence");
    }

    // --- Safety hook ---
    {
        DeviceStateMachine m;
        std::string r;
        m.notify_control_loop_tick_completed();
        m.try_start_arm(r);
        m.try_takeoff(r);
        MovingAverageTemperatureFilter f(2, 99);
        f.update(90);
        safety::apply_thermal_policy(m, f, 80, 2);
        f.update(90);
        safety::apply_thermal_policy(m, f, 80, 2);
        check(m.state() == DeviceState::SafeMode, "thermal→safe");
    }

    // --- Low battery / motor inject hooks ---
    {
        DeviceStateMachine m;
        std::string r;
        m.notify_control_loop_tick_completed();
        m.try_start_arm(r);
        m.on_low_battery_injected_while_airborne();
        check(m.state() == DeviceState::SafeMode, "low batt safe");
        m.try_clear_faults_return_idle(r);
        m.try_start_arm(r);
        m.try_takeoff(r);
        m.on_motor_failure_injected();
        check(m.state() == DeviceState::Fault, "motor fault");
    }

    std::cout << "OK embedded_core_tests\n";
    return 0;
}
