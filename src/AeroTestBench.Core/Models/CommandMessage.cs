using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Models;

/// <summary>
/// A <b>parsed TCP command</b> after we read one text line from the client.
/// The <see cref="Type"/> tells us what to do; <see cref="Argument"/> carries extra text when needed
/// (for example the diagnostic id for RUN_DIAGNOSTIC).
/// </summary>
public sealed record CommandMessage(CommandType Type, string? Argument = null);
