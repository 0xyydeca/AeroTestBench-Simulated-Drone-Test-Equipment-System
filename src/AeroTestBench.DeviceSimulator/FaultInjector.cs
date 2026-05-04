using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Randomly picks <b>simulated fault modes</b> or holds an <b>operator-injected</b> fault until cleared.
/// </summary>
public sealed class FaultInjector
{
    /// <summary>How many telemetry ticks a <i>random</i> fault stays latched before we clear it.</summary>
    private const int RandomFaultDurationTicks = 6;

    private readonly object _faultLock = new();
    private readonly Random _random;
    private readonly double _injectProbability;
    private FaultType _activeFault = FaultType.None;
    private int _ticksRemaining;
    private bool _operatorLatched;

    private static readonly FaultType[] FaultPool =
    {
        FaultType.LowBattery,
        FaultType.OverTemperature,
        FaultType.MotorAnomaly,
        FaultType.SensorDropout
    };

    public FaultInjector(Random random, double injectProbability)
    {
        _random = random;
        _injectProbability = Math.Clamp(injectProbability, 0, 1);
    }

    /// <summary>Random background faults; operator faults stay latched until <see cref="ResetFaults"/>.</summary>
    public void Step()
    {
        lock (_faultLock)
        {
            if (_activeFault != FaultType.None)
            {
                if (_operatorLatched)
                    return;

                _ticksRemaining--;
                if (_ticksRemaining <= 0)
                    _activeFault = FaultType.None;

                return;
            }

            if (_random.NextDouble() < _injectProbability)
            {
                _activeFault = FaultPool[_random.Next(FaultPool.Length)];
                _ticksRemaining = RandomFaultDurationTicks;
            }
        }
    }

    /// <inheritdoc cref="ActiveFault" />
    public FaultType ActiveFault
    {
        get
        {
            lock (_faultLock)
                return _activeFault;
        }
    }

    /// <summary>Operator / automation explicitly forces a telemetry-class fault until cleared.</summary>
    public void InjectFault(FaultType fault)
    {
        lock (_faultLock)
        {
            _activeFault = fault;
            _operatorLatched = true;
            _ticksRemaining = 0;
        }
    }

    /// <summary>Clears telemetry fault latch and operator hold.</summary>
    public void ResetFaults()
    {
        lock (_faultLock)
        {
            _activeFault = FaultType.None;
            _ticksRemaining = 0;
            _operatorLatched = false;
        }
    }

    /// <summary>
    /// Copies the healthy frame and changes a few fields so the fault is visible in JSON and validators.
    /// </summary>
    public TelemetryFrame ApplyActiveFault(TelemetryFrame healthy)
    {
        lock (_faultLock)
        {
            return _activeFault switch
            {
                FaultType.LowBattery => healthy with
                {
                    ActiveFault = FaultType.LowBattery,
                    BatteryPercent = _random.NextDouble() * 6 + 2
                },
                FaultType.OverTemperature => healthy with
                {
                    ActiveFault = FaultType.OverTemperature,
                    TemperatureCelsius = 88 + _random.NextDouble() * 8
                },
                FaultType.MotorAnomaly => healthy with
                {
                    ActiveFault = FaultType.MotorAnomaly,
                    MotorRpm = _random.Next(0, 2) == 0 ? 0 : 11_500
                },
                FaultType.SensorDropout => healthy with
                {
                    ActiveFault = FaultType.SensorDropout,
                    AltitudeMeters = -777 - _random.NextDouble() * 50,
                    SpeedMetersPerSecond = _random.NextDouble() > 0.5 ? 0 : 150,
                    MotorRpm = healthy.MotorRpm * (_random.Next(0, 2) == 0 ? 0.05 : 2.2)
                },
                _ => healthy
            };
        }
    }
}
