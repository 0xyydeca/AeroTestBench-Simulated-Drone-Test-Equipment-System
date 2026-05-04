namespace AeroTestBench.Core.Embedded;

/// <summary>
/// Software watchdog: if wall-clock gap between completed control-loop iterations exceeds a limit,
/// the device policy can enter safe mode (simulated embedded behavior).
/// </summary>
public sealed class ControlLoopWatchdog
{
    private readonly TimeSpan _maxSilence;
    private DateTimeOffset? _lastIterationCompleteUtc;

    public ControlLoopWatchdog(int maxSilenceMilliseconds = 100)
    {
        if (maxSilenceMilliseconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxSilenceMilliseconds));
        _maxSilence = TimeSpan.FromMilliseconds(maxSilenceMilliseconds);
    }

    /// <summary>Call at the <b>start</b> of each control iteration (after the first completed iteration exists).</summary>
    /// <returns>True when silence exceeded and the caller should force safe mode.</returns>
    public bool EvaluateAtIterationStart(DateTimeOffset nowUtc)
    {
        var last = _lastIterationCompleteUtc;
        if (last is null)
            return false;

        return nowUtc - last.Value > _maxSilence;
    }

    /// <summary>Call at the <b>end</b> of each control iteration after all work for that tick.</summary>
    public void MarkIterationComplete(DateTimeOffset nowUtc) => _lastIterationCompleteUtc = nowUtc;

    /// <summary>Unit tests: reset as if no iteration completed yet.</summary>
    public void ResetForTests() => _lastIterationCompleteUtc = null;

    /// <summary>Unit tests only: pretend the previous iteration completed at <paramref name="utc"/>.</summary>
    public void SetLastIterationCompleteUtcForTests(DateTimeOffset utc) => _lastIterationCompleteUtc = utc;
}
