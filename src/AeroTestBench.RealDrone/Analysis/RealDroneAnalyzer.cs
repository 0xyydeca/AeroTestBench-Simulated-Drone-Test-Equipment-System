using AeroTestBench.RealDrone.Metrics;
using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Video;

namespace AeroTestBench.RealDrone.Analysis;

/// <summary>
/// High-level **observation** pipeline: read frames from disk, decode local MP4/MOV clips with OpenCV,
/// optionally fall back to FFmpeg PNG extract, compute stream-quality metrics, and return a
/// <see cref="RealDroneAnalysisResult"/> for CSV export or comparison. **No** flight-control commands.
/// </summary>
public sealed class RealDroneAnalyzer
{
    /// <summary>Reused across runs; safe for concurrent reads if each call uses its own cancellation token.</summary>
    public VideoMetadataReader MetadataReader { get; init; } = new();

    public StreamQualityAnalyzer StreamQualityAnalyzer { get; init; } = new();

    /// <summary>
    /// Primary path for KY UFO / phone recordings: **OpenCV** decodes the file; metadata comes from ffprobe + OpenCV probe.
    /// </summary>
    public async Task<RealDroneAnalysisResult> AnalyzeLocalVideoFileAsync(
        string videoFilePath,
        string logicalDeviceId,
        RecordedVideoReaderOptions? readOptions = null,
        int? maxFrames = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalDeviceId);

        readOptions ??= new RecordedVideoReaderOptions();

        var fileMeta = await MetadataReader.TryReadCompleteAsync(videoFilePath, cancellationToken).ConfigureAwait(false);
        var nominal = fileMeta?.ResolveNominalFpsHint() ?? 30.0;

        await using var reader = await RecordedVideoReader.OpenLocalVideoFileAsync(
                videoFilePath,
                readOptions,
                nominalFpsHintFromMetadata: nominal,
                cancellationToken)
            .ConfigureAwait(false);

        return await AnalyzeReaderAsync(
                reader,
                logicalDeviceId,
                maxFrames,
                fileMeta,
                primarySourcePath: videoFilePath,
                sourceDescription: "opencv-local-video",
                nominalFpsForAnalysis: nominal,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Analyze a folder of pre-exported frames (no video decode).</summary>
    public async Task<RealDroneAnalysisResult> AnalyzeRecordedImageFolderAsync(
        RecordedImageSequenceOptions imageOptions,
        string logicalDeviceId,
        int? maxFrames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imageOptions);
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalDeviceId);

