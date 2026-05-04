using AeroTestBench.Api.Models;
using AeroTestBench.Api.Services;
using AeroTestBench.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.Api.Endpoints;

internal static class CommandEndpoints
{
    private static readonly HashSet<string> AllowedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "START",
        "STOP",
        "TAKEOFF",
        "LAND",
        "STATUS",
        "RESET_FAULTS",
        "CLEAR_FAULTS",
        "INJECT_FAULT",
        "RUN_DIAGNOSTIC",
        "SET_RATE"
    };

    public static void MapBenchEndpoints(this WebApplication app)
    {
        app.MapGet("/status", (IBenchStateService bench) => Results.Ok(bench.GetSystemStatus()));

        app.MapGet("/telemetry/latest", (IBenchStateService bench) => Results.Ok(bench.GetLatestTelemetry()));

        app.MapGet("/test-results", (IBenchStateService bench) => Results.Ok(bench.GetTestResults()));

        app.MapGet("/diagnostics/latest", (IBenchStateService bench) => Results.Ok(bench.GetLatestDiagnostic()));

        app.MapPost(
            "/ingest/telemetry",
            (TelemetryFrame frame, IBenchStateService bench) =>
            {
                bench.IngestTelemetry(frame);
                return Results.Accepted();
            });

        app.MapPost(
            "/ingest/test-result",
            (TestResult result, IBenchStateService bench) =>
            {
                bench.AppendTestResult(result);
                return Results.Accepted();
            });

        app.MapPost(
            "/commands",
            async (
                [FromBody] CommandRequestDto? body,
                IBenchStateService bench,
                IDeviceTcpCommandService deviceTcp,
                ILoggerFactory loggerFactory,
                CancellationToken cancellationToken) =>
            {
                var log = loggerFactory.CreateLogger("AeroTestBench.Api.RestCommands");

                if (body is null || string.IsNullOrWhiteSpace(body.Command))
                    return Results.BadRequest(new { message = "JSON body must include a non-empty \"command\" field." });

                var verb = body.Command.Trim();
                var spaceIdx = verb.IndexOf(' ', StringComparison.Ordinal);
                var normalized = (spaceIdx < 0 ? verb : verb[..spaceIdx]).Trim().ToUpperInvariant();
                if (!AllowedCommands.Contains(normalized))
                {
                    return Results.BadRequest(
                        new
                        {
                            message = "Unsupported command.",
                            allowed = AllowedCommands.OrderBy(s => s).ToArray()
                        });
                }

                var line = string.IsNullOrWhiteSpace(body.Argument)
                    ? verb.Trim()
                    : $"{verb.Trim()} {body.Argument.Trim()}";

                log.LogInformation("REST API command received: {CommandLine}", line);

                var outcome = await deviceTcp.SendLineAsync(line, cancellationToken).ConfigureAwait(false);
                if (!outcome.Ok)
                {
                    log.LogWarning(
                        "REST API command failed to reach device or timed out. Line={CommandLine} Detail={Detail}",
                        line,
                        outcome.ResponseOrError);
                    return Results.Json(
                        new
                        {
                            message =
                                "Could not reach the device simulator on TCP. Start it first and check DeviceSimulator:Host/TcpPort in appsettings.json.",
                            detail = outcome.ResponseOrError
                        },
                        statusCode: StatusCodes.Status502BadGateway);
                }

                bench.RecordDeviceCommandExchange(line, outcome.ResponseOrError);

                if (normalized == "RUN_DIAGNOSTIC")
                    bench.RecordDiagnosticFromRun(line, outcome.ResponseOrError);

                log.LogInformation(
                    "REST API command completed. Line={CommandLine} DeviceReply={DeviceReply}",
                    line,
                    outcome.ResponseOrError);

                return Results.Ok(
                    new CommandResponseDto { Command = normalized, DeviceReply = outcome.ResponseOrError });
            });
    }
}
