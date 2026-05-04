using System.Globalization;
using System.Text;
using AeroTestBench.RealDrone.Models;

namespace AeroTestBench.RealDrone.Export;

/// <summary>
/// Writes UTF-8 CSV for <see cref="RealDroneAnalysisResult"/>: a **summary** table (one row per metric)
/// and/or a **per-frame** detail export for deeper inspection in Excel / Numbers.
/// </summary>
public sealed class RealDroneCsvExporter
{
    /// <summary>When true, per-frame export begins with commented preamble lines.</summary>
    public bool IncludeSummaryPreamble { get; init; } = true;

    /// <summary>
    /// Exports a **single-row summary** (metric,value columns) suitable for lab notebooks and quick comparisons.
    /// </summary>
    public async Task ExportSummaryAsync(RealDroneAnalysisResult result, string outputCsvPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputCsvPath);

        await using var stream = File.Create(outputCsvPath);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        await writer.WriteLineAsync("metric,value".AsMemory(), cancellationToken).ConfigureAwait(false);

        var m = result.FileMetadata;
        var q = result.StreamQuality;
        var s = result.Session;

        await WritePairAsync(writer, "session_id", s.SessionId.ToString(), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "source_description", s.SourceDescription, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "source_file_path", s.SourceFilePath ?? string.Empty, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "nominal_fps_hint", Invariant(s.NominalFramesPerSecondHint), cancellationToken).ConfigureAwait(false);

        await WritePairAsync(writer, "video_file_path", m?.FilePath ?? string.Empty, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "duration_seconds", m?.DurationSeconds is { } d ? Invariant(d) : string.Empty, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "width_pixels", m?.WidthPixels?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "height_pixels", m?.HeightPixels?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "reported_avg_fps", m?.ReportedAverageFrameRate is { } r ? Invariant(r) : string.Empty, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "estimated_fps_from_content", m?.EstimatedFpsFromContent is { } e ? Invariant(e) : string.Empty, cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "total_frame_count_metadata", m?.TotalFrameCount?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, cancellationToken).ConfigureAwait(false);

        await WritePairAsync(writer, "analyzed_frame_count", q.FrameCount.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "mean_observed_fps", Invariant(q.MeanFps), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "mean_inter_frame_ms", Invariant(q.MeanInterFrameMs), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "p95_inter_frame_ms", Invariant(q.P95InterFrameMs), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "suspected_dropout_count", q.SuspectedDropoutCount.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "longest_suspected_dropout_gap_ms", Invariant(result.LongestSuspectedDropoutGapMs), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "stream_quality_score", result.StreamQualityScore.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        await WritePairAsync(writer, "analysis_span", q.AnalysisWallDuration.ToString("c", CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Per-frame CSV with a short header preamble when <see cref="IncludeSummaryPreamble"/> is true.</summary>
    public async Task ExportAsync(RealDroneAnalysisResult result, string outputCsvPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputCsvPath);

        await using var stream = File.Create(outputCsvPath);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        if (IncludeSummaryPreamble)
        {
            await writer.WriteLineAsync("# AeroTestBench.RealDrone per-frame export (observation telemetry only)".AsMemory(), cancellationToken)
                .ConfigureAwait(false);
            await writer.WriteLineAsync($"# session_id,{Escape(result.Session.SessionId.ToString("D", CultureInfo.InvariantCulture))}".AsMemory(), cancellationToken)
                .ConfigureAwait(false);
            await writer.WriteLineAsync($"# source,{Escape(result.Session.SourceDescription)}".AsMemory(), cancellationToken)
                .ConfigureAwait(false);
            var q = result.StreamQuality;
            await writer.WriteLineAsync(
                    ($"# mean_fps,{Invariant(q.MeanFps)};dropouts,{q.SuspectedDropoutCount};frames,{q.FrameCount};" +
                     $"stream_quality_score,{result.StreamQualityScore};longest_dropout_ms,{Invariant(result.LongestSuspectedDropoutGapMs)}").AsMemory(),
                    cancellationToken)
                .ConfigureAwait(false);
            await writer.WriteLineAsync(string.Empty.AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        await writer.WriteLineAsync(
                "frame_index,received_utc,media_timestamp_ms,inter_frame_ms,suspected_dropout,rolling_mean_fps_hz,device_id".AsMemory(),
                cancellationToken)
            .ConfigureAwait(false);

        foreach (var pair in result.FrameMetrics.Zip(result.TelemetryTimeline))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fm = pair.First;
            var tel = pair.Second;
            var line = string.Join(
                ',',
                fm.FrameIndex.ToString(CultureInfo.InvariantCulture),
                Escape(fm.ReceivedAtUtc.ToString("O", CultureInfo.InvariantCulture)),
                fm.MediaTimestampMsSinceStart?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                fm.InterFrameMsSincePrevious?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                fm.SuspectedDropout ? "1" : "0",
                Invariant(fm.RollingMeanFpsHz),
                Escape(tel.DeviceId));
            await writer.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task WritePairAsync(StreamWriter writer, string key, string value, CancellationToken ct)
    {
        await writer.WriteLineAsync($"{Escape(key)},{Escape(value)}".AsMemory(), ct).ConfigureAwait(false);
    }

    private static string Invariant(double v) => v.ToString(CultureInfo.InvariantCulture);

    private static string Escape(string? s)
    {
        if (string.IsNullOrEmpty(s))
            return string.Empty;
        if (s.Contains('"', StringComparison.Ordinal) || s.Contains(',', StringComparison.Ordinal) || s.Contains('\n', StringComparison.Ordinal))
            return "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        return s;
    }
}
