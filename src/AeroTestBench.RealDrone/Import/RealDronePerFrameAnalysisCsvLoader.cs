using System.Globalization;
using AeroTestBench.RealDrone.Metrics;
using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Video;

namespace AeroTestBench.RealDrone.Import;

/// <summary>Loads a per-frame CSV produced by <see cref="Export.RealDroneCsvExporter.ExportAsync"/> back into a <see cref="RealDroneAnalysisResult"/>.</summary>
public static class RealDronePerFrameAnalysisCsvLoader
{
    /// <summary>
    /// Reconstructs analysis by parsing frame rows and re-running <see cref="StreamQualityAnalyzer"/> with <paramref name="nominalFramesPerSecondHint"/>.
    /// </summary>
    public static bool TryLoad(
        string csvFilePath,
        double nominalFramesPerSecondHint,
        string logicalDeviceId,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out RealDroneAnalysisResult? result,
        out string? errorMessage)
    {
        result = null;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(csvFilePath) || !File.Exists(csvFilePath))
        {
            errorMessage = "Real CSV path is missing or the file does not exist.";
            return false;
        }

        Guid sessionId = Guid.NewGuid();
        var sourceDescription = "csv-import";
        var lines = File.ReadAllLines(csvFilePath);
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("# session_id,", StringComparison.Ordinal))
            {
                var tail = line["# session_id,".Length..];
                var parts = CsvLineTokenizer.Split(tail);
                if (parts.Count > 0 && Guid.TryParse(CsvLineTokenizer.StripOuterQuotes(parts[0]), out var g))
                    sessionId = g;
            }
            else if (line.StartsWith("# source,", StringComparison.Ordinal))
            {
                var tail = line["# source,".Length..];
                var parts = CsvLineTokenizer.Split(tail);
                if (parts.Count > 0 && !string.IsNullOrWhiteSpace(parts[0]))
                    sourceDescription = CsvLineTokenizer.StripOuterQuotes(parts[0]);
            }
        }

        var frames = new List<VideoFrameMetric>();
        var inData = false;
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                continue;

            if (!inData)
            {
                if (line.StartsWith("frame_index,", StringComparison.OrdinalIgnoreCase))
                    inData = true;
                continue;
            }

            var f = ParseFrameLine(line);
            if (f is not null)
                frames.Add(f);
        }

        if (frames.Count == 0)
        {
            errorMessage = "No data rows found after the header. Expected per-frame export from analyze-video / analyze-live-stream.";
            return false;
        }

        var analyzer = new StreamQualityAnalyzer();
        var wall = frames.Count >= 2 ? frames[^1].ReceivedAtUtc - frames[0].ReceivedAtUtc : TimeSpan.Zero;
        var (enriched, summary) = analyzer.Analyze(
            frames,
            nominalFramesPerSecondHint,
            videoWidthPixels: null,
            videoHeightPixels: null,
            containerDuration: wall > TimeSpan.FromMilliseconds(1) ? wall : null);

        var telemetry = enriched
            .Select(fm => RealDroneFrameTelemetry.FromVideoFrameMetric(logicalDeviceId, fm))
            .ToList();

        var longest = StreamQualityScoreCalculator.LongestSuspectedDropoutGapMs(enriched);
        var score = StreamQualityScoreCalculator.ComputeScore(summary, nominalFramesPerSecondHint, longest);

        var session = new RealDroneSession(
            SessionId: sessionId,
            SourceDescription: sourceDescription,
            SourceFilePath: Path.GetFullPath(csvFilePath),
            StartedAtUtc: frames[0].ReceivedAtUtc,
            NominalFramesPerSecondHint: nominalFramesPerSecondHint);

        var estFps = summary.MeanFps > 1e-6 ? summary.MeanFps : (double?)null;
        var meta = new VideoFileMetadata(
            FilePath: Path.GetFullPath(csvFilePath),
            WidthPixels: null,
            HeightPixels: null,
            DurationSeconds: wall.TotalSeconds > 1e-6 ? wall.TotalSeconds : null,
            ReportedAverageFrameRate: null,
            EstimatedFpsFromContent: estFps,
            TotalFrameCount: enriched.Count);

        result = new RealDroneAnalysisResult
        {
            Session = session,
            FrameMetrics = enriched,
            StreamQuality = summary,
            TelemetryTimeline = telemetry,
            FileMetadata = meta,
            LongestSuspectedDropoutGapMs = longest,
            StreamQualityScore = score,
        };

        return true;
    }

    private static VideoFrameMetric? ParseFrameLine(string line)
    {
        var p = CsvLineTokenizer.Split(line);
        if (p.Count < 7)
            return null;

        if (!CsvLineTokenizer.TryParseLong(p[0], out var idx))
            return null;
        if (!DateTimeOffset.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var recv))
            return null;

        double? media = null;
        if (!string.IsNullOrWhiteSpace(p[2]) && CsvLineTokenizer.TryParseDouble(p[2], out var m))
            media = m;

        double? gap = null;
        if (!string.IsNullOrWhiteSpace(p[3]) && CsvLineTokenizer.TryParseDouble(p[3], out var g))
            gap = g;

        var dropout = p[4].Trim() == "1";
        var rolling = CsvLineTokenizer.TryParseDouble(p[5], out var r) ? r : 0.0;
        var deviceRaw = p.Count > 6 ? p[6] : string.Empty;
        var device = string.IsNullOrWhiteSpace(deviceRaw) ? null : CsvLineTokenizer.StripOuterQuotes(deviceRaw);

        return new VideoFrameMetric(
            idx,
            recv,
            device,
            InterFrameMsSincePrevious: null,
            SuspectedDropout: false,
            RollingMeanFpsHz: 0.0,
            MediaTimestampMsSinceStart: media);
    }
}
