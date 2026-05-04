namespace AeroTestBench.RealDrone.Stream;

/// <summary>
/// Outcome of attempting to read frames from one endpoint for a bounded wall-clock window.
/// Success means at least one frame was decoded — not that the stream is healthy long-term.
/// </summary>
public sealed class StreamConnectionResult
{
    public required Uri Endpoint { get; init; }

    /// <summary><c>true</c> when at least one video frame was received in the sample window.</summary>
    public bool Succeeded { get; init; }

    public int FrameCount { get; init; }

    public int? ResolutionWidth { get; init; }

    public int? ResolutionHeight { get; init; }

    /// <summary>Observed rate: <see cref="FrameCount"/> divided by <see cref="SampleWallDuration"/> (wall clock, not container metadata).</summary>
    public double? EstimatedFps { get; init; }

    /// <summary>How long the probe actively tried to read (typically 5 seconds).</summary>
    public TimeSpan SampleWallDuration { get; init; }

    /// <summary>Why the probe failed or was skipped (policy, OpenCV error, timeout).</summary>
    public string? ErrorDetail { get; init; }
}
