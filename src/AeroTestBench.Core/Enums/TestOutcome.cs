namespace AeroTestBench.Core.Enums;

/// <summary>
/// The result of a single automated check (for example, "is battery in range?").
/// PASS means the check succeeded; FAIL means it did not; INDETERMINATE means we could not decide
/// (missing data, stale sample, etc.).
/// </summary>
public enum TestOutcome
{
    /// <summary>The check passed.</summary>
    Pass = 0,

    /// <summary>The check failed.</summary>
    Fail = 1,

    /// <summary>Not enough information to pass or fail reliably.</summary>
    Indeterminate = 2
}
