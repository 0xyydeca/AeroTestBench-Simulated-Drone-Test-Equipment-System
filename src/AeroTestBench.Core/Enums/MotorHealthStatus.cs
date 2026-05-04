namespace AeroTestBench.Core.Enums;

/// <summary>High-level motor subsystem health reported by the motor driver (simulated).</summary>
public enum MotorHealthStatus
{
    Healthy = 0,
    Degraded = 1,
    Faulted = 2
}
