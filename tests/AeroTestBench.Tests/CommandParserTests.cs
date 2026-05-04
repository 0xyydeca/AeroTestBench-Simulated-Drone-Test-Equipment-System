using AeroTestBench.Core.Commands;
using AeroTestBench.Core.Enums;

namespace AeroTestBench.Tests;

public sealed class CommandParserTests
{
    public static TheoryData<string, CommandType, string> ValidCommandCases { get; } = new()
    {
        { "ECHO hello", CommandType.Echo, "hello" },
        { "echo hello", CommandType.Echo, "hello" },
        { "RUN_DIAG PWR-1", CommandType.RunDiagnostic, "PWR-1" },
        { "RUN_DIAGNOSTIC PWR-1", CommandType.RunDiagnostic, "PWR-1" },
        { "NOOP", CommandType.NoOp, "" },
        { "START", CommandType.Start, "" },
        { "STOP", CommandType.Stop, "" },
        { "STATUS", CommandType.Status, "" },
        { "RESET_FAULTS", CommandType.ResetFaults, "" },
        { "TAKEOFF", CommandType.Takeoff, "" },
        { "LAND", CommandType.Land, "" }
    };

    [Theory]
    [MemberData(nameof(ValidCommandCases))]
    public void ParseLine_accepts_valid_commands(string line, CommandType expectedType, string expectedArg)
    {
        var result = CommandParser.ParseLine(line);
        Assert.True(result.Ok);
        Assert.Null(result.Error);
        Assert.NotNull(result.Message);
        Assert.Equal(expectedType, result.Message.Type);
        if (NoArgumentCommands(expectedType))
            Assert.Null(result.Message.Argument);
        else
            Assert.Equal(expectedArg, result.Message.Argument);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ECHO")]
    [InlineData("RUN_DIAG")]
    [InlineData("RUN_DIAGNOSTIC")]
    [InlineData("UNKNOWN")]
    public void ParseLine_rejects_invalid_commands(string line)
    {
        var result = CommandParser.ParseLine(line);
        Assert.False(result.Ok);
        Assert.NotNull(result.Error);
        Assert.Null(result.Message);
    }

    private static bool NoArgumentCommands(CommandType type) =>
        type is CommandType.NoOp
            or CommandType.Start
            or CommandType.Stop
            or CommandType.Status
            or CommandType.ResetFaults
            or CommandType.Takeoff
            or CommandType.Land;
}
