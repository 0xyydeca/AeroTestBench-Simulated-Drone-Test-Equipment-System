using AeroTestBench.Api.Models;
using AeroTestBench.Api.Services;
using AeroTestBench.RealDrone.Analysis;
using AeroTestBench.RealDrone.Export;
using AeroTestBench.RealDrone.Stream;
using AeroTestBench.RealDrone.Telemetry;
using AeroTestBench.RealDrone.Video;
using Microsoft.AspNetCore.Http;

namespace AeroTestBench.Api.Endpoints;

/// <summary>Observation-only real-drone routes (no flight control).</summary>
internal static class RealDroneEndpoints
{
    public static void MapRealDroneEndpoints(this WebApplication app)
    {
        app.MapGet("/real-drone/sessions", (RealDroneApiStore store) => Results.Ok(store.GetSessionSummaries()));

        app.MapGet("/real-drone/latest", (RealDroneApiStore store) => Results.Ok(store.GetLatestTelemetryResponse()));

        app.MapGet(
            "/real-drone/analysis/{sessionId:guid}",
            (Guid sessionId, RealDroneApiStore store) =>
            {
                var d = store.GetAnalysisDetail(sessionId);
                return d is null ? Results.NotFound() : Results.Ok(d);
            });

        app.MapPost(
            "/real-drone/analyze-video",
            async (RealDroneAnalyzeVideoRequestDto? body, RealDroneApiStore store, CancellationToken cancellationToken) =>
            {
                if (body is null || string.IsNullOrWhiteSpace(body.VideoFilePath))
                    return Results.BadRequest(new { message = "JSON body must include a non-empty \"videoFilePath\"." });

                var videoPath = Path.GetFullPath(body.VideoFilePath.Trim());
                if (!File.Exists(videoPath))
                    return Results.NotFound(new { message = $"Video file not found: {videoPath}" });

                var device = string.IsNullOrWhiteSpace(body.DeviceId) ? "KY-UFO-API" : body.DeviceId.Trim();
                var dir = Path.GetDirectoryName(videoPath) ?? ".";
                var defaultCsv = Path.Combine(dir, Path.GetFileNameWithoutExtension(videoPath) + "_api_analysis.csv");
                var csvPath = string.IsNullOrWhiteSpace(body.CsvOutputPath)
                    ? defaultCsv
                    : Path.GetFullPath(body.CsvOutputPath.Trim());

                try
                {
                    var analyzer = new RealDroneAnalyzer();
                    var result = await analyzer
                        .AnalyzeLocalVideoFileAsync(videoPath, device, null, body.MaxFrames, cancellationToken)
                        .ConfigureAwait(false);

                    var parent = Path.GetDirectoryName(Path.GetFullPath(csvPath));
                    if (!string.IsNullOrEmpty(parent))
                        Directory.CreateDirectory(parent);

                    await new RealDroneCsvExporter { IncludeSummaryPreamble = true }
                        .ExportAsync(result, csvPath, cancellationToken)
                        .ConfigureAwait(false);

                    var telemetry = new RealDroneTelemetryMapper().MapToSessionTelemetry(result);
                    store.RecordCompletedSession(result, telemetry, "recorded_video", Path.GetFullPath(csvPath));

                    return Results.Ok(
                        new
                        {
                            sessionId = result.Session.SessionId,
                            telemetry,
                            csvExportPath = Path.GetFullPath(csvPath),
                        });
                }
                catch (DllNotFoundException ex)
                {
                    return Results.Problem(
                        title: "OpenCV runtime missing",
                        detail: ex.Message,
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }
                catch (InvalidOperationException ex)
                {
                    return Results.BadRequest(new { message = ex.Message });
                }
            });

        app.MapPost(
            "/real-drone/probe-live-stream",
            async (RealDroneProbeLiveStreamRequestDto? body, CancellationToken cancellationToken) =>
            {
                body ??= new RealDroneProbeLiveStreamRequestDto();
                var path = string.IsNullOrWhiteSpace(body.CandidatesConfigPath)
                    ? LiveStreamProbe.TryResolveDefaultCandidatesPath()
                    : Path.GetFullPath(body.CandidatesConfigPath.Trim());

                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    return Results.NotFound(
                        new
                        {
                            message =
                                "Could not find stream candidates JSON. Set candidatesConfigPath or place config/real_drone_stream_candidates.json.",
                        });
                }

                try
                {
                    var doc = LiveStreamProbe.LoadCandidatesFromJson(path);
                    var probe = new LiveStreamProbe();
                    var results = await probe.ProbeCandidatesAsync(doc.Candidates, body.TryAll, cancellationToken)
                        .ConfigureAwait(false);

                    return Results.Ok(new { candidatesFile = path, results });
                }
                catch (DllNotFoundException ex)
                {
                    return Results.Problem(
                        title: "OpenCV runtime missing",
                        detail: ex.Message,
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }
            });

        app.MapPost(
            "/real-drone/analyze-live-stream",
            async (RealDroneAnalyzeLiveStreamRequestDto? body, RealDroneApiStore store, CancellationToken cancellationToken) =>
            {
                body ??= new RealDroneAnalyzeLiveStreamRequestDto();
                Uri? endpoint = null;
                if (!string.IsNullOrWhiteSpace(body.Endpoint))
                {
                    if (!Uri.TryCreate(body.Endpoint.Trim(), UriKind.Absolute, out endpoint))
                        return Results.BadRequest(new { message = "Invalid \"endpoint\" URL." });
                }

                var duration = body.DurationSeconds is { } d && d > 0 ? TimeSpan.FromSeconds(d) : TimeSpan.FromSeconds(30);
                if (duration > TimeSpan.FromHours(1))
                    return Results.BadRequest(new { message = "durationSeconds must be <= 3600." });

                var defaultLiveCsv = Path.Combine(
                    Directory.GetCurrentDirectory(),
                    FormattableString.Invariant($"live_stream_api_{DateTime.UtcNow:yyyyMMddHHmmss}.csv"));
                var csvLive = string.IsNullOrWhiteSpace(body.CsvOutputPath)
                    ? defaultLiveCsv
                    : Path.GetFullPath(body.CsvOutputPath.Trim());

                var opts = new LiveStreamAnalyzerOptions
                {
                    Endpoint = endpoint,
                    SampleDuration = duration,
                    ExpectedFramesPerSecond = body.ExpectedFps is { } ef && ef > 0 ? ef : 30.0,
                    DropoutThresholdMs = body.DropoutThresholdMs is { } th && th > 0 ? th : null,
                    StreamCandidatesJsonPath = string.IsNullOrWhiteSpace(body.CandidatesConfigPath)
                        ? null
                        : Path.GetFullPath(body.CandidatesConfigPath.Trim()),
                    LogicalDeviceId = string.IsNullOrWhiteSpace(body.LogicalDeviceId) ? "KY-UFO-API-LIVE" : body.LogicalDeviceId.Trim(),
                    CsvOutputPath = csvLive,
                };

                try
                {
                    var analyzer = new LiveStreamAnalyzer();
                    var outcome = await analyzer.RunAsync(opts, cancellationToken).ConfigureAwait(false);
                    if (outcome is null)
                    {
                        return Results.Json(
                            new
                            {
                                message =
                                    "No stream found. Connect to your drone WiFi, check candidates JSON, or pass an explicit endpoint.",
                            },
                            statusCode: StatusCodes.Status404NotFound);
                    }

                    store.RecordCompletedSession(outcome.Analysis, outcome.SessionTelemetry, "live_stream", outcome.ExportedCsvPath);
                    return Results.Ok(
                        new
                        {
                            sessionId = outcome.Analysis.Session.SessionId,
                            endpointUsed = outcome.EndpointUsed.ToString(),
                            discoveryUsed = outcome.UsedCandidateDiscovery,
                            telemetry = outcome.SessionTelemetry,
                            csvExportPath = outcome.ExportedCsvPath,
                        });
                }
                catch (InvalidOperationException ex)
                {
                    return Results.BadRequest(new { message = ex.Message });
                }
                catch (DllNotFoundException ex)
                {
                    return Results.Problem(
                        title: "OpenCV runtime missing",
                        detail: ex.Message,
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }
            });
    }
}
