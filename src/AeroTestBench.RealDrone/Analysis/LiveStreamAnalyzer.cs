using System.Diagnostics;
using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Export;
using AeroTestBench.RealDrone.Metrics;
using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Stream;
using AeroTestBench.RealDrone.Telemetry;
using AeroTestBench.RealDrone.Video;
using OpenCvSharp;

namespace AeroTestBench.RealDrone.Analysis;

/// <summary>
/// Connects to a **local** drone-style stream (URL you supply or discover via <see cref="LiveStreamProbe"/>),
/// reads frames for a bounded time, and reuses the same quality pipeline as recorded video analysis.
/// Tolerates temporary read stalls without throwing; use <see cref="RealDroneAnalysisResult.StreamQuality"/> for counts.
/// </summary>
public sealed class LiveStreamAnalyzer
{
    public LiveStreamProbe DiscoveryProbe { get; init; } = new();

    /// <summary>
    /// When <see cref="LiveStreamAnalyzerOptions.Endpoint"/> is null, probes candidates (first success only).
    /// Returns <see langword="null"/> only when discovery is needed but no working stream is found (or candidates file is missing).
    /// </summary>
    public async Task<LiveStreamAnalysisOutcome?> RunAsync(LiveStreamAnalyzerOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        Uri endpoint;
        var usedDiscovery = false;

        if (options.Endpoint is not null)
        {
            endpoint = options.Endpoint;
            if (!RealDroneStreamEndpointPolicy.IsPermitted(endpoint, out var deny))
                throw new InvalidOperationException(deny ?? "Endpoint is not permitted by local-network policy.");
        }
        else
        {
            var path = options.StreamCandidatesJsonPath ?? LiveStreamProbe.TryResolveDefaultCandidatesPath();
            if (string.IsNullOrWhiteSpace(path))
                return null;

            RealDroneStreamCandidatesDocument doc;
            try
            {
                doc = LiveStreamProbe.LoadCandidatesFromJson(path);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Could not read stream candidates file '{Path.GetFullPath(path)}'. Fix the path, JSON syntax, or set AEROTB_REAL_DRONE_STREAM_CANDIDATES. ({ex.Message})",
                    ex);
            }

            var probeResults = await DiscoveryProbe.ProbeCandidatesAsync(doc.Candidates, tryAll: false, cancellationToken)
                .ConfigureAwait(false);
            var first = probeResults.FirstOrDefault(static r => r.Succeeded);
            if (first is null)
                return null;

            endpoint = first.Endpoint;
            usedDiscovery = true;
        }

        var analyzer = CreateQualityAnalyzer(options);
        var analysis = await Task.Run(
                () => CaptureAndAnalyze(endpoint, options, analyzer, cancellationToken),
                cancellationToken)
            .ConfigureAwait(false);

        var telemetry = new RealDroneTelemetryMapper().MapToSessionTelemetry(analysis);

        string? csvPath = null;
        if (!string.IsNullOrWhiteSpace(options.CsvOutputPath))
        {
            var full = Path.GetFullPath(options.CsvOutputPath.Trim());
            var dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            await new RealDroneCsvExporter { IncludeSummaryPreamble = true }
                .ExportAsync(analysis, full, cancellationToken)
                .ConfigureAwait(false);
            csvPath = full;
        }

