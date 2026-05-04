using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Tests;

public sealed class DiagnosticReportTests
{
    [Fact]
    public void OverallOutcome_fails_if_any_step_fails()
    {
        var report = new DiagnosticReport(
            "D1",
            "Demo",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            new[]
            {
                new TestResult("A", "a", TestOutcome.Pass, null, DateTimeOffset.UtcNow),
                new TestResult("B", "b", TestOutcome.Fail, "x", DateTimeOffset.UtcNow)
            });

        Assert.Equal(TestOutcome.Fail, report.OverallOutcome);
    }
}
