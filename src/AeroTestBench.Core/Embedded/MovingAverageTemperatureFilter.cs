namespace AeroTestBench.Core.Embedded;

/// <summary>
/// Tiny signal-processing pipeline: outlier rejection + moving average for noisy temperature samples.
/// Used to demonstrate consecutive-threshold faulting (e.g. sustained overheat vs single spike).
/// </summary>
public sealed class MovingAverageTemperatureFilter
{
    private readonly int _windowSize;
    private readonly double _outlierDeltaC;
    private readonly Queue<double> _window = new();
    private double? _lastAccepted;

    public MovingAverageTemperatureFilter(int windowSize = 5, double outlierDeltaCelsius = 18.0)
    {
        _windowSize = Math.Max(1, windowSize);
        _outlierDeltaC = outlierDeltaCelsius;
    }

    /// <summary>Filtered value after this sample, or null if no accepted samples yet.</summary>
    public double? LastFilteredCelsius { get; private set; }

    /// <summary>Consecutive control ticks where filtered average exceeded <paramref name="thresholdCelsius"/>.</summary>
    public int ConsecutiveTicksAboveThreshold { get; private set; }

    /// <summary>Feed one raw Celsius sample; returns filtered moving average for accepted samples.</summary>
    public double? Update(double rawCelsius)
    {
        if (_lastAccepted is { } prev && Math.Abs(rawCelsius - prev) > _outlierDeltaC)
            rawCelsius = prev;

        _lastAccepted = rawCelsius;
        _window.Enqueue(rawCelsius);
        while (_window.Count > _windowSize)
            _window.Dequeue();

        var avg = _window.Average();
        LastFilteredCelsius = avg;
        return avg;
    }

    /// <summary>
    /// Updates <see cref="ConsecutiveTicksAboveThreshold"/> when filtered average stays above threshold.
    /// Resets counter when below threshold.
    /// </summary>
    public bool TryRegisterSustainedOverheat(double thresholdCelsius, int requiredConsecutiveTicks)
    {
        if (LastFilteredCelsius is not { } f)
        {
            ConsecutiveTicksAboveThreshold = 0;
            return false;
        }

        if (f > thresholdCelsius)
        {
            ConsecutiveTicksAboveThreshold++;
            return ConsecutiveTicksAboveThreshold >= requiredConsecutiveTicks;
        }

        ConsecutiveTicksAboveThreshold = 0;
        return false;
    }

    public void ResetForTests()
    {
        _window.Clear();
        _lastAccepted = null;
        LastFilteredCelsius = null;
        ConsecutiveTicksAboveThreshold = 0;
    }
}
