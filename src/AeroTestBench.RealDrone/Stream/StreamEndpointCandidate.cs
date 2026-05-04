namespace AeroTestBench.RealDrone.Stream;

/// <summary>
/// One configurable stream URL (typically loaded from <c>config/real_drone_stream_candidates.json</c>).
/// Consumer drones differ widely: some expose RTSP, others UDP MPEG-TS, others HTTP MJPEG.
/// Keeping candidates in JSON lets you match <b>your</b> model without recompiling — after connecting
/// your computer to <b>your</b> drone's WiFi or authorized lab network only.
/// </summary>
public sealed class StreamEndpointCandidate
{
    /// <summary>Absolute URL understood by OpenCV's FFmpeg-backed <c>VideoCapture</c> (e.g. <c>rtsp://...</c>, <c>udp://...</c>).</summary>
    public required string Url { get; init; }

    /// <summary>Optional short label for logs (e.g. <c>primary</c>, <c>backup</c>).</summary>
    public string? Role { get; init; }

    /// <summary>Human note (ignored by the probe; for operators editing the JSON file).</summary>
    public string? Note { get; init; }
}
