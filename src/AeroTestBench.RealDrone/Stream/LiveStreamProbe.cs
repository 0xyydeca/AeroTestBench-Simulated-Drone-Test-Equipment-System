using System.Diagnostics;
using System.Text.Json;
using OpenCvSharp;

namespace AeroTestBench.RealDrone.Stream;

/// <summary>
/// <para>
/// Optional <b>read-only</b> live stream probe: opens each configured URL with OpenCV's FFmpeg-backed
/// <see cref="VideoCapture"/> and counts decoded frames for a short window. It does <b>not</b> send
/// flight-control packets, bypass authentication, or crawl the Internet — only URLs you list (that
/// pass <see cref="RealDroneStreamEndpointPolicy"/>) on a network <b>you</b> joined (e.g. your drone's WiFi AP).
/// </para>
/// <para>
/// Vendor stream paths differ by model; edit <c>config/real_drone_stream_candidates.json</c> to match
/// your airframe after reading its manual / app network screen.
/// </para>
/// </summary>
public sealed class LiveStreamProbe
{
    /// <summary>Wall-clock time to attempt reading frames per candidate (default 5 seconds).</summary>
    public TimeSpan ReadWindowPerCandidate { get; init; } = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Loads <see cref="RealDroneStreamCandidatesDocument"/> from a JSON file on disk.</summary>
    public static RealDroneStreamCandidatesDocument LoadCandidatesFromJson(string jsonFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jsonFilePath);
        var full = Path.GetFullPath(jsonFilePath);
        if (!File.Exists(full))
            throw new FileNotFoundException("Stream candidates JSON not found.", full);

        var json = File.ReadAllText(full);
        var doc = JsonSerializer.Deserialize<RealDroneStreamCandidatesDocument>(json, JsonOptions);
        return doc ?? new RealDroneStreamCandidatesDocument();
    }

    /// <summary>
    /// Resolves the default candidates file: <c>AEROTB_REAL_DRONE_STREAM_CANDIDATES</c> if set, else
    /// <c>config/real_drone_stream_candidates.json</c> under the current directory (walking parents) or next to the app.
    /// </summary>
    public static string? TryResolveDefaultCandidatesPath()
    {
        var env = Environment.GetEnvironmentVariable("AEROTB_REAL_DRONE_STREAM_CANDIDATES");
        if (!string.IsNullOrWhiteSpace(env))
        {
            var e = Path.GetFullPath(env.Trim());
            if (File.Exists(e))
                return e;
        }

        foreach (var root in SearchRoots())
        {
            var p = Path.Combine(root, "config", "real_drone_stream_candidates.json");
            if (File.Exists(p))
                return Path.GetFullPath(p);
        }

        return null;
    }

    private static IEnumerable<string> SearchRoots()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            var s = dir.FullName.TrimEnd(Path.DirectorySeparatorChar);
            if (seen.Add(s))
                yield return s;
        }

        var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        if (seen.Add(baseDir))
            yield return baseDir;
    }

    /// <summary>
    /// Probes each candidate in order. Stops after the first successful read unless <paramref name="tryAll"/> is <c>true</c>.
    /// Skipped URLs (policy) still produce a <see cref="StreamConnectionResult"/> with <see cref="StreamConnectionResult.Succeeded"/> <c>false</c>.
    /// </summary>
    public async Task<IReadOnlyList<StreamConnectionResult>> ProbeCandidatesAsync(
        IEnumerable<StreamEndpointCandidate> candidates,
        bool tryAll,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var list = new List<StreamConnectionResult>();
        foreach (var c in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(c.Url))
                continue;

            Uri uri;
            try
            {
                uri = new Uri(c.Url.Trim(), UriKind.Absolute);
            }
            catch (UriFormatException ex)
            {
                list.Add(new StreamConnectionResult
                {
                    Endpoint = new Uri("about:blank", UriKind.Absolute),
                    Succeeded = false,
                    FrameCount = 0,
                    SampleWallDuration = TimeSpan.Zero,
                    ErrorDetail = $"Invalid URL '{c.Url}': {ex.Message}",
                });
                continue;
            }

            if (!RealDroneStreamEndpointPolicy.IsPermitted(uri, out var deny))
            {
                list.Add(new StreamConnectionResult
                {
                    Endpoint = uri,
                    Succeeded = false,
                    FrameCount = 0,
                    SampleWallDuration = TimeSpan.Zero,
                    ErrorDetail = deny ?? "Endpoint not permitted by local-network policy.",
                });
                continue;
            }

            var one = await Task.Run(() => ProbeOneOpenCv(uri, ReadWindowPerCandidate, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            list.Add(one);

            if (one.Succeeded && !tryAll)
                break;
        }

        return list;
    }

    private static StreamConnectionResult ProbeOneOpenCv(Uri endpoint, TimeSpan window, CancellationToken cancellationToken)
    {
        var url = endpoint.AbsoluteUri;
        var sw = Stopwatch.StartNew();
        try
        {
            using var cap = new VideoCapture(url, VideoCaptureAPIs.FFMPEG);
            if (!cap.IsOpened())
            {
                sw.Stop();
                return new StreamConnectionResult
                {
                    Endpoint = endpoint,
                    Succeeded = false,
                    FrameCount = 0,
                    SampleWallDuration = sw.Elapsed,
                    ErrorDetail = "OpenCV could not open this URL (FFmpeg transport). Wrong address, port closed, or stream requires credentials this tool does not supply.",
                };
            }

            using var mat = new Mat();
            var frames = 0;
            int? w = null;
            int? h = null;
            while (sw.Elapsed < window)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!cap.Read(mat) || mat.Empty())
                {
                    Thread.Sleep(2);
                    continue;
                }

                frames++;
                if (mat.Width > 0 && mat.Height > 0)
                {
                    w = mat.Width;
                    h = mat.Height;
                }
            }

            sw.Stop();
            var elapsed = sw.Elapsed.TotalSeconds > 1e-6 ? sw.Elapsed.TotalSeconds : 1e-6;
            var fps = frames > 0 ? frames / elapsed : (double?)null;

            return new StreamConnectionResult
            {
                Endpoint = endpoint,
                Succeeded = frames > 0,
                FrameCount = frames,
                ResolutionWidth = w,
                ResolutionHeight = h,
                EstimatedFps = fps,
                SampleWallDuration = sw.Elapsed,
                ErrorDetail = frames == 0 ? "Opened but no frames decoded within the sample window (stream idle, wrong URL, or incompatible payload)." : null,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new StreamConnectionResult
            {
                Endpoint = endpoint,
                Succeeded = false,
                FrameCount = 0,
                SampleWallDuration = sw.Elapsed,
                ErrorDetail = ex.Message,
            };
        }
    }
}
