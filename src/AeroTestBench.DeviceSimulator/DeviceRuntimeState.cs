using AeroTestBench.Core.Embedded;
using AeroTestBench.Core.Models;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Thread-safe knobs shared between the <see cref="DroneDeviceSimulator"/> loop and the
/// <see cref="CommandProcessor"/> that handles TCP text commands.
/// </summary>
public sealed class DeviceRuntimeState
{
    private readonly object _sync = new();
    private bool _telemetryEnabled = true;
    private int _periodMilliseconds = 1000;
    private TelemetryFrame? _lastTransmitted;

    private readonly DeviceFlightStateMachine _flight = new();
    private readonly TelemetryRingBuffer _telemetryRing = new(100);
    private readonly ControlLoopWatchdog _watchdog = new(100);
    private readonly MovingAverageTemperatureFilter _temperatureFilter = new(5, 18.0);

    public DeviceFlightStateMachine Flight => _flight;

    public TelemetryRingBuffer TelemetryHistory => _telemetryRing;

    public ControlLoopWatchdog Watchdog => _watchdog;

    public MovingAverageTemperatureFilter TemperatureFilter => _temperatureFilter;

    public bool IsTelemetryEnabled
    {
        get
        {
            lock (_sync)
                return _telemetryEnabled;
        }
    }

    public int PeriodMilliseconds
    {
        get
        {
            lock (_sync)
                return _periodMilliseconds;
        }
    }

    public void StartTelemetry()
    {
        lock (_sync)
            _telemetryEnabled = true;
    }

    public void StopTelemetry()
    {
        lock (_sync)
            _telemetryEnabled = false;
    }

    /// <summary>Sets delay between UDP control-loop iterations (clamped; 20 ms supports real-time demo).</summary>
    public void SetPeriodMilliseconds(int milliseconds)
    {
        var clamped = Math.Clamp(milliseconds, 20, 60_000);
        lock (_sync)
            _periodMilliseconds = clamped;
    }

    public void RecordTransmittedFrame(TelemetryFrame frame)
    {
        lock (_sync)
            _lastTransmitted = frame;
    }

    public TelemetryFrame? GetLastTransmittedFrame()
    {
        lock (_sync)
            return _lastTransmitted;
    }
}
