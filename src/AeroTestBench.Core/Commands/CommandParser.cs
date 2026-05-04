using System.Globalization;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Commands;

/// <summary>
/// Turns one line of text from the TCP client into a structured <see cref="CommandMessage"/>.
/// Verbs are matched case-insensitively so "start" and "START" behave the same.
/// </summary>
public static class CommandParser
{
    /// <summary>
    /// Supported verbs: START, STOP, TAKEOFF, LAND, STATUS, RESET_FAULTS, RUN_DIAGNOSTIC (or RUN_DIAG), ECHO, NOOP.
    /// </summary>
    public static CommandParseResult ParseLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return CommandParseResult.Failure("Empty command line.");

        var trimmed = line.Trim();
        var space = trimmed.IndexOf(' ', StringComparison.Ordinal);
        var verb = space < 0 ? trimmed : trimmed[..space];
        var args = space < 0 ? string.Empty : trimmed[(space + 1)..].Trim();

        return verb.ToUpperInvariant() switch
        {
            "START" => CommandParseResult.Success(new CommandMessage(CommandType.Start)),
            "STOP" => CommandParseResult.Success(new CommandMessage(CommandType.Stop)),
            "TAKEOFF" => CommandParseResult.Success(new CommandMessage(CommandType.Takeoff)),
            "LAND" => CommandParseResult.Success(new CommandMessage(CommandType.Land)),
            "STATUS" => CommandParseResult.Success(new CommandMessage(CommandType.Status)),
            "RESET_FAULTS" => CommandParseResult.Success(new CommandMessage(CommandType.ResetFaults)),
            "RUN_DIAGNOSTIC" => string.IsNullOrEmpty(args)
                ? CommandParseResult.Failure("RUN_DIAGNOSTIC requires a diagnostic id.")
                : CommandParseResult.Success(new CommandMessage(CommandType.RunDiagnostic, args)),
            "RUN_DIAG" => string.IsNullOrEmpty(args)
                ? CommandParseResult.Failure("RUN_DIAG requires a diagnostic id.")
                : CommandParseResult.Success(new CommandMessage(CommandType.RunDiagnostic, args)),
            "ECHO" => string.IsNullOrEmpty(args)
                ? CommandParseResult.Failure("ECHO requires text.")
                : CommandParseResult.Success(new CommandMessage(CommandType.Echo, args)),
            "NOOP" => CommandParseResult.Success(new CommandMessage(CommandType.NoOp)),
            _ => CommandParseResult.Failure(
                string.Format(CultureInfo.InvariantCulture, "Unknown verb '{0}'.", verb))
        };
    }
}
