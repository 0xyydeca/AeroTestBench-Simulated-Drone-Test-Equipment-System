namespace AeroTestBench.Core.Interfaces;

/// <summary>
/// A very small abstraction for <b>simulated hardware</b> (sensors, motors, power rails).
/// Real projects split this into many drivers; here we keep one interface for learning OOP patterns.
/// </summary>
public interface IHardwareDriver
{
    /// <summary>Friendly label shown in logs (for example, "SimulatedPowerRail").</summary>
    string DriverName { get; }

    /// <summary>Prepare simulated registers / RNG seeds / timers.</summary>
    void Initialize();

    /// <summary>Release resources when the simulator shuts down.</summary>
    void Shutdown();
}
