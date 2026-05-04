using AeroTestBench.RealDrone.Internal;
using AeroTestBench.RealDrone.Models;
using OpenCvSharp;

namespace AeroTestBench.RealDrone.Video;

/// <summary>
/// Reads **recorded** drone video in three ways:
/// <list type="bullet">
/// <item><description><b>OpenCV</b> (recommended): opens the MP4/MOV as a local file and decodes frame-by-frame.</description></item>
/// <item><description><b>FFmpeg PNG extract</b> (fallback): explodes the clip to temporary PNGs — needs <c>ffmpeg</c> on PATH.</description></item>
/// <item><description><b>Image folder</b>: reads pre-exported frames (no decode).</description></item>
/// </list>
/// This class never sends flight-control commands; it only reads pixels you already recorded.
/// </summary>
public sealed class RecordedVideoReader : IAsyncDisposable
{
    private enum ReaderBackend
    {
        ImageSequence,
        FfmpegExtracted,
        OpenCvCapture,
    }

    private readonly ReaderBackend _backend;
    private readonly string? _tempDirectoryToDelete;
    private readonly string[]? _framePaths;
    private readonly VideoCapture? _capture;
    private readonly string? _opencvVideoPath;
    private readonly int? _opencvWidth;
    private readonly int? _opencvHeight;
    private readonly double? _opencvFps;
    private readonly long? _opencvFrameCountEstimate;
    private readonly int? _maxDecodedFrames;
    private readonly double _nominalFpsHint;

    private RecordedVideoReader(
        ReaderBackend backend,
        string? tempToDelete,
        string[]? framePaths,
        VideoCapture? capture,
        string? opencvPath,
        int? opencvW,
        int? opencvH,
        double? opencvFps,
        long? opencvFc,
        int? maxDecodedFrames,
        double nominalFpsHint)
    {
        _backend = backend;
        _tempDirectoryToDelete = tempToDelete;
        _framePaths = framePaths;
        _capture = capture;
        _opencvVideoPath = opencvPath;
        _opencvWidth = opencvW;
        _opencvHeight = opencvH;
        _opencvFps = opencvFps;
        _opencvFrameCountEstimate = opencvFc;
        _maxDecodedFrames = maxDecodedFrames;
        _nominalFpsHint = nominalFpsHint;
    }

    /// <summary>Nominal FPS used by <see cref="Metrics.StreamQualityAnalyzer"/> / <see cref="Metrics.DropoutDetector"/> heuristics.</summary>
    public double NominalFramesPerSecondHint => _nominalFpsHint;

    /// <summary>Frame files on disk (PNG paths after FFmpeg, or your image sequence). For OpenCV this is a single-element list: the video path.</summary>
    public IReadOnlyList<string> FramePaths =>
        _backend == ReaderBackend.OpenCvCapture && _opencvVideoPath is not null
            ? new[] { _opencvVideoPath }
            : _framePaths ?? Array.Empty<string>();

    /// <summary>OpenCV: width from the capture handle. Null for image-only backends.</summary>
    public int? VideoWidthPixels => _opencvWidth;

    /// <summary>OpenCV: height from the capture handle.</summary>
    public int? VideoHeightPixels => _opencvHeight;

    /// <summary>OpenCV: FPS property from the container (may be 0 for exotic files).</summary>
    public double? ContainerReportedFps => _opencvFps;

    /// <summary>OpenCV: demuxer frame-count estimate (often right; sometimes -1 / 0 for streams).</summary>
    public long? EstimatedTotalFrameCount => _opencvFrameCountEstimate;

    /// <summary>Build a reader over an existing image sequence (no FFmpeg / OpenCV video decode).</summary>
    public static RecordedVideoReader FromImageFolder(RecordedImageSequenceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!Directory.Exists(options.DirectoryPath))
            throw new DirectoryNotFoundException($"Frame directory not found: {options.DirectoryPath}");

