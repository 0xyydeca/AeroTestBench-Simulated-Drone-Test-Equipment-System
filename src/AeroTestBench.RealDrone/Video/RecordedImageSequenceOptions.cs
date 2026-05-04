namespace AeroTestBench.RealDrone.Video;

/// <summary>
/// Points <see cref="RecordedVideoReader"/> at a folder of already-exported frames (PNG/JPEG, etc.).
/// </summary>
public sealed class RecordedImageSequenceOptions
{
    public required string DirectoryPath { get; init; }

    public string SearchPattern { get; init; } = "frame_*.png";

    public double NominalFramesPerSecondHint { get; init; } = 30.0;
}
