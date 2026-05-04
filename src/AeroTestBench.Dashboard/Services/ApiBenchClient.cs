using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AeroTestBench.Dashboard.Models;

namespace AeroTestBench.Dashboard.Services;

/// <summary>
/// Small HTTP client for talking to <b>AeroTestBench.Api</b> from the WPF dashboard.
/// </summary>
/// <remarks>
/// <para><b>How this fits the system (beginner view)</b></para>
/// <list type="bullet">
/// <item>The <b>device simulator</b> sends UDP telemetry to the <b>test station</b>, not directly to this dashboard.</item>
/// <item>The <b>REST API</b> sits in the middle for supervisors: it exposes JSON over HTTP (<c>GET /telemetry/latest</c>, etc.).</item>
/// <item>What you see as “latest telemetry” in the API is whatever the API process has in memory—often <b>demo seed data</b>,
/// or samples pushed via <c>POST /ingest/telemetry</c> if you bridge the bench to the API.</item>
/// <item>When you click <b>START</b> / <b>STOP</b> / fault buttons, we call <c>POST /commands</c>. The API opens a short
/// <b>TCP</b> connection to the <b>device simulator</b> and sends the same text commands an operator would type—then returns the device’s text reply as JSON.</item>
/// </list>
/// </remarks>
public sealed class ApiBenchClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly HttpClient _longTimeoutHttp;

    /// <summary>Serializer settings aligned with ASP.NET Core’s default JSON (camelCase + string enums).</summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiBenchClient(string baseUrl)
    {
        // BaseAddress must end with '/' so relative paths like "telemetry/latest" resolve correctly.
        var normalized = baseUrl.TrimEnd('/') + "/";
        var baseUri = new Uri(normalized, UriKind.Absolute);
        _http = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(30) };
        _longTimeoutHttp = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromMinutes(45) };
    }

    /// <summary>HTTP GET <c>/telemetry/latest</c> — reads the API’s cached latest frame (may be null if none yet).</summary>
    public async Task<TelemetryLatestDto?> GetLatestTelemetryAsync(CancellationToken cancellationToken = default)
    {
        // GetFromJsonAsync uses System.Text.Json; we pass JsonOptions so FaultType / TestOutcome deserialize like the API emits.
        return await _http.GetFromJsonAsync<TelemetryLatestDto>("telemetry/latest", JsonOptions, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>HTTP GET <c>/status</c> — quick health / counts for the header row.</summary>
    public async Task<SystemStatusDto?> GetStatusAsync(CancellationToken cancellationToken = default) =>
        await _http.GetFromJsonAsync<SystemStatusDto>("status", JsonOptions, cancellationToken).ConfigureAwait(false);

    /// <summary>HTTP GET <c>/test-results</c> — used to show the most recent PASS/FAIL from the bench store mirrored in the API.</summary>
    public async Task<TestResultsDto?> GetTestResultsAsync(CancellationToken cancellationToken = default) =>
        await _http.GetFromJsonAsync<TestResultsDto>("test-results", JsonOptions, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// HTTP POST <c>/commands</c> with a JSON body. The API validates the verb, forwards the line to the device over TCP,
    /// and returns <see cref="CommandResponseDto"/> on success.
    /// </summary>
    public async Task<(bool Ok, CommandResponseDto? Response, string? ErrorDetail)> PostCommandAsync(
        string command,
        string? argument = null,
        CancellationToken cancellationToken = default)
    {
        var body = new CommandRequestDto { Command = command, Argument = argument };
        using var response = await _http.PostAsJsonAsync("commands", body, JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
        {
            var dto = await response.Content.ReadFromJsonAsync<CommandResponseDto>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            return (true, dto, null);
        }

        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return (false, null, $"{(int)response.StatusCode}: {text}");
    }

    /// <summary>HTTP GET <c>/health</c> — lightweight probe to see if the API is up before a full refresh.</summary>
    public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var r = await _http.GetAsync("health", cancellationToken).ConfigureAwait(false);
            return r.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<RealDroneLatestWrapperDto?> GetRealDroneLatestAsync(CancellationToken cancellationToken = default) =>
        await _http.GetFromJsonAsync<RealDroneLatestWrapperDto>("real-drone/latest", JsonOptions, cancellationToken)
            .ConfigureAwait(false);

    public async Task<List<RealDroneSessionSummaryDashboardDto>?> GetRealDroneSessionsAsync(
        CancellationToken cancellationToken = default) =>
        await _http.GetFromJsonAsync<List<RealDroneSessionSummaryDashboardDto>>("real-drone/sessions", JsonOptions, cancellationToken)
            .ConfigureAwait(false);

    public async Task<RealDroneAnalysisDetailDashboardDto?> GetRealDroneAnalysisAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default) =>
        await _http.GetFromJsonAsync<RealDroneAnalysisDetailDashboardDto>(
                $"real-drone/analysis/{sessionId:D}",
                JsonOptions,
                cancellationToken)
            .ConfigureAwait(false);

    public async Task<(bool Ok, RealDroneAnalyzeVideoResponseDto? Body, string? Error)> PostRealDroneAnalyzeVideoAsync(
        string videoFilePath,
        string? deviceId = null,
        int? maxFrames = null,
        string? csvOutputPath = null,
        CancellationToken cancellationToken = default)
    {
        var body = new
        {
            videoFilePath,
            deviceId,
            maxFrames,
            csvOutputPath,
        };
        using var response = await _longTimeoutHttp.PostAsJsonAsync("real-drone/analyze-video", body, JsonOptions, cancellationToken)
            .ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            var dto = await response.Content.ReadFromJsonAsync<RealDroneAnalyzeVideoResponseDto>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            return (true, dto, null);
        }

        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return (false, null, $"{(int)response.StatusCode}: {text}");
    }

    public async Task<(bool Ok, string? JsonBody, string? Error)> PostRealDroneProbeLiveStreamAsync(
        string? candidatesConfigPath = null,
        bool tryAll = false,
        CancellationToken cancellationToken = default)
    {
        var body = new { candidatesConfigPath, tryAll };
        using var response = await _longTimeoutHttp.PostAsJsonAsync("real-drone/probe-live-stream", body, JsonOptions, cancellationToken)
            .ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return response.IsSuccessStatusCode ? (true, text, null) : (false, null, $"{(int)response.StatusCode}: {text}");
    }

    public async Task<(bool Ok, string? JsonBody, string? Error)> PostRealDroneAnalyzeLiveStreamAsync(
        string? endpoint = null,
        double? durationSeconds = null,
        double? expectedFps = null,
        double? dropoutThresholdMs = null,
        string? candidatesConfigPath = null,
        string? logicalDeviceId = null,
        string? csvOutputPath = null,
        CancellationToken cancellationToken = default)
    {
        var body = new
        {
            endpoint,
            durationSeconds,
            expectedFps,
            dropoutThresholdMs,
            candidatesConfigPath,
            logicalDeviceId,
            csvOutputPath,
        };
        using var response = await _longTimeoutHttp.PostAsJsonAsync("real-drone/analyze-live-stream", body, JsonOptions, cancellationToken)
            .ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return response.IsSuccessStatusCode ? (true, text, null) : (false, null, $"{(int)response.StatusCode}: {text}");
    }

    public void Dispose()
    {
        _http.Dispose();
        _longTimeoutHttp.Dispose();
    }
}
