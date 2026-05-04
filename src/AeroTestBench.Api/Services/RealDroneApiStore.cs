using AeroTestBench.Api.Models;
using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Analysis;
using AeroTestBench.RealDrone.Export;
using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Stream;
using AeroTestBench.RealDrone.Telemetry;
using AeroTestBench.RealDrone.Video;

namespace AeroTestBench.Api.Services;

/// <summary>Thread-safe in-memory store for real-drone analysis results surfaced by the REST API.</summary>
public sealed class RealDroneApiStore
{
    private const int MaxSessions = 200;

    private readonly object _sync = new();
    private RealDroneTelemetry? _latest;
    private string? _latestConnectionMode;
    private string? _latestCsvExportPath;
    private readonly List<RealDroneSessionSummaryResponse> _sessions = new();
    private readonly Dictionary<Guid, RealDroneAnalysisDetailResponse> _details = new();

    public IReadOnlyList<RealDroneSessionSummaryResponse> GetSessionSummaries()
    {
        lock (_sync)
            return _sessions.OrderByDescending(s => s.CompletedAtUtc).ToArray();
    }

    public RealDroneLatestResponse GetLatestTelemetryResponse()
    {
        lock (_sync)
        {
            if (_latest is null)
            {
                return new RealDroneLatestResponse
                {
                    Available = false,
                    Message = "No real-drone session has been analyzed yet. Use POST /real-drone/analyze-video or analyze-live-stream.",
                    Telemetry = null,
                    ConnectionMode = null,
                    CsvExportPath = null,
                };
            }

            return new RealDroneLatestResponse
            {
                Available = true,
                Message = null,
                Telemetry = _latest,
                ConnectionMode = _latestConnectionMode,
                CsvExportPath = _latestCsvExportPath,
            };
        }
    }

    public RealDroneAnalysisDetailResponse? GetAnalysisDetail(Guid sessionId)
    {
        lock (_sync)
            return _details.TryGetValue(sessionId, out var d) ? d : null;
    }

    public void RecordCompletedSession(
        RealDroneAnalysisResult analysis,
        RealDroneTelemetry telemetry,
        string connectionMode,
        string? csvExportPath)
    {
        var sessionId = analysis.Session.SessionId;
        var q = analysis.StreamQuality;
        var m = analysis.FileMetadata;

        var summary = new RealDroneSessionSummaryResponse
        {
            SessionId = sessionId,
            CompletedAtUtc = DateTimeOffset.UtcNow,
            ConnectionMode = connectionMode,
            SourceProduct = "KY UFO / F2000",
            EstimatedFps = m?.EstimatedFpsFromContent ?? (q.MeanFps > 1e-6 ? q.MeanFps : null),
            ResolutionWidth = m?.WidthPixels ?? q.VideoWidthPixels,
            ResolutionHeight = m?.HeightPixels ?? q.VideoHeightPixels,
            DropoutCount = q.SuspectedDropoutCount,
            LongestDropoutMs = analysis.LongestSuspectedDropoutGapMs,
            StreamQualityScore = analysis.StreamQualityScore,
            ConnectionStatus = telemetry.ConnectionStatus,
            CsvExportPath = csvExportPath,
        };

        var detail = new RealDroneAnalysisDetailResponse
        {
            SessionId = sessionId,
            ConnectionMode = connectionMode,
            SourceProduct = "KY UFO / F2000",
            Telemetry = telemetry,
            CsvExportPath = csvExportPath,
            SourceDescription = analysis.Session.SourceDescription,
            SourceFilePathOrUrl = analysis.Session.SourceFilePath,
            AnalyzedFrameCount = q.FrameCount,
            MeanObservedFps = q.MeanFps,
            MeanInterFrameMs = q.MeanInterFrameMs,
            P95InterFrameMs = q.P95InterFrameMs,
            AnalysisWallDuration = q.AnalysisWallDuration,
        };

        lock (_sync)
        {
            _latest = telemetry;
            _latestConnectionMode = connectionMode;
            _latestCsvExportPath = csvExportPath;
            _sessions.Insert(0, summary);
            while (_sessions.Count > MaxSessions)
                _sessions.RemoveAt(_sessions.Count - 1);
            _details[sessionId] = detail;
        }
    }
}
