using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Analysis;
using AeroTestBench.RealDrone.Metrics;
using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Telemetry;
using AeroTestBench.RealDrone.Video;
using System.Globalization;

namespace AeroTestBench.Tests.RealDrone;

public sealed class RealDroneStreamTests
{
    [Fact]
    public void StreamQualityAnalyzer_detects_large_gap_as_dropout()
    {
        var t0 = DateTimeOffset.Parse("2026-04-30T12:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var frames = new List<VideoFrameMetric>
        {
            new(0, t0, null, null, false, 0),
            new(1, t0.AddMilliseconds(33), null, null, false, 0),
            new(2, t0.AddMilliseconds(66), null, null, false, 0),
            new(3, t0.AddMilliseconds(500), null, null, false, 0),
        };

        var analyzer = new StreamQualityAnalyzer();
        var (_, summary) = analyzer.Analyze(frames, nominalFramesPerSecondHint: 30.0);

        Assert.True(summary.SuspectedDropoutCount >= 1);
        Assert.True(summary.P95InterFrameMs > 33);
    }

    [Fact]
    public async Task RecordedVideoReader_FromImageFolder_yields_all_files_in_order()
    {
        var dir = Directory.CreateTempSubdirectory("aerotb_reldrone_imgseq_");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir.FullName, "frame_000001.png"), "x");
            await File.WriteAllTextAsync(Path.Combine(dir.FullName, "frame_000002.png"), "y");

            await using var reader = RecordedVideoReader.FromImageFolder(
                new RecordedImageSequenceOptions
                {
                    DirectoryPath = dir.FullName,
                    SearchPattern = "frame_*.png",
                    NominalFramesPerSecondHint = 30,
                });

            var list = new List<VideoFrameMetric>();
            await foreach (var f in reader.ReadFramesAsync(CancellationToken.None))
                list.Add(f);

            Assert.Equal(2, list.Count);
            Assert.Equal(0, list[0].FrameIndex);
            Assert.Equal(1, list[1].FrameIndex);
        }
        finally
        {
            try
            {
                dir.Delete(recursive: true);
            }
            catch
            {
                // Temp cleanup best effort.
            }
        }
    }

    [Fact]
    public void SimulationComparisonService_aligns_nearest_neighbors()
    {
        var t0 = DateTimeOffset.Parse("2026-04-30T12:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var sim = new List<TelemetryFrame>
        {
            new(0, t0, "SIM", 90, 25, 10, 5, 0, 0, 0, AeroTestBench.Core.Enums.FaultType.None),
            new(1, t0.AddMilliseconds(100), "SIM", 90, 25, 10, 5, 0, 0, 0, AeroTestBench.Core.Enums.FaultType.None),
        };

        var real = new List<VideoFrameMetric>
        {
            new(0, t0.AddMilliseconds(2), null, 100, false, 30),
            new(1, t0.AddMilliseconds(102), null, 100, false, 30),
        };

        var summary = new SimulationComparisonService().Compare(sim, real, TimeSpan.FromMilliseconds(25));
        Assert.Equal(2, summary.AlignedPairs);
        Assert.True(summary.MeanAbsTimeSkewMs < 5);
    }

    [Fact]
    public void FrameRateCalculator_estimates_fps_from_frame_count_and_duration()
    {
        var fps = FrameRateCalculator.EstimatedFpsFromFrameCountAndDuration(frameCount: 300, durationSeconds: 10.0);
        Assert.Equal(30.0, fps, precision: 5);
    }

    [Fact]
    public void FrameTimestampExtractor_prefers_media_clock_when_both_frames_have_pos_msec()
    {
        var t0 = DateTimeOffset.Parse("2026-04-30T12:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var frames = new List<VideoFrameMetric>
        {
            new(0, t0, null, null, false, 0, MediaTimestampMsSinceStart: 0),
            new(1, t0.AddHours(1), null, null, false, 0, MediaTimestampMsSinceStart: 33.3),
        };

        var spaced = FrameTimestampExtractor.ApplyInterFrameSpacing(frames);
        Assert.Equal(33.3, spaced[1].InterFrameMsSincePrevious!.Value, precision: 5);
    }

    [Fact]
    public void RealDroneTelemetryMapper_marks_warn_when_estimated_fps_below_threshold()
    {
        var session = new RealDroneSession(
            Guid.Parse("00000000-0000-0000-0000-000000000001"),
            "test",
            "/tmp/x.mp4",
            DateTimeOffset.Parse("2026-05-01T12:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            NominalFramesPerSecondHint: 30);
        var q = new StreamQualityMetric(
            MeanInterFrameMs: 100,
            MeanFps: 10,
            P95InterFrameMs: 150,
            SuspectedDropoutCount: 0,
            FrameCount: 3,
            AnalysisWallDuration: TimeSpan.FromSeconds(0.2),
            VideoWidthPixels: 640,
            VideoHeightPixels: 480,
            ContainerDuration: TimeSpan.FromSeconds(10));
        var meta = new VideoFileMetadata(
            FilePath: "/tmp/x.mp4",
            WidthPixels: 640,
            HeightPixels: 480,
            DurationSeconds: 10,
            ReportedAverageFrameRate: 30,
            EstimatedFpsFromContent: 8,
            TotalFrameCount: 100);
        var result = new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = new[] { new VideoFrameMetric(0, DateTimeOffset.UtcNow, null, 33, false, 10, null) },
            StreamQuality = q,
            TelemetryTimeline = Array.Empty<RealDroneFrameTelemetry>(),
            FileMetadata = meta,
            LongestSuspectedDropoutGapMs = 0,
            StreamQualityScore = 85,
        };

        var row = new RealDroneTelemetryMapper { MinimumEstimatedFpsBeforeWarn = 12.0 }.MapToSessionTelemetry(result);
        Assert.Equal(RealDroneConnectionStatus.Warn, row.ConnectionStatus);
        Assert.Equal(RealDroneTelemetry.KyUfoF2000RealDroneSource, row.Source);
    }

    [Fact]
    public void RealDroneFrameTelemetry_FromVideoFrameMetric_sets_observation_device_id_prefix()
    {
        var frame = new VideoFrameMetric(3, DateTimeOffset.UtcNow, null, 33, false, 28.5);
        var tel = RealDroneFrameTelemetry.FromVideoFrameMetric("KY-UFO-LAB", frame);
        var tf = tel.ToTelemetryFrame();

        Assert.StartsWith(RealDroneFrameTelemetry.ObservationDeviceIdPrefix, tf.DeviceId, StringComparison.Ordinal);
        Assert.Equal(28.5, tf.SpeedMetersPerSecond, precision: 5);
        Assert.Equal(AeroTestBench.Core.Enums.FaultType.None, tf.ActiveFault);
    }
}
