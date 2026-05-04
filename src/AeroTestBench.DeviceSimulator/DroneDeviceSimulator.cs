using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Security;
using AeroTestBench.Core.Telemetry;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Simulated embedded-style <b>control loop</b>: read HAL → apply faults → safety (thermal MA) → telemetry → UDP.
/// Also maintains a software <see cref="AeroTestBench.Core.Embedded.ControlLoopWatchdog"/> between iterations.
/// </summary>
public sealed class DroneDeviceSimulator
{
    private readonly DeviceRuntimeState _state;
    private readonly TelemetryGenerator _telemetryGenerator;
    private readonly FaultInjector _faultInjector;
    private readonly FaultInjectionService _faultInjection;
    private readonly UdpTelemetrySender _udpSender;
    private readonly ILogger<DroneDeviceSimulator> _logger;
    private readonly bool _useAuthenticatedTelemetry;
    private readonly byte[] _telemetryHmacKey;

    public DroneDeviceSimulator(
        DeviceRuntimeState state,
        TelemetryGenerator telemetryGenerator,
        FaultInjector faultInjector,
        FaultInjectionService faultInjection,
        UdpTelemetrySender udpSender,
        ILogger<DroneDeviceSimulator> logger,
        bool useAuthenticatedTelemetry,
        byte[] telemetryHmacKey)
    {
        _state = state;
        _telemetryGenerator = telemetryGenerator;
        _faultInjector = faultInjector;
        _faultInjection = faultInjection;
        _udpSender = udpSender;
        _logger = logger;
        _useAuthenticatedTelemetry = useAuthenticatedTelemetry;
        _telemetryHmacKey = telemetryHmacKey ?? throw new ArgumentNullException(nameof(telemetryHmacKey));
        if (useAuthenticatedTelemetry && _telemetryHmacKey.Length < 16)
            throw new ArgumentException("Telemetry HMAC key must be at least 16 bytes when authenticated UDP is enabled.", nameof(telemetryHmacKey));
    }

    /// <summary>Fixed-period control loop: sensors, safety, optional UDP telemetry, watchdog heartbeat.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Drone control loop running: UDP target {Host}:{Port} mode={Mode} (period from SET_RATE / default 1000 ms; min 20 ms).",
            _udpSender.RemoteHostDisplay,
            _udpSender.RemotePort,
            _useAuthenticatedTelemetry ? "HMAC-SHA256 authenticated JSON" : "unsigned JSON (legacy)");

        while (!cancellationToken.IsCancellationRequested)
        {
            var now = DateTimeOffset.UtcNow;
            if (_state.Watchdog.EvaluateAtIterationStart(now))
            {
                _state.Flight.ForceSafeModeFromWatchdog();
                _logger.LogWarning("Control-loop watchdog fired (>100 ms without completed iteration) → SAFE_MODE policy.");
            }

            var periodMs = _state.PeriodMilliseconds;
            var delay = TimeSpan.FromMilliseconds(periodMs);

            if (!_state.IsTelemetryEnabled)
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                _state.Watchdog.MarkIterationComplete(DateTimeOffset.UtcNow);
                _state.Flight.NotifyControlLoopTickCompleted();
                continue;
            }

            // --- Embedded-style tick: sensors → state update → safety → wire ---
            _faultInjector.Step();

            var healthy = _telemetryGenerator.CreateNextFrame();
            var frame = _faultInjector.ApplyActiveFault(healthy);

            _state.TemperatureFilter.Update(frame.TemperatureCelsius);
            if (_state.TemperatureFilter.TryRegisterSustainedOverheat(80.0, 5))
                _state.Flight.ForceSafeModeFromThermalPolicy();

            _state.RecordTransmittedFrame(frame);
            _state.TelemetryHistory.Push(frame);

            var b = _telemetryGenerator.LastBattery;
            var m = _telemetryGenerator.LastMotor;
            var g = _telemetryGenerator.LastGyro;
            _logger.LogDebug(
                "HAL snapshot: batt={Batt:F1}% @ {RailV:F2} V / {RailA:F2} A | motor RPM={MotorRpm:F0} health={MotorHealth} | gyro z={Wz:F4} rad/s",
                b.Percent,
                b.VoltageVolts,
                b.CurrentAmperes,
                m.MotorRpm,
                m.Health,
                g.WzRadS);

            var displayJson = TelemetryJsonSerializer.SerializeDisplay(frame);
            _logger.LogTrace("Telemetry frame (display JSON): {DisplayJson}", displayJson);
            if (_faultInjector.ActiveFault != FaultType.None)
                _logger.LogWarning("Active simulated fault on wire: {Fault}", _faultInjector.ActiveFault);

            var wireLine = _useAuthenticatedTelemetry
                ? AuthenticatedTelemetryWire.CreateSignedDatagram(frame, _telemetryHmacKey, Guid.NewGuid())
                : TelemetryJsonSerializer.SerializeWire(frame);

            if (_faultInjection.TryConsumeInvalidTelemetry(out var garbageLine))
            {
                _logger.LogWarning("Sending malformed UDP JSON (INVALID_TELEMETRY one-shot).");
                await _udpSender.SendJsonLineAsync(garbageLine, cancellationToken).ConfigureAwait(false);
            }
            else if (_faultInjection.ShouldDropUdpDatagram())
            {
                _logger.LogWarning("Skipped UDP send (simulated packet loss, UDP_LOSS).");
            }
            else
            {
                await _udpSender.SendJsonLineAsync(wireLine, cancellationToken).ConfigureAwait(false);
            }

            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            _state.Watchdog.MarkIterationComplete(DateTimeOffset.UtcNow);
            _state.Flight.NotifyControlLoopTickCompleted();
        }
    }
}
