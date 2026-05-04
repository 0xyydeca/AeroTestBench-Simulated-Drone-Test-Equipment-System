using System.Globalization;
using System.Text;
using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Metrics;
using AeroTestBench.RealDrone.Models;

namespace AeroTestBench.RealDrone.Analysis;

/// <summary>
/// Aligns simulated <see cref="TelemetryFrame"/> samples with **real** stream timing metrics by nearest-neighbor
/// timestamps within a tolerance window. Useful for lab reports comparing simulator cadence vs observed video path.
/// </summary>
public sealed class SimulationComparisonService
{
    /// <summary>
    /// For each simulated sample, finds the nearest real frame metric within <paramref name="tolerance"/>.
    /// </summary>
    public SimulationComparisonSummary Compare(
        IReadOnlyList<TelemetryFrame> simulated,
        IReadOnlyList<VideoFrameMetric> real,
        TimeSpan tolerance)
    {
        if (simulated.Count == 0 || real.Count == 0)
        {
            return new SimulationComparisonSummary
            {
                SimulatedSampleCount = simulated.Count,
                RealStreamSampleCount = real.Count,
                AlignedPairs = 0,
                MeanAbsTimeSkewMs = 0,
                MeanSimSpeedMetersPerSecond = 0,
                MeanRealStreamRollingFpsHz = 0,
            };
        }

        var aligned = 0;
        double skewSum = 0;
        double simSpeedSum = 0;
        double realFpsSum = 0;

        foreach (var s in simulated)
        {
            var bestIdx = -1;
            var bestSkew = double.PositiveInfinity;
            for (var i = 0; i < real.Count; i++)
            {
                var skew = Math.Abs((real[i].ReceivedAtUtc - s.TimestampUtc).TotalMilliseconds);
                if (skew < bestSkew)
                {
                    bestSkew = skew;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0 && bestSkew <= tolerance.TotalMilliseconds)
            {
                aligned++;
                skewSum += bestSkew;
                simSpeedSum += s.SpeedMetersPerSecond;
                realFpsSum += real[bestIdx].RollingMeanFpsHz;
            }
        }

        if (aligned == 0)
        {
            return new SimulationComparisonSummary
            {
                SimulatedSampleCount = simulated.Count,
                RealStreamSampleCount = real.Count,
                AlignedPairs = 0,
                MeanAbsTimeSkewMs = 0,
                MeanSimSpeedMetersPerSecond = 0,
                MeanRealStreamRollingFpsHz = 0,
            };
        }

        return new SimulationComparisonSummary
        {
            SimulatedSampleCount = simulated.Count,
            RealStreamSampleCount = real.Count,
            AlignedPairs = aligned,
            MeanAbsTimeSkewMs = skewSum / aligned,
            MeanSimSpeedMetersPerSecond = simSpeedSum / aligned,
            MeanRealStreamRollingFpsHz = realFpsSum / aligned,
        };
    }

    /// <summary>Convenience overload using the per-frame metrics from a completed analysis run.</summary>
    public SimulationComparisonSummary Compare(
        IReadOnlyList<TelemetryFrame> simulated,
        RealDroneAnalysisResult analysis,
        TimeSpan tolerance) =>
        Compare(simulated, analysis.FrameMetrics, tolerance);

    /// <summary>
    /// Session-level comparison: real stream quality vs simulated telemetry cadence using the same gap/dropout
    /// heuristics on both sides (sim timestamps are treated like a software-defined “link” timeline).
    /// </summary>
    public RealVsSimComparisonReport BuildRealVsSimComparisonReport(
        RealDroneAnalysisResult real,
        IReadOnlyList<TelemetryFrame> simulated,
        RealVsSimComparisonOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(real);
        ArgumentNullException.ThrowIfNull(simulated);
        options ??= new RealVsSimComparisonOptions();

        var realQ = real.StreamQuality;
        var realFps = real.FileMetadata?.EstimatedFpsFromContent is { } ef && ef > 1e-6
            ? ef
            : realQ.MeanFps > 1e-6 ? realQ.MeanFps : (double?)null;

        var nominalSim = options.SimulatedNominalTelemetryHz is { } hz && hz > 1e-6
            ? hz
            : InferTelemetryHz(simulated);

        var rawSimFrames = BuildVideoMetricsFromTelemetry(simulated);
        var simAnalyzer = new StreamQualityAnalyzer();
        var simWall = simulated.Count >= 2
            ? simulated[^1].TimestampUtc - simulated[0].TimestampUtc
            : TimeSpan.Zero;
        var (enrichedSim, simQ) = simAnalyzer.Analyze(
            rawSimFrames,
            nominalSim,
            videoWidthPixels: null,
            videoHeightPixels: null,
            containerDuration: simWall > TimeSpan.FromMilliseconds(1) ? simWall : null);

        var simLongest = StreamQualityScoreCalculator.LongestSuspectedDropoutGapMs(enrichedSim);
        var simScore = StreamQualityScoreCalculator.ComputeScore(simQ, nominalSim, simLongest);
        var simFps = simQ.MeanFps > 1e-6 ? simQ.MeanFps : (double?)null;

        var fpsDiff = realFps is { } rf && simFps is { } sf ? rf - sf : (double?)null;
        var dropDiff = realQ.SuspectedDropoutCount - simQ.SuspectedDropoutCount;

        var realDurSec = realQ.AnalysisWallDuration.TotalSeconds;
        var simDurSec = simWall.TotalSeconds;

        var summary = BuildNarrativeSummary(
            real.Session.SessionId,
            realFps,
            simFps,
            realQ.SuspectedDropoutCount,
            simQ.SuspectedDropoutCount,
            real.StreamQualityScore,
            simScore,
            realDurSec,
            simDurSec,
            realQ.FrameCount,
            simulated.Count);

        var recommend = BuildRecommendedAdjustments(
            realFps,
            simFps,
            realQ.SuspectedDropoutCount,
            simQ.SuspectedDropoutCount,
            real.StreamQualityScore,
            simScore);

        return new RealVsSimComparisonReport
        {
            SessionId = real.Session.SessionId,
            RealFps = realFps,
            SimulatedFps = simFps,
            FpsDifference = fpsDiff,
            RealDropoutCount = realQ.SuspectedDropoutCount,
            SimulatedDropoutCount = simQ.SuspectedDropoutCount,
            DropoutDifference = dropDiff,
            RealQualityScore = real.StreamQualityScore,
            SimulatedQualityScore = simScore,
            Summary = summary,
            RecommendedModelAdjustments = recommend,
        };
    }

    private static IReadOnlyList<VideoFrameMetric> BuildVideoMetricsFromTelemetry(IReadOnlyList<TelemetryFrame> simulated)
    {
        var list = new List<VideoFrameMetric>(simulated.Count);
        for (var i = 0; i < simulated.Count; i++)
        {
            var s = simulated[i];
            list.Add(new VideoFrameMetric(
                i,
                s.TimestampUtc,
                SourcePath: null,
                InterFrameMsSincePrevious: null,
                SuspectedDropout: false,
                RollingMeanFpsHz: 0,
                MediaTimestampMsSinceStart: null));
        }

        return list;
    }

    private static double InferTelemetryHz(IReadOnlyList<TelemetryFrame> sim)
    {
        if (sim.Count < 2)
            return 20.0;
        var span = (sim[^1].TimestampUtc - sim[0].TimestampUtc).TotalSeconds;
        if (span < 1e-3)
            return 20.0;
        return Math.Clamp((sim.Count - 1) / span, 0.5, 240.0);
    }

    private static string BuildNarrativeSummary(
        Guid sessionId,
        double? realFps,
        double? simFps,
        int realDrops,
        int simDrops,
        int realScore,
        int simScore,
        double realDurSec,
        double simDurSec,
        int realFrames,
        int simFrames)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"Session {sessionId:D}: ");
        sb.Append(CultureInfo.InvariantCulture, $"real observed ~{FormatHz(realFps)} vs simulated link ~{FormatHz(simFps)}. ");
        sb.Append(CultureInfo.InvariantCulture, $"Dropouts (heuristic): real {realDrops}, sim {simDrops}. ");
        sb.Append(CultureInfo.InvariantCulture, $"Quality scores (heuristic 0–100): real {realScore}, sim {simScore}. ");
        sb.Append(CultureInfo.InvariantCulture, $"Wall span: real ~{realDurSec:F1} s over {realFrames} frames; ");
        sb.Append(CultureInfo.InvariantCulture, $"sim ~{simDurSec:F1} s over {simFrames} samples. ");
        sb.Append("Connection stability is inferred from gap variance on both sides, not from RF stack emulation.");
        return sb.ToString();
    }

    private static string FormatHz(double? hz) => hz is { } f ? FormattableString.Invariant($"{f:F2} Hz") : "n/a";

    private static string BuildRecommendedAdjustments(
        double? realFps,
        double? simFps,
        int realDrops,
        int simDrops,
        int realScore,
        int simScore)
    {
        var parts = new List<string>();
        if (realFps is { } rf && simFps is { } sf)
        {
            if (rf + 3.0 < sf)
                parts.Add("Simulated cadence is faster than the real stream: consider lowering the simulator telemetry rate or adding transport delay/jitter to match observed video pacing.");
            else if (sf + 3.0 < rf)
                parts.Add("Real stream is faster than the simulated link: consider raising the simulated publish rate or modeling a higher-bandwidth downlink for this scenario.");
        }

        if (realDrops > simDrops + 3)
            parts.Add("Real dropouts exceed simulation: add bursty loss or longer tail latency to the simulator’s comms path, or widen dropout thresholds only after validating with RF traces.");
        else if (simDrops > realDrops + 5)
            parts.Add("Simulation shows more stalls than the recording: relax dropout heuristics for sim-only analysis or reduce artificial throttling unless it reflects a deliberate fault scenario.");

        if (realScore + 15 < simScore)
            parts.Add("Simulation looks much smoother than reality: inject variance (clock drift, scheduling jitter, VBR decode stalls) before using the model for hard timing guarantees.");
        else if (simScore + 15 < realScore)
            parts.Add("Recording looks smoother than the simulated link: check that nominal sim telemetry Hz matches the bench configuration and that the sim is not over-penalizing gaps.");

        if (parts.Count == 0)
            parts.Add("Differences are modest for these heuristics; capture longer runs or align session clocks before tightening model parameters.");

        return string.Join(" | ", parts);
    }
}
