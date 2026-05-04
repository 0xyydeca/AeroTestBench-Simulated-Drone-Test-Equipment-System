namespace AeroTestBench.Core.Enums;

/// <summary>
/// High-level simulated device lifecycle used for embedded-style demos (finite state machine).
/// This is a teaching model, not an airworthiness state machine.
/// </summary>
public enum DeviceFlightState
{
    /// <summary>Simulator process up; first control tick not yet completed.</summary>
    Booting = 0,

    /// <summary>Powered and idle on the ground; safe for START.</summary>
    Idle = 1,

    /// <summary>Motors may spin; ready for TAKEOFF.</summary>
    Armed = 2,

    /// <summary>In-flight nominal operation.</summary>
    Flight = 3,

    /// <summary>Injected or detected fault that should be cleared explicitly.</summary>
    Fault = 4,

    /// <summary>Degraded safe behavior (watchdog, thermal policy, low battery inject while airborne).</summary>
    SafeMode = 5,

    /// <summary>Operator STOP; telemetry stopped until bench recycle metaphor (CLEAR/RESET from shutdown).</summary>
    Shutdown = 6,
}
