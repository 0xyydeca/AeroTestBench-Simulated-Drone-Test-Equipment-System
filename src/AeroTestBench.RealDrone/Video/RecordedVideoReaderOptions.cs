namespace AeroTestBench.RealDrone.Video;

/// <summary>Options for reading a local video file (OpenCV decode) or FFmpeg PNG extraction.</summary>
public sealed class RecordedVideoReaderOptions
{
    /// <summary>
    /// FFmpeg extract path only: cap how many PNGs per second are written (keeps temp disk small for long clips).
    /// </summary>
    public int MaxFramesPerSecond { get; init; } = 10;

    public TimeSpan FfmpegTimeout { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// OpenCV path: stop after this many decoded frames (<see langword="null"/> = read until end-of-file).
    /// Beginners: a 10-minute 60 FPS screen recording has tens of thousands of frames — set a cap while experimenting.
    /// </summary>
    public int? MaxDecodedFrames { get; init; }
}
