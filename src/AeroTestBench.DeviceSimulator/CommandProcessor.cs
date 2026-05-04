using System.Globalization;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Validation;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Turns one line of text from a TCP client into a plain-text answer (what operators expect on a serial-style port).
/// Coordinates <see cref="DeviceRuntimeState.Flight"/> FSM with legacy START/STOP telemetry semantics.
/// </summary>
public sealed class CommandProcessor
{
    private readonly DeviceRuntimeState _state;
    private readonly FaultInjectionService _faultInjection;

    public CommandProcessor(DeviceRuntimeState state, FaultInjectionService faultInjection)
    {
        _state = state;
        _faultInjection = faultInjection;
    }

    /// <summary>Parses a single command line and returns the response text (no trailing newline).</summary>
    public string ProcessLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return string.Empty;

        var trimmed = line.Trim();
        var space = trimmed.IndexOf(' ', StringComparison.Ordinal);
        var verb = space < 0 ? trimmed : trimmed[..space];
        var args = space < 0 ? string.Empty : trimmed[(space + 1)..].Trim();

        return verb.ToUpperInvariant() switch
        {
            "START" => ProcessStart(),
            "STOP" => ProcessStop(),
            "TAKEOFF" => ProcessTakeoff(),
            "LAND" => ProcessLand(),
            "STATUS" => ProcessStatus(),
            "RESET_FAULTS" => ProcessResetFaults(),
            "CLEAR_FAULTS" => ProcessClearFaults(),
            "INJECT_FAULT" => ProcessInjectFault(args),
            "RUN_DIAGNOSTIC" => ProcessRunDiagnostic(),
            "SET_RATE" => ProcessSetRate(args),
            _ => "ERROR UNKNOWN_COMMAND"
        };
    }

    private string ProcessStart()
    {
        if (!_state.Flight.TryStartArm(out var fsmMsg))
            return fsmMsg;

        _state.StartTelemetry();
        return "OK STARTED";
    }

    private string ProcessStop()
    {
        _ = _state.Flight.TryShutdown(out _);
        _state.StopTelemetry();
        return "OK STOPPED";
    }

    private string ProcessTakeoff()
    {
        _ = _state.Flight.TryTakeoff(out var msg);
        return msg;
    }

    private string ProcessLand()
    {
        _ = _state.Flight.TryLand(out var msg);
        return msg;
    }

    private string ProcessStatus()
    {
        var telem = _state.IsTelemetryEnabled ? "TELEMETRY_ON" : "TELEMETRY_OFF";
        var flight = _state.Flight.CurrentState.ToString().ToUpperInvariant();
        return $"STATUS {telem} {flight}";
    }

    private string ProcessResetFaults()
    {
        _faultInjection.ClearAllFaultsAndSimulations();
        _ = _state.Flight.TryClearFaultsReturnIdle(out _);
        _state.TemperatureFilter.ResetForTests();
        return "OK FAULTS_RESET";
    }

    private string ProcessClearFaults()
    {
        _faultInjection.ClearAllFaultsAndSimulations();
        _ = _state.Flight.TryClearFaultsReturnIdle(out _);
        _state.TemperatureFilter.ResetForTests();
        return "OK FAULTS_CLEARED";
    }

    private string ProcessInjectFault(string args)
    {
        if (string.IsNullOrWhiteSpace(args))
            return "ERROR MISSING_FAULT_NAME";

        try
        {
            var r = _faultInjection.ApplyInjectFaultCommand(args);
            ApplyFlightSideEffectsFromInject(args);
            return r;
        }
        catch (FormatException)
        {
            return "ERROR BAD_ARGUMENT";
        }
        catch (OverflowException)
        {
            return "ERROR BAD_ARGUMENT";
        }
    }

    private void ApplyFlightSideEffectsFromInject(string args)
    {
        var head = args.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (head.Length == 0)
            return;

        switch (head[0].ToUpperInvariant())
        {
            case "LOW_BATTERY":
                _state.Flight.OnLowBatteryInjectedWhileAirborne();
                break;
            case "MOTOR_FAILURE":
                _state.Flight.OnMotorFailureInjected();
                break;
        }
    }

    private string ProcessRunDiagnostic()
    {
        var last = _state.GetLastTransmittedFrame();
        if (last is null)
            return "DIAGNOSTIC FAIL";

        var result = TelemetryValidator.Default.ValidateAgainstLimits(last);
        return result.Outcome == TestOutcome.Pass ? "DIAGNOSTIC PASS" : "DIAGNOSTIC FAIL";
    }

    private string ProcessSetRate(string args)
    {
        if (!int.TryParse(args, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) || ms <= 0)
            return "ERROR BAD_ARGUMENT";

        _state.SetPeriodMilliseconds(ms);
        return "OK RATE_SET";
    }
}
