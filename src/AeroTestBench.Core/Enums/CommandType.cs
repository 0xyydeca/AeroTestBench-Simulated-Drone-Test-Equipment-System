namespace AeroTestBench.Core.Enums;

/// <summary>
/// Types of text commands the test station understands on its TCP command port.
/// Each value matches a verb the operator (or a script) can type, such as START or STATUS.
/// </summary>
public enum CommandType
{
    /// <summary>Could not map the text line to a known command.</summary>
    Unknown = 0,

    /// <summary>Begin or resume active testing behavior.</summary>
    Start = 1,

    /// <summary>Stop active testing behavior.</summary>
    Stop = 2,

    /// <summary>Ask for a short human-readable summary of bench state.</summary>
    Status = 3,

    /// <summary>Clear simulated latched faults (cooperative behavior with the simulator).</summary>
    ResetFaults = 4,

    /// <summary>Run a named diagnostic procedure against the latest telemetry.</summary>
    RunDiagnostic = 5,

    /// <summary>Echo text back (useful for debugging the TCP link).</summary>
    Echo = 6,

    /// <summary>No operation; confirms the channel is alive.</summary>
    NoOp = 7,

    /// <summary>Armed → flight (device FSM).</summary>
    Takeoff = 8,

    /// <summary>Flight → armed (device FSM).</summary>
    Land = 9,
}
