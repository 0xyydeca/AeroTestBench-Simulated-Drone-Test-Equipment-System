using System.Globalization;
using AeroTestBench.Core.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Central place for <b>fault-injection scenarios</b> used in demos and troubleshooting labs.
/// Some faults change the telemetry JSON (via <see cref="FaultInjector"/>); others simulate transport problems
/// (bad UDP payload, dropped UDP, slow TCP) so the test station can exercise logging and timeout handling.
/// </summary>
public sealed class FaultInjectionService
{
    private readonly FaultInjector _faultInjector;
    private readonly Random _random;
    private readonly ILogger<FaultInjectionService> _logger;
    private readonly object _sync = new();

    private bool _sendInvalidTelemetryOnce;
    private double _udpLossProbability;
    private int _tcpCommandDelayMs;

    public FaultInjectionService(
        FaultInjector faultInjector,
        Random random,
        ILogger<FaultInjectionService>? logger = null)
    {
        _faultInjector = faultInjector;
        _random = random;
        _logger = logger ?? NullLogger<FaultInjectionService>.Instance;
    }

    /// <summary>Artificial delay applied before each TCP command is executed (simulates overloaded device / timeout risk).</summary>
    public int TcpCommandDelayMs
    {
        get
        {
            lock (_sync)
                return _tcpCommandDelayMs;
        }
    }

    /// <summary>Probability [0,1] that a given UDP telemetry datagram is skipped (simulated RF or switch loss).</summary>
    public double UdpLossProbability
    {
        get
        {
            lock (_sync)
                return _udpLossProbability;
        }
    }

    /// <summary>
    /// Parses tokens after <c>INJECT_FAULT</c>, for example <c>LOW_BATTERY</c> or <c>UDP_LOSS 0.35</c>.
    /// </summary>
    /// <returns>Human-readable status line for the TCP client.</returns>
    public string ApplyInjectFaultCommand(string arguments)
    {
        var parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return "ERROR MISSING_FAULT_NAME";

        var name = parts[0].ToUpperInvariant();
        switch (name)
        {
            case "LOW_BATTERY":
                _faultInjector.InjectFault(FaultType.LowBattery);
                _logger.LogWarning("Fault injected: {Fault} (latched until CLEAR_FAULTS).", FaultType.LowBattery);
                return "OK FAULT_INJECTED";

            case "OVERHEAT":
                _faultInjector.InjectFault(FaultType.OverTemperature);
                _logger.LogWarning("Fault injected: {Fault}.", FaultType.OverTemperature);
                return "OK FAULT_INJECTED";

            case "MOTOR_FAILURE":
                _faultInjector.InjectFault(FaultType.MotorAnomaly);
                _logger.LogWarning("Fault injected: {Fault}.", FaultType.MotorAnomaly);
                return "OK FAULT_INJECTED";

            case "SENSOR_DROPOUT":
                _faultInjector.InjectFault(FaultType.SensorDropout);
                _logger.LogWarning("Fault injected: {Fault}.", FaultType.SensorDropout);
                return "OK FAULT_INJECTED";

            case "INVALID_TELEMETRY":
                lock (_sync)
                    _sendInvalidTelemetryOnce = true;

                _logger.LogWarning("Fault injected: INVALID_TELEMETRY (one-shot malformed UDP JSON on next send).");
                return "OK FAULT_INJECTED";

            case "UDP_LOSS":
            {
                var p = parts.Length > 1
                    ? double.Parse(parts[1], CultureInfo.InvariantCulture)
                    : 0.35;
                p = Math.Clamp(p, 0, 1);
                lock (_sync)
                    _udpLossProbability = p;

                _logger.LogWarning(
                    "Fault injected: UDP_LOSS with drop probability {Probability:P0}.",
                    p);
                return "OK FAULT_INJECTED";
            }

            case "TCP_TIMEOUT":
            {
                var ms = parts.Length > 1
                    ? int.Parse(parts[1], CultureInfo.InvariantCulture)
                    : 12_000;
                ms = Math.Clamp(ms, 0, 120_000);
                lock (_sync)
                    _tcpCommandDelayMs = ms;

                _logger.LogWarning(
                    "Fault injected: TCP_TIMEOUT — delay before each TCP command reply = {DelayMs} ms.",
                    ms);
                return "OK FAULT_INJECTED";
            }

            default:
                return "ERROR UNKNOWN_FAULT";
        }
    }

    /// <summary>Clears telemetry faults and all transport-level injection flags.</summary>
    public void ClearAllFaultsAndSimulations()
    {
        _faultInjector.ResetFaults();
        lock (_sync)
        {
            _sendInvalidTelemetryOnce = false;
            _udpLossProbability = 0;
            _tcpCommandDelayMs = 0;
        }

        _logger.LogInformation("Faults cleared (CLEAR_FAULTS / RESET_FAULTS): telemetry latch and transport simulations reset.");
    }

    /// <summary>If a malformed UDP line should be sent once, returns true and the garbage payload.</summary>
    public bool TryConsumeInvalidTelemetry(out string garbageLine)
    {
        lock (_sync)
        {
            if (!_sendInvalidTelemetryOnce)
            {
                garbageLine = string.Empty;
                return false;
            }

            _sendInvalidTelemetryOnce = false;
            garbageLine = """{"thisIs":"not a valid TelemetryFrame","reason":"INVALID_TELEMETRY fault injection"}""";
            return true;
        }
    }

    /// <summary>Randomized drop decision for simulated UDP packet loss.</summary>
    public bool ShouldDropUdpDatagram()
    {
        double p;
        lock (_sync)
            p = _udpLossProbability;

        return p > 0 && _random.NextDouble() < p;
    }
}
