using AeroTestBench.RealDrone.Models;

namespace AeroTestBench.RealDrone.Video;

/// <summary>
/// Fills <see cref="VideoFrameMetric.InterFrameMsSincePrevious"/> using **media timestamps** when both endpoints
/// of a gap expose <see cref="VideoFrameMetric.MediaTimestampMsSinceStart"/>; otherwise uses wall-clock deltas.
/// Beginners: media time tracks the **recording timeline**; wall-clock tracks when your PC finished decoding.
/// </summary>
public static class FrameTimestampExtractor
{
    /// <summary>Returns true when every frame carries a media timestamp (typical OpenCV decode path).</summary>
    public static bool HasCompleteMediaTimeline(IReadOnlyList<VideoFrameMetric> frames) =>
        frames.Count > 0 && frames.All(f => f.MediaTimestampMsSinceStart.HasValue);

    /// <summary>
    /// Returns a **new list** with inter-frame gaps computed. Dropout flags and rolling FPS stay at defaults;
    /// run <see cref="Metrics.StreamQualityAnalyzer"/> next for those heuristics.
    /// </summary>
    public static IReadOnlyList<VideoFrameMetric> ApplyInterFrameSpacing(IReadOnlyList<VideoFrameMetric> frames)
    {
        if (frames.Count == 0)
            return Array.Empty<VideoFrameMetric>();

        var list = new List<VideoFrameMetric>(frames.Count);
        for (var i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            double? gap = null;
            if (i > 0)
            {
                var p = frames[i - 1];
                if (f.MediaTimestampMsSinceStart is { } curM && p.MediaTimestampMsSinceStart is { } prevM)
                    gap = curM - prevM;
                else
                    gap = (f.ReceivedAtUtc - p.ReceivedAtUtc).TotalMilliseconds;
            }

            list.Add(f with { InterFrameMsSincePrevious = gap });
        }

        return list;
    }
}
