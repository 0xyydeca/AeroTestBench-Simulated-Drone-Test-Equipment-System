using System.Globalization;
using System.Text;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Models;
using RealDroneCore = AeroTestBench.Core.Models.RealDroneTelemetry;

namespace AeroTestBench.RealDrone.Telemetry;

/// <summary>
/// Maps a completed <see cref="RealDroneAnalysisResult"/> into <see cref="RealDroneCore"/> session events
/// for the test station and logging. Status rules are intentionally simple heuristics for beginners.
/// </summary>
public sealed class RealDroneTelemetryMapper
{
    /// <summary>Estimated FPS at or below this value contributes to <see cref="RealDroneConnectionStatus.Warn"/>.</summary>
    public double MinimumEstimatedFpsBeforeWarn { get; init; } = 12.0;

    /// <summary>Suspected dropout count at or above this value contributes to <see cref="RealDroneConnectionStatus.Warn"/>.</summary>
    public int MinimumDropoutCountBeforeWarn { get; init; } = 6;

    /// <summary>Scores strictly below this are never <see cref="RealDroneConnectionStatus.Pass"/>.</summary>
    public int MinimumStreamQualityScoreForPass { get; init; } = 60;

    /// <summary>
    /// Produces exactly one session row (timestamp = mapping time). Use <see cref="MapToEvents"/> for a list API.
    /// </summary>
    public RealDroneCore MapToSessionTelemetry(RealDroneAnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.StreamQuality.FrameCount == 0)
        {
            return CreateFailure(
                sessionId: result.Session.SessionId,
                timestampUtc: DateTimeOffset.UtcNow,
                notes: "No frames were decoded — the file may be unreadable, empty, or OpenCV could not decode any samples.");
        }

        var m = result.FileMetadata;
        var q = result.StreamQuality;

        var duration = m?.DurationSeconds ?? q.ContainerDuration?.TotalSeconds;
        var estFps = m?.EstimatedFpsFromContent ?? (q.MeanFps > 1e-6 ? q.MeanFps : null);
        var expectedFps = result.Session.NominalFramesPerSecondHint;

        var status = Classify(
            estimatedFps: estFps,
            dropoutCount: q.SuspectedDropoutCount,
            streamQualityScore: result.StreamQualityScore);

        var notes = BuildNotes(status, estFps, q.SuspectedDropoutCount, result.StreamQualityScore);

        return new RealDroneCore(
            SessionId: result.Session.SessionId,
            TimestampUtc: DateTimeOffset.UtcNow,
            Source: RealDroneCore.KyUfoF2000RealDroneSource,
            VideoDurationSeconds: duration,
            EstimatedFps: estFps,
            ExpectedFps: expectedFps > 1e-6 ? expectedFps : null,
            DropoutCount: q.SuspectedDropoutCount,
            LongestDropoutMs: result.LongestSuspectedDropoutGapMs,
            ResolutionWidth: m?.WidthPixels ?? q.VideoWidthPixels,
            ResolutionHeight: m?.HeightPixels ?? q.VideoHeightPixels,
            StreamQualityScore: result.StreamQualityScore,
            ConnectionStatus: status,
            Notes: notes);
    }

    /// <summary>Returns a single-element list for callers that expect a stream of events.</summary>
    public IReadOnlyList<RealDroneCore> MapToEvents(RealDroneAnalysisResult result) =>
        new[] { MapToSessionTelemetry(result) };

    /// <summary>Builds a <see cref="RealDroneConnectionStatus.Fail"/> row when analysis could not complete.</summary>
    public static RealDroneCore CreateFailure(Guid sessionId, DateTimeOffset timestampUtc, string notes) =>
        new(
            SessionId: sessionId,
            TimestampUtc: timestampUtc,
            Source: RealDroneCore.KyUfoF2000RealDroneSource,
            VideoDurationSeconds: null,
            EstimatedFps: null,
            ExpectedFps: null,
            DropoutCount: 0,
            LongestDropoutMs: 0,
            ResolutionWidth: null,
            ResolutionHeight: null,
            StreamQualityScore: 0,
            ConnectionStatus: RealDroneConnectionStatus.Fail,
            Notes: notes);

    private RealDroneConnectionStatus Classify(double? estimatedFps, int dropoutCount, int streamQualityScore)
    {
        var lowFps = estimatedFps is { } ef && ef < MinimumEstimatedFpsBeforeWarn;
        var highDrop = dropoutCount >= MinimumDropoutCountBeforeWarn;
        var lowScore = streamQualityScore < MinimumStreamQualityScoreForPass;

        if (lowFps || highDrop || lowScore)
            return RealDroneConnectionStatus.Warn;

        return RealDroneConnectionStatus.Pass;
    }

    private static string? BuildNotes(
        RealDroneConnectionStatus status,
        double? estimatedFps,
        int dropoutCount,
        int score)
    {
        if (status == RealDroneConnectionStatus.Pass)
            return "Heuristics: estimated FPS, dropout count, and stream quality score look acceptable for typical lab review.";

        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"Review recommended (status={status}). ");
        if (estimatedFps is { } f && f < 20)
            sb.Append(CultureInfo.InvariantCulture, $"Estimated FPS is low ({f:F2} Hz). ");
        if (dropoutCount > 0)
            sb.Append(CultureInfo.InvariantCulture, $"Suspected dropouts: {dropoutCount}. ");
        sb.Append(CultureInfo.InvariantCulture, $"Stream quality score: {score}/100.");
        return sb.ToString();
    }
}
