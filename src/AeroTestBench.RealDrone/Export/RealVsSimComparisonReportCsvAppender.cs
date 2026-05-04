using System.Globalization;
using System.Text;
using AeroTestBench.RealDrone.Models;

namespace AeroTestBench.RealDrone.Export;

/// <summary>Appends one row per comparison to a shared lab CSV (creates <c>data/comparisons/</c> as needed).</summary>
public static class RealVsSimComparisonReportCsvAppender
{
    public static readonly string DefaultRelativeReportPath = Path.Combine("data", "comparisons", "real_vs_sim_report.csv");

    private const string Header =
        "session_id,real_fps,simulated_fps,fps_difference,real_dropout_count,simulated_dropout_count,dropout_difference,real_quality_score,simulated_quality_score,summary,recommended_model_adjustments";

    /// <summary>Appends <paramref name="report"/> as one UTF-8 CSV row (writes header when the file is new).</summary>
    public static async Task AppendAsync(string reportCsvPath, RealVsSimComparisonReport report, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportCsvPath);
        ArgumentNullException.ThrowIfNull(report);

        var full = Path.GetFullPath(reportCsvPath);
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var exists = File.Exists(full);
        await using var stream = new FileStream(full, FileMode.Append, FileAccess.Write, FileShare.Read);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (!exists)
            await writer.WriteLineAsync(Header.AsMemory(), cancellationToken).ConfigureAwait(false);

        var line = string.Join(
            ',',
            Escape(report.SessionId.ToString("D", CultureInfo.InvariantCulture)),
            Escape(FormatNullableDouble(report.RealFps)),
            Escape(FormatNullableDouble(report.SimulatedFps)),
            Escape(FormatNullableDouble(report.FpsDifference)),
            report.RealDropoutCount.ToString(CultureInfo.InvariantCulture),
            report.SimulatedDropoutCount.ToString(CultureInfo.InvariantCulture),
            report.DropoutDifference.ToString(CultureInfo.InvariantCulture),
            report.RealQualityScore.ToString(CultureInfo.InvariantCulture),
            report.SimulatedQualityScore.ToString(CultureInfo.InvariantCulture),
            Escape(report.Summary),
            Escape(report.RecommendedModelAdjustments));

        await writer.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);
    }

    private static string FormatNullableDouble(double? v) =>
        v is { } x ? x.ToString(CultureInfo.InvariantCulture) : string.Empty;

    private static string Escape(string? s)
    {
        if (string.IsNullOrEmpty(s))
            return string.Empty;
        if (s.Contains('"', StringComparison.Ordinal) || s.Contains(',', StringComparison.Ordinal) ||
            s.Contains('\r', StringComparison.Ordinal) || s.Contains('\n', StringComparison.Ordinal))
            return "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        return s;
    }
}