        await using var reader = RecordedVideoReader.FromImageFolder(imageOptions);
        var nominal = imageOptions.NominalFramesPerSecondHint;
        return await AnalyzeReaderAsync(
                reader,
                logicalDeviceId,
                maxFrames,
                fileMetadata: null,
                primarySourcePath: imageOptions.DirectoryPath,
                sourceDescription: "image-folder",
                nominalFpsForAnalysis: nominal,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Legacy path: FFmpeg explodes the clip to PNGs (needs <c>ffmpeg</c> on PATH). Prefer <see cref="AnalyzeLocalVideoFileAsync"/> for normal MP4/MOV files.
    /// </summary>
    public async Task<RealDroneAnalysisResult> AnalyzeRecordedVideoFileAsync(
        string videoFilePath,
        string logicalDeviceId,
        RecordedVideoReaderOptions readOptions,
        int? maxFrames,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalDeviceId);
        ArgumentNullException.ThrowIfNull(readOptions);

        var fileMeta = await MetadataReader.TryReadCompleteAsync(videoFilePath, cancellationToken).ConfigureAwait(false);
        var nominal = fileMeta?.ResolveNominalFpsHint() ?? readOptions.MaxFramesPerSecond;

        await using var reader = await RecordedVideoReader.FromVideoFileAsync(videoFilePath, readOptions, cancellationToken)
            .ConfigureAwait(false);

        return await AnalyzeReaderAsync(
                reader,
                logicalDeviceId,
                maxFrames,
                fileMeta,
                primarySourcePath: videoFilePath,
                sourceDescription: "ffmpeg-png-extract",
                nominalFpsForAnalysis: nominal,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<RealDroneAnalysisResult> AnalyzeReaderAsync(
        RecordedVideoReader reader,
        string logicalDeviceId,
        int? maxFrames,
        VideoFileMetadata? fileMetadata,
        string? primarySourcePath,
        string sourceDescription,
        double nominalFpsForAnalysis,
        CancellationToken cancellationToken)
    {
        var raw = new List<VideoFrameMetric>();
        await foreach (var f in reader.ReadFramesAsync(cancellationToken).ConfigureAwait(false))
        {
            raw.Add(f);
            if (maxFrames is { } cap && raw.Count >= cap)
                break;
        }

        var effectiveMeta = MergeMetadata(reader, fileMetadata, primarySourcePath);

        var (enriched, summary) = StreamQualityAnalyzer.Analyze(
            raw,
            nominalFpsForAnalysis,
            effectiveMeta?.WidthPixels,
            effectiveMeta?.HeightPixels,
            effectiveMeta?.ContainerDuration);

        var telemetry = enriched
            .Select(fm => RealDroneFrameTelemetry.FromVideoFrameMetric(logicalDeviceId, fm))
            .ToList();

        var session = new RealDroneSession(
            SessionId: Guid.NewGuid(),
            SourceDescription: sourceDescription,
            SourceFilePath: primarySourcePath,
            StartedAtUtc: DateTimeOffset.UtcNow,
            NominalFramesPerSecondHint: nominalFpsForAnalysis);

        var longestDrop = StreamQualityScoreCalculator.LongestSuspectedDropoutGapMs(enriched);
        var score = StreamQualityScoreCalculator.ComputeScore(summary, nominalFpsForAnalysis, longestDrop);

        return new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = enriched,
            StreamQuality = summary,
            TelemetryTimeline = telemetry,
            FileMetadata = effectiveMeta,
            LongestSuspectedDropoutGapMs = longestDrop,
            StreamQualityScore = score,
        };
    }

    /// <summary>Fills missing width/height/frame counts from the live <see cref="RecordedVideoReader"/> handle.</summary>
    private static VideoFileMetadata? MergeMetadata(
        RecordedVideoReader reader,
        VideoFileMetadata? meta,
        string? primarySourcePath)
    {
        var path = primarySourcePath is not null ? Path.GetFullPath(primarySourcePath) : meta?.FilePath;

        if (meta is null)
        {
            if (reader.VideoWidthPixels is null || reader.VideoHeightPixels is null)
                return null;

            return new VideoFileMetadata(
                FilePath: path,
                WidthPixels: reader.VideoWidthPixels,
                HeightPixels: reader.VideoHeightPixels,
                DurationSeconds: null,
                ReportedAverageFrameRate: reader.ContainerReportedFps,
                EstimatedFpsFromContent: reader.ContainerReportedFps is > 1e-3 ? reader.ContainerReportedFps : null,
                TotalFrameCount: reader.EstimatedTotalFrameCount);
        }

        return new VideoFileMetadata(
            FilePath: meta.FilePath ?? path,
            WidthPixels: meta.WidthPixels ?? reader.VideoWidthPixels,
            HeightPixels: meta.HeightPixels ?? reader.VideoHeightPixels,
            DurationSeconds: meta.DurationSeconds,
            ReportedAverageFrameRate: meta.ReportedAverageFrameRate ?? reader.ContainerReportedFps,
            EstimatedFpsFromContent: meta.EstimatedFpsFromContent
                ?? (reader.ContainerReportedFps is > 1e-3 ? reader.ContainerReportedFps : null),
            TotalFrameCount: meta.TotalFrameCount ?? reader.EstimatedTotalFrameCount);
    }
}