        return new LiveStreamAnalysisOutcome
        {
            EndpointUsed = endpoint,
            UsedCandidateDiscovery = usedDiscovery,
            Analysis = analysis,
            SessionTelemetry = telemetry,
            ExportedCsvPath = csvPath,
        };
    }

    private static StreamQualityAnalyzer CreateQualityAnalyzer(LiveStreamAnalyzerOptions options)
    {
        var dropout = options.DropoutThresholdMs is { } ms && ms > 0
            ? new DropoutDetector { AbsoluteMinInterFrameGapMs = ms }
            : new DropoutDetector();

        return new StreamQualityAnalyzer { DropoutDetector = dropout };
    }

    private static RealDroneAnalysisResult CaptureAndAnalyze(
        Uri endpoint,
        LiveStreamAnalyzerOptions options,
        StreamQualityAnalyzer streamQualityAnalyzer,
        CancellationToken cancellationToken)
    {
        var nominal = options.ExpectedFramesPerSecond > 1e-6 ? options.ExpectedFramesPerSecond : 30.0;
        var window = options.SampleDuration > TimeSpan.Zero ? options.SampleDuration : TimeSpan.FromSeconds(30);
        var rawFrames = new List<VideoFrameMetric>();
        var sessionStart = DateTimeOffset.UtcNow;
        var url = endpoint.AbsoluteUri;

        int? capW = null;
        int? capH = null;
        double? capFps = null;

        using (var cap = new VideoCapture(url, VideoCaptureAPIs.FFMPEG))
        {
            if (cap.IsOpened())
            {
                var w = (int)cap.Get(VideoCaptureProperties.FrameWidth);
                var h = (int)cap.Get(VideoCaptureProperties.FrameHeight);
                var fps = cap.Get(VideoCaptureProperties.Fps);
                if (w > 0)
                    capW = w;
                if (h > 0)
                    capH = h;
                if (fps > 1e-3)
                    capFps = fps;

                using var mat = new Mat();
                var sw = Stopwatch.StartNew();
                long index = 0;

                while (sw.Elapsed < window && !cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        if (!cap.Read(mat))
                        {
                            Thread.Sleep(5);
                            continue;
                        }

                        if (mat.Empty())
                        {
                            Thread.Sleep(5);
                            continue;
                        }

                        if (capW is null || capH is null)
                        {
                            var mw = mat.Width;
                            var mh = mat.Height;
                            if (mw > 0)
                                capW = mw;
                            if (mh > 0)
                                capH = mh;
                        }

                        var posMsec = cap.Get(VideoCaptureProperties.PosMsec);
                        double? mediaMs = posMsec >= 0 ? posMsec : null;
                        var now = DateTimeOffset.UtcNow;
                        rawFrames.Add(new VideoFrameMetric(
                            FrameIndex: index++,
                            ReceivedAtUtc: now,
                            SourcePath: url,
                            InterFrameMsSincePrevious: null,
                            SuspectedDropout: false,
                            RollingMeanFpsHz: 0.0,
                            MediaTimestampMsSinceStart: mediaMs));
                    }
                    catch
                    {
                        Thread.Sleep(15);
                    }
                }
            }
        }

        var wallDuration = rawFrames.Count >= 2
            ? rawFrames[^1].ReceivedAtUtc - rawFrames[0].ReceivedAtUtc
            : TimeSpan.Zero;

        var fileMeta = new VideoFileMetadata(
            FilePath: url,
            WidthPixels: capW,
            HeightPixels: capH,
            DurationSeconds: wallDuration.TotalSeconds > 1e-6 ? wallDuration.TotalSeconds : window.TotalSeconds,
            ReportedAverageFrameRate: capFps,
            EstimatedFpsFromContent: null,
            TotalFrameCount: rawFrames.Count);

        var (enriched, summary) = streamQualityAnalyzer.Analyze(
            rawFrames,
            nominal,
            capW,
            capH,
            containerDuration: summaryContainerDuration(rawFrames, wallDuration, window));

        if (enriched.Count > 0 && summary.MeanFps > 1e-6)
        {
            fileMeta = new VideoFileMetadata(
                FilePath: url,
                WidthPixels: capW ?? summary.VideoWidthPixels,
                HeightPixels: capH ?? summary.VideoHeightPixels,
                DurationSeconds: fileMeta.DurationSeconds,
                ReportedAverageFrameRate: capFps ?? fileMeta.ReportedAverageFrameRate,
                EstimatedFpsFromContent: summary.MeanFps,
                TotalFrameCount: enriched.Count);
        }

        var telemetryRows = enriched
            .Select(fm => RealDroneFrameTelemetry.FromVideoFrameMetric(options.LogicalDeviceId, fm))
            .ToList();

        var longest = StreamQualityScoreCalculator.LongestSuspectedDropoutGapMs(enriched);
        var score = StreamQualityScoreCalculator.ComputeScore(summary, nominal, longest);

        var session = new RealDroneSession(
            SessionId: Guid.NewGuid(),
            SourceDescription: "opencv-live-stream",
            SourceFilePath: url,
            StartedAtUtc: sessionStart,
            NominalFramesPerSecondHint: nominal);

        return new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = enriched,
            StreamQuality = summary,
            TelemetryTimeline = telemetryRows,
            FileMetadata = fileMeta,
            LongestSuspectedDropoutGapMs = longest,
            StreamQualityScore = score,
        };
    }

    private static TimeSpan? summaryContainerDuration(
        IReadOnlyList<VideoFrameMetric> raw,
        TimeSpan wallBetweenFirstLast,
        TimeSpan configuredWindow)
    {
        if (raw.Count == 0)
            return configuredWindow;
        if (wallBetweenFirstLast > TimeSpan.FromMilliseconds(1))
            return wallBetweenFirstLast;
        return configuredWindow;
    }
}
