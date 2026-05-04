namespace AeroTestBench.RealDrone.Metrics;

/// <summary>
/// Flags **suspected** frame loss or long stalls using inter-frame gaps (no pixel decode, no RF stack).
/// A dropout is flagged when the gap exceeds a **relative** threshold (vs nominal FPS) and/or an optional
/// **absolute** millisecond floor — handy for KY UFO / phone captures where nominal FPS is fuzzy.
/// </summary>
public sealed class DropoutDetector
{
    /// <summary>Gap must exceed <c>k × nominalPeriodMs</c> to count as a suspected dropout.</summary>
    public double GapMultiplier { get; init; } = 2.5;

    /// <summary>
    /// When set, the dropout threshold is <c>max(GapMultiplier × nominalPeriod, AbsoluteMinInterFrameGapMs)</c>.
    /// Use this when you want "anything over 120 ms is suspicious" regardless of nominal FPS.
    /// </summary>
    public double? AbsoluteMinInterFrameGapMs { get; init; }

    /// <returns><see langword="true"/> when the gap is unusually large compared to nominal cadence.</returns>
    public bool IsSuspectedDropout(double? interFrameMsSincePrevious, double nominalFramesPerSecond)
    {
        if (interFrameMsSincePrevious is null)
            return false;

        var nominalPeriodMs = nominalFramesPerSecond > 1e-6 ? 1000.0 / nominalFramesPerSecond : double.PositiveInfinity;
        var relativeThresholdMs = nominalPeriodMs * GapMultiplier;
        var thresholdMs = AbsoluteMinInterFrameGapMs is { } abs
            ? Math.Max(relativeThresholdMs, abs)
            : relativeThresholdMs;

        return interFrameMsSincePrevious.Value > thresholdMs;
    }
}