        var files = Directory.GetFiles(options.DirectoryPath, options.SearchPattern)
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
        {
            throw new InvalidOperationException(
                $"No files matching '{options.SearchPattern}' in '{options.DirectoryPath}'. " +
                "Use zero-padded names so alphabetical order matches time order.");
        }

        return new RecordedVideoReader(
            ReaderBackend.ImageSequence,
            tempToDelete: null,
            framePaths: files,
            capture: null,
            opencvPath: null,
            opencvW: null,
            opencvH: null,
            opencvFps: null,
            opencvFc: files.Length,
            maxDecodedFrames: null,
            nominalFpsHint: options.NominalFramesPerSecondHint);
    }

    /// <summary>
    /// Opens a local video file with **OpenCV** and reads frames sequentially (true frame-by-frame decode).
    /// </summary>
    /// <param name="nominalFpsHintFromMetadata">
    /// Optional FPS from <see cref="VideoMetadataReader"/> (often better than OpenCV alone for VFR phone clips).
    /// </param>
    public static Task<RecordedVideoReader> OpenLocalVideoFileAsync(
        string videoFilePath,
        RecordedVideoReaderOptions? options = null,
        double? nominalFpsHintFromMetadata = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => OpenLocalVideoFileCore(videoFilePath, options ?? new RecordedVideoReaderOptions(), nominalFpsHintFromMetadata), cancellationToken);

    private static RecordedVideoReader OpenLocalVideoFileCore(
        string videoFilePath,
        RecordedVideoReaderOptions options,
        double? nominalFpsHintFromMetadata)
    {
        if (string.IsNullOrWhiteSpace(videoFilePath))
            throw new ArgumentException("Video path is required.", nameof(videoFilePath));
        if (!File.Exists(videoFilePath))
            throw new FileNotFoundException("Video file not found.", videoFilePath);

        var capture = new VideoCapture(videoFilePath, VideoCaptureAPIs.ANY);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new InvalidOperationException(
                $"OpenCV could not open '{videoFilePath}'. Install a recent OpenCV runtime (see AeroTestBench.RealDrone.csproj) " +
                "or try FFmpeg extraction via FromVideoFileAsync if the codec is exotic.");
        }

        var w = (int)capture.Get(VideoCaptureProperties.FrameWidth);
        var h = (int)capture.Get(VideoCaptureProperties.FrameHeight);
        var fps = capture.Get(VideoCaptureProperties.Fps);
        var fc = (long)capture.Get(VideoCaptureProperties.FrameCount);

        var fpsHint = nominalFpsHintFromMetadata is { } m && m > 1e-3
            ? m
            : fps > 1e-3
                ? fps
                : 30.0;

        return new RecordedVideoReader(
            ReaderBackend.OpenCvCapture,
            tempToDelete: null,
            framePaths: null,
            capture: capture,
            opencvPath: Path.GetFullPath(videoFilePath),
            opencvW: w > 0 ? w : null,
            opencvH: h > 0 ? h : null,
            opencvFps: fps > 1e-3 ? fps : null,
            opencvFc: fc > 0 ? fc : null,
            maxDecodedFrames: options.MaxDecodedFrames,
            nominalFpsHint: fpsHint);
    }

    /// <summary>
    /// Extracts frames to a temporary directory using FFmpeg, then reads them like an image folder (no OpenCV decode).
    /// </summary>
    public static async Task<RecordedVideoReader> FromVideoFileAsync(
        string videoFilePath,
        RecordedVideoReaderOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(videoFilePath))
            throw new ArgumentException("Video path is required.", nameof(videoFilePath));
        if (!File.Exists(videoFilePath))
            throw new FileNotFoundException("Video file not found.", videoFilePath);

        if (!FfmpegLocator.TryGetFfmpeg(out var ffmpeg))
        {
            throw new InvalidOperationException(
                "Could not find 'ffmpeg' on PATH (or AEROTB_FFMPEG). Install FFmpeg from https://ffmpeg.org " +
                "or use OpenLocalVideoFileAsync for direct decode.");
        }

        var temp = Path.Combine(Path.GetTempPath(), "aerotb_reldrone_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);

        var fps = Math.Clamp(options.MaxFramesPerSecond, 1, 120);
        var outPattern = Path.Combine(temp, "frame_%06d.png");
        var args = new List<string>
        {
            "-hide_banner",
            "-loglevel",
            "error",
            "-nostdin",
            "-i",
            videoFilePath,
            "-vf",
            $"fps={fps}",
            "-y",
            outPattern,
        };

        var (code, _, err) = await FfmpegLocator.RunAsync(ffmpeg, args, options.FfmpegTimeout, cancellationToken)
            .ConfigureAwait(false);

        if (code != 0)
        {
            TryDeleteDir(temp);
            throw new InvalidOperationException($"ffmpeg failed (exit {code}): {err}");
        }

        var files = Directory.GetFiles(temp, "frame_*.png")
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
        {
            TryDeleteDir(temp);
            throw new InvalidOperationException("FFmpeg produced no frame files.");
        }

        return new RecordedVideoReader(
            ReaderBackend.FfmpegExtracted,
            tempToDelete: temp,
            framePaths: files,
            capture: null,
            opencvPath: null,
            opencvW: null,
            opencvH: null,
            opencvFps: null,
            opencvFc: files.Length,
            maxDecodedFrames: null,
            nominalFpsHint: fps);
    }

    /// <summary>Yields one <see cref="VideoFrameMetric"/> per decoded or enumerated frame.</summary>
    public async IAsyncEnumerable<VideoFrameMetric> ReadFramesAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        switch (_backend)
        {
            case ReaderBackend.ImageSequence:
            case ReaderBackend.FfmpegExtracted:
                await foreach (var f in ReadImageListAsync(cancellationToken).ConfigureAwait(false))
                    yield return f;
                yield break;

            case ReaderBackend.OpenCvCapture:
                await foreach (var f in ReadOpenCvAsync(cancellationToken).ConfigureAwait(false))
                    yield return f;
                yield break;

            default:
                yield break;
        }
    }

    private async IAsyncEnumerable<VideoFrameMetric> ReadImageListAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        long index = 0;
        foreach (var path in _framePaths ?? Array.Empty<string>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var now = DateTimeOffset.UtcNow;
            yield return new VideoFrameMetric(
                FrameIndex: index++,
                ReceivedAtUtc: now,
                SourcePath: path,
                InterFrameMsSincePrevious: null,
                SuspectedDropout: false,
                RollingMeanFpsHz: 0.0,
                MediaTimestampMsSinceStart: null);
            await Task.Yield();
        }
    }

    private async IAsyncEnumerable<VideoFrameMetric> ReadOpenCvAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (_capture is null || _opencvVideoPath is null)
            yield break;

        using var mat = new Mat();
        long index = 0;
        while (_capture.Read(mat) && !mat.Empty())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var posMsec = _capture.Get(VideoCaptureProperties.PosMsec);
            // POS_MSEC can be 0 at the first frame — that is still a valid media timestamp.
            double? mediaMs = posMsec >= 0 ? posMsec : null;

            var now = DateTimeOffset.UtcNow;
            yield return new VideoFrameMetric(
                FrameIndex: index++,
                ReceivedAtUtc: now,
                SourcePath: _opencvVideoPath,
                InterFrameMsSincePrevious: null,
                SuspectedDropout: false,
                RollingMeanFpsHz: 0.0,
                MediaTimestampMsSinceStart: mediaMs);

            if (_maxDecodedFrames is { } cap && index >= cap)
                break;

            await Task.Yield();
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (_tempDirectoryToDelete is not null)
            TryDeleteDir(_tempDirectoryToDelete);

        _capture?.Release();
        _capture?.Dispose();
        return ValueTask.CompletedTask;
    }

    private static void TryDeleteDir(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // Best effort.
        }
    }
}
