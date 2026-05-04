using System.Linq;
using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Models;

/// <summary>
/// Groups everything we learned from running a <b>diagnostic</b> (which may include several
/// smaller checks). Think of it as one row in a test report with attached step results.
/// </summary>
/// <param name="DiagnosticId">Which diagnostic recipe was executed.</param>
/// <param name="Title">Display title for UIs.</param>
/// <param name="StartedAtUtc">When execution began.</param>
/// <param name="CompletedAtUtc">When execution finished.</param>
/// <param name="Steps">Individual <see cref="TestResult"/> entries produced along the way.</param>
public sealed record DiagnosticReport(
    string DiagnosticId,
    string Title,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    IReadOnlyList<TestResult> Steps)
{
    /// <summary>
    /// Rolls up step outcomes: any fail → overall fail; else any indeterminate → indeterminate; else pass.
    /// </summary>
    public TestOutcome OverallOutcome
    {
        get
        {
            if (Steps.Count == 0)
                return TestOutcome.Indeterminate;

            if (Steps.Any(s => s.Outcome == TestOutcome.Fail))
                return TestOutcome.Fail;

            if (Steps.Any(s => s.Outcome == TestOutcome.Indeterminate))
                return TestOutcome.Indeterminate;

            return TestOutcome.Pass;
        }
    }
}
