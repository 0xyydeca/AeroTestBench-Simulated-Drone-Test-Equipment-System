using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Api.Models;

/// <summary>POST /real-drone/analyze-video</summary>
public sealed class RealDroneAnalyzeVideoRequestDto
{
    public string VideoFilePath { get; set; } = "";

    public string? DeviceId { get; set; }

    public int? MaxFrames { get; set; }

    /// <summary>When null, CSV is written next to the video as <c>{basename}_api_analysis.csv</c>.</summary>
    public string? CsvOutputPath { get; set; }
}

/// <summary>POST /real-drone/probe-live-stream</summary>
public sealed class RealDroneProbeLiveStreamRequestDto
{
    public string? CandidatesConfigPath { get; set; }

    public bool TryAll { get; set; }
}

/// <summary>POST /real-drone/analyze-live-stream</summary>
public sealed class RealDroneAnalyzeLiveStreamRequestDto
{
    public string? Endpoint { get; set; }

    public double? DurationSeconds { get; set; }

    public double? ExpectedFps { get; set; }

    public double? DropoutThresholdMs { get; set; }

    public string? CandidatesConfigPath { get; set; }

    public string? LogicalDeviceId { get; set; }

    public string? CsvOutputPath { get; set; }
}

/// <summary>Row for GET /real-drone/sessions</summary>
public sealed class RealDroneSessionSummaryResponse
{
    public Guid SessionId { get; init; }

    public DateTimeOffset CompletedAtUtc { get; init; }

    /// <summary><c>recorded_video</c> or <c>live_stream</c>.</summary>
    public string ConnectionMode { get; init; } = "";

    public string SourceProduct { get; init; } = "";

    public double? EstimatedFps { get; init; }

    public int? ResolutionWidth { get; init; }

    public int? ResolutionHeight { get; init; }

    public int DropoutCount { get; init; }

    public double LongestDropoutMs { get; init; }

    public int StreamQualityScore { get; init; }

    public RealDroneConnectionStatus ConnectionStatus { get; init; }

    public string? CsvExportPath { get; init; }
}

/// <summary>GET /real-drone/analysis/{sessionId}</summary>
public sealed class RealDroneAnalysisDetailResponse
{
    public Guid SessionId { get; init; }

    public string ConnectionMode { get; init; } = "";

    public string SourceProduct { get; init; } = "";

    public required RealDroneTelemetry Telemetry { get; init; }

    public string? CsvExportPath { get; init; }

    public string? SourceDescription { get; init; }

    public string? SourceFilePathOrUrl { get; init; }

    public int AnalyzedFrameCount { get; init; }

    public double MeanObservedFps { get; init; }

    public double MeanInterFrameMs { get; init; }

    public double P95InterFrameMs { get; init; }

    public TimeSpan AnalysisWallDuration { get; init; }
}

/// <summary>GET /real-drone/latest wrapper (same pattern as simulated telemetry).</summary>
public sealed class RealDroneLatestResponse
{
    public bool Available { get; init; }

    public string? Message { get; init; }

    public RealDroneTelemetry? Telemetry { get; init; }

    /// <summary><c>recorded_video</c> or <c>live_stream</c> for the most recently completed session.</summary>
    public string? ConnectionMode { get; init; }

    public string? CsvExportPath { get; init; }
}
