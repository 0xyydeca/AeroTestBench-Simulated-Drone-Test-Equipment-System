using AeroTestBench.RealDrone.Analysis;
using AeroTestBench.RealDrone.Export;
using AeroTestBench.RealDrone.Import;
using AeroTestBench.RealDrone.Models;

namespace AeroTestBench.Tests.RealDrone;

public sealed class RealVsSimComparisonTests
{
    [Fact]
    public void Compare_real_vs_sim_from_repo_sample_csv_appends_report_row()
    {
        var repo = FindRepoRoot();
        var realPath = Path.Combine(repo, "data", "real_drone", "session1_analysis.csv");
        var simPath = Path.Combine(repo, "data", "sim", "session1_sim.csv");
        if (!File.Exists(realPath) || !File.Exists(simPath))
            return;

        Assert.True(RealDronePerFrameAnalysisCsvLoader.TryLoad(realPath, 30.0, "KY-UFO-LAB", out var real, out var realErr), realErr);
        Assert.True(TelemetrySessionCsvLoader.TryLoad(simPath, out var sim, out var simErr), simErr);

        var report = new SimulationComparisonService().BuildRealVsSimComparisonReport(
            real!,
            sim!,
            new RealVsSimComparisonOptions { SimulatedNominalTelemetryHz = 20.0 });

        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), report.SessionId);
        Assert.NotNull(report.Summary);
        Assert.NotNull(report.RecommendedModelAdjustments);

        var tempReport = Path.Combine(Path.GetTempPath(), "aerotb_rvs_" + Guid.NewGuid().ToString("N") + ".csv");
        RealVsSimComparisonReportCsvAppender.AppendAsync(tempReport, report, CancellationToken.None).GetAwaiter().GetResult();
        Assert.True(File.Exists(tempReport));
        var lines = File.ReadAllLines(tempReport);
        Assert.True(lines.Length >= 2);
        Assert.Contains("session_id", lines[0], StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "data", "real_drone", "session1_analysis.csv")))
                    return dir.FullName;
            }
        }

        return Directory.GetCurrentDirectory();
    }
}
