namespace AeroTestBench.Core.Enums;

/// <summary>
/// Describes what the <b>test station</b> (or combined system) is doing at a high level.
/// Think of this like the big status LED on factory equipment: idle, running tests, faulted, and so on.
/// </summary>
public enum DeviceState
{
    /// <summary>We are not sure yet (for example, right after startup before the first message).</summary>
    Unknown = 0,

    /// <summary>Powered and waiting; not actively running a long test sequence.</summary>
    Idle = 1,

    /// <summary>Actively acquiring telemetry and/or running diagnostics.</summary>
    Running = 2,

    /// <summary>An operator or host commanded STOP; no new diagnostics should start.</summary>
    Stopped = 3,

    /// <summary>Something is wrong (failed validation, protocol error, or simulated hardware fault).</summary>
    Faulted = 4,

    /// <summary>The last test sequence finished successfully.</summary>
    Complete = 5
}
