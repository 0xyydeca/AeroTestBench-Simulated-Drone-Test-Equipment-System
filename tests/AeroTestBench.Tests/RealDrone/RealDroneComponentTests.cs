using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Analysis;
using AeroTestBench.RealDrone.Metrics;
using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Telemetry;
using AeroTestBench.RealDrone.Video;
using System.Globalization;

namespace AeroTestBench.Tests.RealDrone;

public sealed class RealDroneComponentTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task VideoMetadataReader_returns_null_for_blank_path(string path)
    {
        var reader = new VideoMetadataReader();
        var meta = await reader.TryReadCompleteAsync(path, CancellationToken.None);
        Assert.Null(meta);
    }

    [Fact]
    public async Task VideoMetadataReader_returns_null_for_missing_file()
    {
        var missing = Path.Combine(Path.GetTempPath(), "aerotb_missing_video_" + Guid.NewGuid().ToString("N") + ".mp4");
        Assert.False(File.Exists(missing));
        var reader = new VideoMetadataReader();
        var meta = await reader.TryReadCompleteAsync(missing, CancellationToken.None);
        Assert.Null(meta);
    }

    [Fact]
    public async Task VideoMetadataReader_reads_valid_sample_when_ffmpeg_fixture_exists()
    {
        if (!RealDroneVideoFixture.TryCreateMinimalMp4(out var videoPath))
            return;

        try
        {
            var reader = new VideoMetadataReader();
            var meta = await reader.TryReadCompleteAsync(videoPath, CancellationToken.None);
            Assert.NotNull(meta);
            Assert.True(meta.WidthPixels > 0 && meta.HeightPixels > 0);
            Assert.True(meta.DurationSeconds is > 0 || meta.TotalFrameCount is > 0 || meta.EstimatedFpsFromContent is > 1e-3);
        }
        finally
        {
            RealDroneVideoFixture.TryDelete(videoPath);
        }
    }

    [Fact]
    public void FrameRateCalculator_mean_fps_matches_uniform_gap()
    {
        var gaps = Enumerable.Repeat(40.0, 10).ToList();
        var fps = FrameRateCalculator.MeanFpsFromInterFrameGapsMs(gaps);
        Assert.Equal(25.0, fps, precision: 6);
    }

    [Fact]
    public void FrameRateCalculator_estimated_fps_from_frame_count_matches_formula()
    {
        var fps = FrameRateCalculator.EstimatedFpsFromFrameCountAndDuration(250, 10.0);
        Assert.Equal(25.0, fps, precision: 6);
    }

    [Fact]
    public void DropoutDetector_flags_large_inter_frame_gap()
    {
        var d = new DropoutDetector();
        Assert.False(d.IsSuspectedDropout(33.0, nominalFramesPerSecond: 30.0));
        Assert.True(d.IsSuspectedDropout(200.0, nominalFramesPerSecond: 30.0));
    }

    [Fact]
    public void StreamQualityAnalyzer_reports_stable_cadence_for_even_spacing()
    {
        var t0 = DateTimeOffset.Parse("2026-06-01T10:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var frames = Enumerable.Range(0, 20)
            .Select(i => new VideoFrameMetric(i, t0.AddMilliseconds(i * 33.0), null, null, false, 0, i * 33.0))
            .ToList();

        var analyzer = new StreamQualityAnalyzer();
        var (enriched, summary) = analyzer.Analyze(frames, nominalFramesPerSecondHint: 30.0, 640, 480, TimeSpan.FromMilliseconds(19 * 33));

        Assert.Equal(20, summary.FrameCount);
        Assert.Equal(0, summary.SuspectedDropoutCount);
        Assert.True(summary.MeanFps > 25 && summary.MeanFps < 35);
        var longest = StreamQualityScoreCalculator.LongestSuspectedDropoutGapMs(enriched);
        var score = StreamQualityScoreCalculator.ComputeScore(summary, 30.0, longest);
        Assert.True(score >= 60);
    }

    [Fact]
    public void StreamQualityAnalyzer_reports_low_mean_fps_for_sparse_frames()
    {
        var t0 = DateTimeOffset.Parse("2026-06-01T10:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var frames = new[]
        {
            new VideoFrameMetric(0, t0, null, null, false, 0, 0),
            new VideoFrameMetric(1, t0.AddMilliseconds(200), null, null, false, 0, 200),
            new VideoFrameMetric(2, t0.AddMilliseconds(400), null, null, false, 0, 400),
        };

        var analyzer = new StreamQualityAnalyzer();
        var (_, summary) = analyzer.Analyze(frames, nominalFramesPerSecondHint: 30.0);

        Assert.True(summary.MeanFps < 12.0);
    }

    [Fact]
    public void Mapper_warns_when_stream_quality_pipeline_shows_low_observed_fps()
    {
        var t0 = DateTimeOffset.Parse("2026-06-01T11:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var frames = new[]
        {
            new VideoFrameMetric(0, t0, null, null, false, 0, 0),
            new VideoFrameMetric(1, t0.AddMilliseconds(200), null, null, false, 0, 200),
            new VideoFrameMetric(2, t0.AddMilliseconds(400), null, null, false, 0, 400),
        };
        var analyzer = new StreamQualityAnalyzer();
        var (enriched, summary) = analyzer.Analyze(frames, nominalFramesPerSecondHint: 30.0);
        var longest = StreamQualityScoreCalculator.LongestSuspectedDropoutGapMs(enriched);
        var score = StreamQualityScoreCalculator.ComputeScore(summary, 30.0, longest);

        var session = new RealDroneSession(
            Guid.Parse("00000000-0000-0000-0000-0000000000CC"),
            "opencv-local-video",
            "/sparse.mp4",
            t0,
            NominalFramesPerSecondHint: 30);
        var meta = new VideoFileMetadata("/sparse.mp4", 640, 480, 2, 30, summary.MeanFps, 3);
        var result = new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = enriched,
            StreamQuality = summary,
            TelemetryTimeline = Array.Empty<RealDroneFrameTelemetry>(),
            FileMetadata = meta,
            LongestSuspectedDropoutGapMs = longest,
            StreamQualityScore = score,
        };

        var row = new RealDroneTelemetryMapper().MapToSessionTelemetry(result);
        Assert.Equal(RealDroneConnectionStatus.Warn, row.ConnectionStatus);
    }

    [Fact]
    public void RealDroneTelemetryMapper_returns_fail_when_no_frames_decoded()
    {
        var session = new RealDroneSession(
            Guid.Parse("00000000-0000-0000-0000-000000000099"),
            "test",
            "/broken.mp4",
            DateTimeOffset.UtcNow,
            30);
        var emptyQ = new StreamQualityMetric(0, 0, 0, 0, 0, TimeSpan.Zero, null, null, null);
        var result = new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = Array.Empty<VideoFrameMetric>(),
            StreamQuality = emptyQ,
            TelemetryTimeline = Array.Empty<RealDroneFrameTelemetry>(),
            FileMetadata = null,
            LongestSuspectedDropoutGapMs = 0,
            StreamQualityScore = 0,
        };

        var row = new RealDroneTelemetryMapper().MapToSessionTelemetry(result);
        Assert.Equal(RealDroneConnectionStatus.Fail, row.ConnectionStatus);
        Assert.Contains("No frames", row.Notes ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RealDroneTelemetryMapper_maps_pass_for_smooth_stream_and_populates_fields()
    {
        var session = new RealDroneSession(
            Guid.Parse("00000000-0000-0000-0000-0000000000AA"),
            "opencv-local-video",
            "/data/session.mp4",
            DateTimeOffset.Parse("2026-06-01T12:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            NominalFramesPerSecondHint: 30);
        var q = new StreamQualityMetric(
            MeanInterFrameMs: 33.3,
            MeanFps: 30.0,
            P95InterFrameMs: 35,
            SuspectedDropoutCount: 0,
            FrameCount: 30,
            AnalysisWallDuration: TimeSpan.FromSeconds(1),
            VideoWidthPixels: 1280,
            VideoHeightPixels: 720,
            ContainerDuration: TimeSpan.FromSeconds(1));
        var meta = new VideoFileMetadata(
            FilePath: "/data/session.mp4",
            WidthPixels: 1280,
            HeightPixels: 720,
            DurationSeconds: 1,
            ReportedAverageFrameRate: 30,
            EstimatedFpsFromContent: 30,
            TotalFrameCount: 30);
        var result = new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = new[] { new VideoFrameMetric(0, DateTimeOffset.UtcNow, null, 33, false, 30, null) },
            StreamQuality = q,
            TelemetryTimeline = Array.Empty<RealDroneFrameTelemetry>(),
            FileMetadata = meta,
            LongestSuspectedDropoutGapMs = 0,
            StreamQualityScore = 88,
        };

        var mapper = new RealDroneTelemetryMapper();
        var row = mapper.MapToSessionTelemetry(result);
        var events = mapper.MapToEvents(result);

        Assert.Equal(RealDroneConnectionStatus.Pass, row.ConnectionStatus);
        Assert.Equal(session.SessionId, row.SessionId);
        Assert.Equal(RealDroneTelemetry.KyUfoF2000RealDroneSource, row.Source);
        Assert.Equal(0, row.DropoutCount);
        Assert.Equal(0, row.LongestDropoutMs);
        Assert.Equal(1280, row.ResolutionWidth);
        Assert.Equal(720, row.ResolutionHeight);
        Assert.Equal(88, row.StreamQualityScore);
        Assert.NotNull(row.EstimatedFps);
        Assert.Single(events);
        Assert.Equal(row.SessionId, events[0].SessionId);
        Assert.Equal(row.ConnectionStatus, events[0].ConnectionStatus);
    }

    [Fact]
    public void SimulationComparisonService_BuildRealVsSimComparisonReport_computes_metric_differences()
    {
        var session = new RealDroneSession(
            Guid.Parse("00000000-0000-0000-0000-0000000000BB"),
            "opencv-local-video",
            "/r.mp4",
            DateTimeOffset.UtcNow,
            30);
        var realQ = new StreamQualityMetric(
            MeanInterFrameMs: 40,
            MeanFps: 25.0,
            P95InterFrameMs: 45,
            SuspectedDropoutCount: 2,
            FrameCount: 50,
            AnalysisWallDuration: TimeSpan.FromSeconds(2),
            VideoWidthPixels: 640,
            VideoHeightPixels: 480,
            ContainerDuration: TimeSpan.FromSeconds(2));
        var realMeta = new VideoFileMetadata("/r.mp4", 640, 480, 2, 25, 25, 50);
        var realAnalysis = new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = Array.Empty<VideoFrameMetric>(),
            StreamQuality = realQ,
            TelemetryTimeline = Array.Empty<RealDroneFrameTelemetry>(),
            FileMetadata = realMeta,
            LongestSuspectedDropoutGapMs = 80,
            StreamQualityScore = 75,
        };

        var t0 = DateTimeOffset.Parse("2026-06-01T14:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var sim = new List<TelemetryFrame>();
        for (var i = 0; i < 21; i++)
            sim.Add(new TelemetryFrame(i, t0.AddMilliseconds(i * 50), "SIM", 90, 25, 10, 1, 0, 0, 1000, FaultType.None));

        var report = new SimulationComparisonService().BuildRealVsSimComparisonReport(
            realAnalysis,
            sim,
            new RealVsSimComparisonOptions { SimulatedNominalTelemetryHz = 20.0 });

        Assert.Equal(session.SessionId, report.SessionId);
        Assert.NotNull(report.RealFps);
        Assert.NotNull(report.SimulatedFps);
        Assert.NotNull(report.FpsDifference);
        Assert.Equal(realQ.SuspectedDropoutCount - report.SimulatedDropoutCount, report.DropoutDifference);
        Assert.Contains("real", report.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(report.RecommendedModelAdjustments));
    }
}
