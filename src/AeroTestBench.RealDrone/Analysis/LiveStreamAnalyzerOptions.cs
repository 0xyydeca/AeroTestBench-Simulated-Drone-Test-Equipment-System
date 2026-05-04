namespace AeroTestBench.RealDrone.Analysis;

/// <summary>Configuration for <see cref="LiveStreamAnalyzer"/> (live OpenCV/FFmpeg read, no flight control).</summary>
public sealed class LiveStreamAnalyzerOptions
{
    /// <summary>When null, the analyzer runs <see cref="Stream.LiveStreamProbe"/> over the candidates JSON first.</summary>
    public Uri? Endpoint { get; init; }

    /// <summary>Wall-clock capture and analysis window (default 30 seconds).</summary>
    public TimeSpan SampleDuration { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Nominal cadence used by <see cref="Metrics.DropoutDetector"/> heuristics.</summary>
    public double ExpectedFramesPerSecond { get; init; } = 30.0;

    /// <summary>
    /// When set, suspected dropouts use <c>max(relative threshold, this ms)</c> via <see cref="Metrics.DropoutDetector.AbsoluteMinInterFrameGapMs"/>.
    /// </summary>
    public double? DropoutThresholdMs { get; init; }

    /// <summary>Candidates JSON when <see cref="Endpoint"/> is null; defaults to probe resolver when unset.</summary>
    public string? StreamCandidatesJsonPath { get; init; }

    public string LogicalDeviceId { get; init; } = "KY-UFO-LIVE";

    /// <summary>When set, writes the same per-frame CSV shape as recorded analysis.</summary>
    public string? CsvOutputPath { get; init; }
}
