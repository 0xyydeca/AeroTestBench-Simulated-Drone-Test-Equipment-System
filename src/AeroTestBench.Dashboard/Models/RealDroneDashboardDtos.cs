using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Dashboard.Models;

public sealed class RealDroneLatestWrapperDto
{
    public bool Available { get; set; }

    public string? Message { get; set; }

    public RealDroneTelemetry? Telemetry { get; set; }

    public string? ConnectionMode { get; set; }

    public string? CsvExportPath { get; set; }
}

public sealed class RealDroneSessionSummaryDashboardDto
{
    public Guid SessionId { get; set; }

    public DateTimeOffset CompletedAtUtc { get; set; }

    public string ConnectionMode { get; set; } = "";

    public string SourceProduct { get; set; } = "";

    public double? EstimatedFps { get; set; }

    public int? ResolutionWidth { get; set; }

    public int? ResolutionHeight { get; set; }

    public int DropoutCount { get; set; }

    public double LongestDropoutMs { get; set; }

    public int StreamQualityScore { get; set; }

    public RealDroneConnectionStatus ConnectionStatus { get; set; }

    public string? CsvExportPath { get; set; }

    public override string ToString() =>
        $"{SessionId:D} — {ConnectionMode} @ {CompletedAtUtc:yyyy-MM-dd HH:mm}Z";
}

public sealed class RealDroneAnalysisDetailDashboardDto
{
    public Guid SessionId { get; set; }

    public string ConnectionMode { get; set; } = "";

    public string SourceProduct { get; set; } = "";

    public RealDroneTelemetry? Telemetry { get; set; }

    public string? CsvExportPath { get; set; }

    public string? SourceDescription { get; set; }

    public string? SourceFilePathOrUrl { get; set; }

    public int AnalyzedFrameCount { get; set; }

    public double MeanObservedFps { get; set; }

    public double MeanInterFrameMs { get; set; }

    public double P95InterFrameMs { get; set; }

    public TimeSpan AnalysisWallDuration { get; set; }
}

public sealed class RealDroneAnalyzeVideoResponseDto
{
    public Guid SessionId { get; set; }

    public RealDroneTelemetry? Telemetry { get; set; }

    public string? CsvExportPath { get; set; }
}
