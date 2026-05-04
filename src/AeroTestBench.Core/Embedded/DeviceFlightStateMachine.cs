using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Embedded;

/// <summary>
/// Thread-safe finite state machine for the simulated drone device (command-driven + safety hooks).
/// </summary>
public sealed class DeviceFlightStateMachine
{
    private readonly object _sync = new();
    private DeviceFlightState _state = DeviceFlightState.Booting;
    private string? _lastReason;

    public DeviceFlightState CurrentState
    {
        get
        {
            lock (_sync)
                return _state;
        }
    }

    /// <summary>Human-readable last transition reason (watchdog, thermal, command, etc.).</summary>
    public string? LastTransitionReason
    {
        get
        {
            lock (_sync)
                return _lastReason;
        }
    }

    /// <summary>First successful control-loop iteration promotes boot to idle.</summary>
    public void NotifyControlLoopTickCompleted()
    {
        lock (_sync)
        {
            if (_state == DeviceFlightState.Booting)
            {
                _state = DeviceFlightState.Idle;
                _lastReason = "boot_complete";
            }
        }
    }

    public bool TryStartArm(out string response)
    {
        lock (_sync)
        {
            // Operators often connect TCP before the first UDP tick; allow START from Booting as a lab convenience.
            if (_state is DeviceFlightState.Booting or DeviceFlightState.Idle)
            {
                _state = DeviceFlightState.Armed;
                _lastReason = "START";
                response = "OK ARMED";
                return true;
            }

            if (_state == DeviceFlightState.Shutdown)
            {
                response = "ERROR STATE_SHUTDOWN_RECYCLE_WITH_RESET";
                return false;
            }

            response = $"ERROR STATE_TRANSITION_DENIED from {_state}";
            return false;
        }
    }

    public bool TryTakeoff(out string response)
    {
        lock (_sync)
        {
            if (_state == DeviceFlightState.Armed)
            {
                _state = DeviceFlightState.Flight;
                _lastReason = "TAKEOFF";
                response = "OK FLIGHT";
                return true;
            }

            response = $"ERROR STATE_TRANSITION_DENIED from {_state}";
            return false;
        }
    }

    public bool TryLand(out string response)
    {
        lock (_sync)
        {
            if (_state == DeviceFlightState.Flight)
            {
                _state = DeviceFlightState.Armed;
                _lastReason = "LAND";
                response = "OK ARMED";
                return true;
            }

            response = $"ERROR STATE_TRANSITION_DENIED from {_state}";
            return false;
        }
    }

    /// <summary>STOP from any state except <see cref="DeviceFlightState.Shutdown"/>.</summary>
    public bool TryShutdown(out string response)
    {
        lock (_sync)
        {
            if (_state == DeviceFlightState.Shutdown)
            {
                response = "OK ALREADY_SHUTDOWN";
                return true;
            }

            _state = DeviceFlightState.Shutdown;
            _lastReason = "STOP";
            response = "OK SHUTDOWN";
            return true;
        }
    }

    /// <summary>CLEAR/RESET_FAULTS clears fault latch and returns to idle when in fault or safe mode.</summary>
    public bool TryClearFaultsReturnIdle(out string response)
    {
        lock (_sync)
        {
            if (_state is DeviceFlightState.Fault or DeviceFlightState.SafeMode or DeviceFlightState.Shutdown)
            {
                _state = DeviceFlightState.Idle;
                _lastReason = "CLEAR_FAULTS";
                response = "OK STATE_IDLE";
                return true;
            }

            response = $"OK NO_STATE_CHANGE ({_state})";
            return true;
        }
    }

    /// <summary>Watchdog: control loop missed its deadline.</summary>
    public void ForceSafeModeFromWatchdog()
    {
        lock (_sync)
        {
            if (_state == DeviceFlightState.Flight || _state == DeviceFlightState.Armed)
            {
                _state = DeviceFlightState.SafeMode;
                _lastReason = "watchdog";
            }
        }
    }

    /// <summary>Moving-average thermal policy exceeded consecutive threshold while in flight.</summary>
    public void ForceSafeModeFromThermalPolicy()
    {
        lock (_sync)
        {
            if (_state == DeviceFlightState.Flight)
            {
                _state = DeviceFlightState.SafeMode;
                _lastReason = "thermal_ma";
            }
        }
    }

    /// <summary>Runtime fault injection: low battery while not idle/booting.</summary>
    public void OnLowBatteryInjectedWhileAirborne()
    {
        lock (_sync)
        {
            if (_state is DeviceFlightState.Flight or DeviceFlightState.Armed)
                _state = DeviceFlightState.SafeMode;
            _lastReason = "inject_low_battery";
        }
    }

    /// <summary>Motor anomaly inject while armed or flying.</summary>
    public void OnMotorFailureInjected()
    {
        lock (_sync)
        {
            if (_state is DeviceFlightState.Flight or DeviceFlightState.Armed)
                _state = DeviceFlightState.Fault;
            _lastReason = "inject_motor_failure";
        }
    }
}
