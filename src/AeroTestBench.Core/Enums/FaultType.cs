namespace AeroTestBench.Core.Enums;

/// <summary>
/// Kinds of <b>simulated</b> hardware problems the device can report.
/// Real drones have many failure modes; here we keep a small, clear set for learning and demos.
/// JSON wire names match the device simulator vocabulary (see <c>LOW_BATTERY</c>, etc.) via <see cref="Telemetry.FaultTypeJsonConverter"/>.
/// </summary>
public enum FaultType
{
    /// <summary>No simulated fault is active.</summary>
    None = 0,

    /// <summary>Temperature is in a dangerous range (simulated sensor fault).</summary>
    OverTemperature = 1,

    /// <summary>Battery state is critically low (simulated power fault).</summary>
    LowBattery = 2,

    /// <summary>Motor speed does not match expectations (simulated motor / ESC fault).</summary>
    MotorAnomaly = 3,

    /// <summary>Altitude reading is unreasonable for the scenario (simulated baro / GPS fault).</summary>
    AltitudeAnomaly = 4,

    /// <summary>Simulated loss of a sensor stream (jittery or invalid readings).</summary>
    SensorDropout = 5,

    /// <summary>Reserved catch-all for experiments.</summary>
    Other = 99
}
