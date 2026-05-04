using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Interfaces;

/// <summary>
/// The <b>brains of the bench</b>: coordinates start/stop, knows the latest sample, and can run checks.
/// Console apps can implement this later; Core only defines the contract.
/// </summary>
public interface ITestEquipmentController
{
    /// <summary>Current high-level state machine position.</summary>
    DeviceState CurrentState { get; }

    /// <summary>Operator wants to begin or resume testing.</summary>
    void RequestStart();

    /// <summary>Operator wants to stop testing.</summary>
    void RequestStop();

    /// <summary>Runs limit checks on the latest telemetry frame (if any).</summary>
    TestResult? TryValidateLatestTelemetry();
}
