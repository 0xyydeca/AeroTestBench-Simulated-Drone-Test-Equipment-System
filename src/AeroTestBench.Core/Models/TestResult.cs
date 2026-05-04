using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Models;

/// <summary>
/// The outcome of <b>one automated test or validation step</b> (for example, "battery in range").
/// It is small on purpose so it is easy to log, serialize to JSON, and show in a table.
/// </summary>
/// <param name="TestId">Stable identifier such as PWR-001 (good for traceability).</param>
/// <param name="Name">Human-readable title shown in reports.</param>
/// <param name="Outcome">Pass, fail, or indeterminate.</param>
/// <param name="Detail">Extra explanation for engineers (may be null).</param>
/// <param name="CompletedAtUtc">When the check finished.</param>
public sealed record TestResult(
    string TestId,
    string Name,
    TestOutcome Outcome,
    string? Detail,
    DateTimeOffset CompletedAtUtc)
{
    /// <summary>True when <see cref="Outcome"/> is <see cref="TestOutcome.Pass"/>.</summary>
    public bool Passed => Outcome == TestOutcome.Pass;
}
