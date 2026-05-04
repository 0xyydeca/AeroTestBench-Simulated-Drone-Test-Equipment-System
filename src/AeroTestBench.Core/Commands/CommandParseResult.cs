using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Commands;

/// <summary>Outcome of parsing one TCP command line into a <see cref="CommandMessage"/>.</summary>
public readonly record struct CommandParseResult(bool Ok, CommandMessage? Message, string? Error)
{
    public static CommandParseResult Success(CommandMessage message) => new(true, message, null);

    public static CommandParseResult Failure(string error) => new(false, null, error);
}
