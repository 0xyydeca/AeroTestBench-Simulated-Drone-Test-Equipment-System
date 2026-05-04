using System.Text.Json;
using AeroTestBench.RealDrone.Internal;
using AeroTestBench.RealDrone.Metrics;
using OpenCvSharp;

namespace AeroTestBench.RealDrone.Video;

/// <summary>
/// Reads **container** metadata (ffprobe JSON) and optionally asks **OpenCV** for width/height/FPS/frame count.
/// Together these fields help beginners understand what the phone / KY UFO export actually contains.
/// </summary>
public sealed class VideoMetadataReader
{
    public TimeSpan ProbeTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Best-effort metadata merge: ffprobe first, then a lightweight OpenCV open (no full decode) to fill gaps.
    /// </summary>
    public async Task<VideoFileMetadata?> TryReadCompleteAsync(
        string videoFilePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(videoFilePath) || !File.Exists(videoFilePath))
            return null;

        var ffprobe = await TryReadFfprobeAsync(videoFilePath, cancellationToken).ConfigureAwait(false);
        var openCv = TryOpenCvProbe(videoFilePath);

        var width = ffprobe?.WidthPixels ?? openCv.WidthPixels;
        var height = ffprobe?.HeightPixels ?? openCv.HeightPixels;
        var durationSec = ffprobe?.DurationSeconds;
        if (durationSec is null or <= 0 && openCv.FrameCount is > 0 && openCv.Fps is > 1e-3)
            durationSec = openCv.FrameCount.Value / openCv.Fps.Value;

        var reported = ffprobe?.ReportedAverageFrameRate ?? (openCv.Fps is > 1e-3 ? openCv.Fps : null);

        long? totalFrames = openCv.FrameCount is > 0 ? openCv.FrameCount
            : ffprobe?.TotalFrameCount is > 0 ? ffprobe.TotalFrameCount : null;

        double? estimated = null;
        if (totalFrames is > 0 && durationSec is > 0)
            estimated = FrameRateCalculator.EstimatedFpsFromFrameCountAndDuration(totalFrames.Value, durationSec.Value);
        if (estimated is null or < 1e-3)
            estimated = openCv.Fps is > 1e-3 ? openCv.Fps : reported;

        if (width is null || height is null)
            return null;

        return new VideoFileMetadata(
            FilePath: Path.GetFullPath(videoFilePath),
            WidthPixels: width,
            HeightPixels: height,
            DurationSeconds: durationSec,
            ReportedAverageFrameRate: reported,
            EstimatedFpsFromContent: estimated is > 1e-3 ? estimated : null,
            TotalFrameCount: totalFrames);
    }

    /// <inheritdoc cref="TryReadCompleteAsync" />
    public Task<VideoFileMetadata?> TryReadFileAsync(string videoFilePath, CancellationToken cancellationToken = default) =>
        TryReadCompleteAsync(videoFilePath, cancellationToken);

    private async Task<VideoFileMetadata?> TryReadFfprobeAsync(string videoFilePath, CancellationToken cancellationToken)
    {
        if (!FfmpegLocator.TryGetFfprobe(out var ffprobe))
            return null;

        var args = new List<string>
        {
            "-hide_banner",
            "-print_format",
            "json",
            "-show_format",
            "-show_streams",
            videoFilePath,
        };

        var (code, stdout, _) = await FfmpegLocator.RunAsync(ffprobe, args, ProbeTimeout, cancellationToken)
            .ConfigureAwait(false);

        if (code != 0 || string.IsNullOrWhiteSpace(stdout))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(stdout);
            var root = doc.RootElement;

            double? durationSec = null;
            if (root.TryGetProperty("format", out var format) &&
                format.TryGetProperty("duration", out var durEl) &&
                durEl.ValueKind == JsonValueKind.String &&
                double.TryParse(durEl.GetString(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var sec))
            {
                durationSec = sec;
            }

            int? w = null;
            int? h = null;
            double? avgFps = null;
            long? nbFrames = null;

            if (root.TryGetProperty("streams", out var streams) && streams.ValueKind == JsonValueKind.Array)
            {
                foreach (var stream in streams.EnumerateArray())
                {
                    if (stream.TryGetProperty("codec_type", out var ct) && ct.GetString() == "video")
                    {
                        if (stream.TryGetProperty("width", out var ww) && ww.TryGetInt32(out var wi))
                            w = wi;
                        if (stream.TryGetProperty("height", out var hh) && hh.TryGetInt32(out var hi))
                            h = hi;

                        if (stream.TryGetProperty("r_frame_rate", out var rfr) && rfr.ValueKind == JsonValueKind.String)
                            avgFps = ParseFraction(rfr.GetString());

                        if (stream.TryGetProperty("nb_frames", out var nbf) && nbf.ValueKind == JsonValueKind.String &&
                            long.TryParse(nbf.GetString(), System.Globalization.NumberStyles.Integer,
                                System.Globalization.CultureInfo.InvariantCulture, out var nb))
                        {
                            nbFrames = nb;
                        }

                        break;
                    }
                }
            }

            return new VideoFileMetadata(
                FilePath: null,
                WidthPixels: w,
                HeightPixels: h,
                DurationSeconds: durationSec,
                ReportedAverageFrameRate: avgFps,
                EstimatedFpsFromContent: null,
                TotalFrameCount: nbFrames);
        }
        catch
        {
            return null;
        }
    }

    private static (int? WidthPixels, int? HeightPixels, double? Fps, long? FrameCount) TryOpenCvProbe(string path)
    {
        try
        {
            using var cap = new VideoCapture(path, VideoCaptureAPIs.ANY);
            if (!cap.IsOpened())
                return default;

            var w = (int)cap.Get(VideoCaptureProperties.FrameWidth);
            var h = (int)cap.Get(VideoCaptureProperties.FrameHeight);
            var fps = cap.Get(VideoCaptureProperties.Fps);
            var fc = (long)cap.Get(VideoCaptureProperties.FrameCount);

            if (w <= 0 || h <= 0)
                return default;

            var fpsOrNull = fps > 1e-3 ? fps : (double?)null;
            var fcOrNull = fc > 0 ? fc : (long?)null;

            return (w, h, fpsOrNull, fcOrNull);
        }
        catch
        {
            return default;
        }
    }

    private static double? ParseFraction(string? frac)
    {
        if (string.IsNullOrWhiteSpace(frac))
            return null;
        var parts = frac.Split('/');
        if (parts.Length != 2)
            return null;
        if (!double.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var a))
            return null;
        if (!double.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var b) || b < 1e-9)
            return null;
        return a / b;
    }
}
