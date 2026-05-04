// AeroTestBench.RealDrone.Cli — beginner-friendly commands for local recordings (KY UFO, phone screen capture, etc.).
//
// From repository root (recommended):
//   dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-video ./data/real_drone/session1.mp4
//   dotnet run --project src/AeroTestBench.RealDrone.Cli -- metadata ./data/real_drone/session1.mp4
//   dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-video ./data/real_drone/session1.mp4 --csv ./data/real_drone/session1_analysis.csv
//   dotnet run --project src/AeroTestBench.RealDrone.Cli -- probe-live-stream [--config path] [--try-all]
//   dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-live-stream [--endpoint URL] [--duration 30] [--csv path] [--expected-fps 30] [--dropout-threshold-ms]
//   dotnet run --project src/AeroTestBench.RealDrone.Cli -- compare-real-sim --real ./data/real_drone/session1_analysis.csv --sim ./data/sim/session1_sim.csv
//
// Optional: --device KY-UFO-LAB --max-frames 500
//
// If your shell is already in src/:
//   dotnet run --project AeroTestBench.RealDrone.Cli -- metadata ../data/real_drone/session1.mp4

using System.Globalization;
using AeroTestBench.Core.Models;
using AeroTestBench.RealDrone.Analysis;
using AeroTestBench.RealDrone.Export;
using AeroTestBench.RealDrone.Import;
using AeroTestBench.RealDrone.Models;
using AeroTestBench.RealDrone.Stream;
using AeroTestBench.RealDrone.Video;

void PrintGlobalUsage()
{
    Console.Error.WriteLine(
        """
        AeroTestBench.RealDrone.Cli — quick tools for recorded drone / phone video (observation only; no flight control).

        Commands:
          analyze-video <file> [--csv <path>] [--device <id>] [--max-frames <n>]
              Decode the video with OpenCV, measure frame timing / dropouts, optional CSV export.

          metadata <file>
              Print duration, resolution, frame count, and FPS hints using ffprobe + OpenCV (no full decode).

          probe-live-stream [--config <path>] [--try-all]
              OPTIONAL: while connected to YOUR drone WiFi, try URLs from config/real_drone_stream_candidates.json
              (or --config). Opens each with OpenCV/FFmpeg for 5 seconds; stops after the first working stream
              unless --try-all. Only private LAN addresses are allowed — no public-IP scanning.

          analyze-live-stream [--endpoint <url>] [--duration <sec>] [--csv <path>] [--expected-fps <n>] [--dropout-threshold-ms <ms>] [--config <path>]
              Connects to a local stream (or runs probe first if --endpoint is omitted), samples for --duration
              (default 30 s), measures FPS / gaps / dropouts / quality score, exports CSV, and prints RealDroneTelemetry summary.

          compare-real-sim --real <per_frame_csv> --sim <telemetry_csv> [--expected-real-fps <n>] [--expected-sim-hz <n>] [--report-csv <path>]
              Compare real analysis export vs simulated TelemetryFrame CSV; appends one row to data/comparisons/real_vs_sim_report.csv by default.

        Examples:
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-video ./session.mp4
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- metadata ./session.mp4
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-video ./session.mp4 --csv ./session_analysis.csv
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- probe-live-stream
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- probe-live-stream --try-all
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-live-stream --duration 30
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-live-stream --endpoint rtsp://192.168.1.1/live --csv ./live.csv
          dotnet run --project src/AeroTestBench.RealDrone.Cli -- compare-real-sim --real ./data/real_drone/session1_analysis.csv --sim ./data/sim/session1_sim.csv

        Tips:
          - Use quotes if the path contains spaces: "./my captures/session 1.mp4"
          - On macOS you may need an extra OpenCV native package; see src/AeroTestBench.RealDrone/Docs/overview.txt
          - Installing ffmpeg/ffprobe on PATH improves metadata when OpenCV alone is unsure.
        """);
}

string? GetArg(string[] args, string name)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            return args[i + 1];
    }

    return null;
}

int? ParseIntArg(string? s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

double? ParseDoubleArg(string? s) =>
    double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : null;

bool ArgsContains(string[] args, string flag) =>
    args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

void EnsureParentDirectoryExists(string filePath)
{
    var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
    if (!string.IsNullOrEmpty(dir))
        Directory.CreateDirectory(dir);
}

void PrintFileMissing(string path)
{
    var full = Path.GetFullPath(path);
    Console.Error.WriteLine("Could not find that video file.");
    Console.Error.WriteLine($"  Path given: {path}");
    Console.Error.WriteLine($"  Resolved:   {full}");
    Console.Error.WriteLine("Check that:");
    Console.Error.WriteLine("  - The path is correct (typos, wrong folder).");
    Console.Error.WriteLine("  - You used quotes if the file name has spaces.");
    Console.Error.WriteLine("  - Your terminal's current directory is what you expect (relative paths start here).");
}

void PrintMetadataTable(VideoFileMetadata m)
{
    var duration = m.DurationSeconds is { } sec && sec > 0
        ? FormattableString.Invariant($"{sec:F2} s")
        : "(unknown — try installing ffprobe, or open the file in a player to confirm it is a valid video)";

    var res = m.WidthPixels is { } w && m.HeightPixels is { } h
        ? FormattableString.Invariant($"{w} x {h}")
        : "(unknown)";

    var totalFrames = m.TotalFrameCount is { } tf && tf > 0
        ? tf.ToString(CultureInfo.InvariantCulture)
        : "(unknown — container may not report frame count)";

    var estFps = m.EstimatedFpsFromContent is { } ef && ef > 1e-3
        ? FormattableString.Invariant($"{ef:F2} Hz")
        : "(unknown)";

    var reported = m.ReportedAverageFrameRate is { } rf && rf > 1e-3
        ? FormattableString.Invariant($"{rf:F2} Hz (from container)")
        : "(not reported)";

    Console.WriteLine();
    Console.WriteLine("=== Video metadata (read-only) ===");
    Console.WriteLine(FormattableString.Invariant($"{("Video file:"),-22} {m.FilePath ?? "(path not set)"}"));
    Console.WriteLine(FormattableString.Invariant($"{("Duration:"),-22} {duration}"));
    Console.WriteLine(FormattableString.Invariant($"{("Resolution:"),-22} {res}"));
    Console.WriteLine(FormattableString.Invariant($"{("Total frames (hint):"),-22} {totalFrames}"));
    Console.WriteLine(FormattableString.Invariant($"{("Estimated FPS:"),-22} {estFps}"));
    Console.WriteLine(FormattableString.Invariant($"{("Reported avg FPS:"),-22} {reported}"));
    Console.WriteLine();
}

void PrintAnalysisSummary(RealDroneAnalysisResult r, string csvPath, string videoPathArg)
{
    var m = r.FileMetadata;
    var q = r.StreamQuality;
    var fullVideo = Path.GetFullPath(videoPathArg);

    var duration = m?.DurationSeconds is { } ds && ds > 0
        ? FormattableString.Invariant($"{ds:F2} s")
        : q.ContainerDuration is { } cd
            ? FormattableString.Invariant($"{cd.TotalSeconds:F2} s (from analysis span)")
            : "(unknown)";

    var res = m?.WidthPixels is { } w && m?.HeightPixels is { } h
        ? FormattableString.Invariant($"{w} x {h}")
        : "(unknown)";

    var totalFrames = m?.TotalFrameCount is { } tf && tf > 0
        ? tf.ToString(CultureInfo.InvariantCulture)
        : FormattableString.Invariant($"{q.FrameCount} (decoded / analyzed frames; file total not reported)");

    var estFps = m?.EstimatedFpsFromContent is { } ef && ef > 1e-3
        ? FormattableString.Invariant($"{ef:F2} Hz (from metadata)")
        : FormattableString.Invariant($"{q.MeanFps:F2} Hz (mean observed from frame gaps)");

    Console.WriteLine();
    Console.WriteLine("=== Video analysis ===");
    Console.WriteLine(FormattableString.Invariant($"{("Video file:"),-28} {fullVideo}"));
    Console.WriteLine(FormattableString.Invariant($"{("Duration:"),-28} {duration}"));
    Console.WriteLine(FormattableString.Invariant($"{("Resolution:"),-28} {res}"));
    Console.WriteLine(FormattableString.Invariant($"{("Total frames:"),-28} {totalFrames}"));
    Console.WriteLine(FormattableString.Invariant($"{("Estimated FPS:"),-28} {estFps}"));
    Console.WriteLine(FormattableString.Invariant($"{("Dropout count:"),-28} {q.SuspectedDropoutCount} (heuristic)"));
    Console.WriteLine(FormattableString.Invariant($"{("Longest dropout:"),-28} {r.LongestSuspectedDropoutGapMs:F1} ms (largest gap among suspected dropouts; 0 if none)"));
    Console.WriteLine(FormattableString.Invariant($"{("Stream quality score:"),-28} {r.StreamQualityScore} / 100 (higher = smoother cadence)"));
    Console.WriteLine(FormattableString.Invariant($"{("Output CSV path:"),-28} {Path.GetFullPath(csvPath)}"));
    Console.WriteLine();
}

void PrintRealVsSimReport(RealVsSimComparisonReport r, string reportCsvPath)
{
    Console.WriteLine();
    Console.WriteLine("=== Real vs simulated comparison ===");
    Console.WriteLine(FormattableString.Invariant($"{("Session ID:"),-36} {r.SessionId:D}"));
    Console.WriteLine(FormattableString.Invariant($"{("Real FPS (observed):"),-36} {r.RealFps?.ToString("F2", CultureInfo.InvariantCulture) ?? "n/a"}"));
    Console.WriteLine(FormattableString.Invariant($"{("Simulated FPS (link cadence):"),-36} {r.SimulatedFps?.ToString("F2", CultureInfo.InvariantCulture) ?? "n/a"}"));
    Console.WriteLine(FormattableString.Invariant($"{("FPS difference (real − sim):"),-36} {r.FpsDifference?.ToString("F2", CultureInfo.InvariantCulture) ?? "n/a"}"));
    Console.WriteLine(FormattableString.Invariant($"{("Real dropout count:"),-36} {r.RealDropoutCount}"));
    Console.WriteLine(FormattableString.Invariant($"{("Simulated dropout count:"),-36} {r.SimulatedDropoutCount}"));
    Console.WriteLine(FormattableString.Invariant($"{("Dropout difference (real − sim):"),-36} {r.DropoutDifference}"));
    Console.WriteLine(FormattableString.Invariant($"{("Real quality score:"),-36} {r.RealQualityScore} / 100"));
    Console.WriteLine(FormattableString.Invariant($"{("Simulated quality score:"),-36} {r.SimulatedQualityScore} / 100"));
    Console.WriteLine(FormattableString.Invariant($"{("Aggregate report CSV:"),-36} {Path.GetFullPath(reportCsvPath)}"));
    Console.WriteLine();
    Console.WriteLine("Summary:");
    Console.WriteLine(r.Summary);
    Console.WriteLine();
    Console.WriteLine("Recommended model adjustments:");
    Console.WriteLine(r.RecommendedModelAdjustments);
    Console.WriteLine();
}

void PrintLiveStreamAnalysisOutcome(LiveStreamAnalysisOutcome o)
{
    var r = o.Analysis;
    var q = r.StreamQuality;
    var m = r.FileMetadata;
    var tel = o.SessionTelemetry;

    var res = m?.WidthPixels is { } w && m?.HeightPixels is { } h
        ? FormattableString.Invariant($"{w} x {h}")
        : "(unknown)";

    var estFps = m?.EstimatedFpsFromContent is { } ef && ef > 1e-3
        ? FormattableString.Invariant($"{ef:F2} Hz")
        : FormattableString.Invariant($"{q.MeanFps:F2} Hz (mean from gaps)");

    Console.WriteLine();
    Console.WriteLine("=== Live stream analysis (read-only) ===");
    Console.WriteLine(FormattableString.Invariant($"{("Discovery used:"),-32} {(o.UsedCandidateDiscovery ? "yes (probe picked URL)" : "no (--endpoint))")}"));
    Console.WriteLine(FormattableString.Invariant($"{("Stream URL:"),-32} {o.EndpointUsed}"));
    Console.WriteLine(FormattableString.Invariant($"{("Frames received:"),-32} {q.FrameCount}"));
    Console.WriteLine(FormattableString.Invariant($"{("Estimated FPS:"),-32} {estFps}"));
    Console.WriteLine(FormattableString.Invariant($"{("Analysis span (wall):"),-32} {q.AnalysisWallDuration.ToString(@"hh\:mm\:ss\.fff", CultureInfo.InvariantCulture)}"));
    Console.WriteLine(FormattableString.Invariant($"{("Dropout count (heuristic):"),-32} {q.SuspectedDropoutCount}"));
    Console.WriteLine(FormattableString.Invariant($"{("Longest dropout gap:"),-32} {r.LongestSuspectedDropoutGapMs:F1} ms"));
    Console.WriteLine(FormattableString.Invariant($"{("Resolution:"),-32} {res}"));
    Console.WriteLine(FormattableString.Invariant($"{("Stream quality score:"),-32} {r.StreamQualityScore} / 100"));
    Console.WriteLine(FormattableString.Invariant($"{("RealDroneTelemetry status:"),-32} {tel.ConnectionStatus}"));
    if (!string.IsNullOrWhiteSpace(tel.Notes))
        Console.WriteLine(FormattableString.Invariant($"{("RealDroneTelemetry notes:"),-32} {tel.Notes}"));
    if (o.ExportedCsvPath is not null)
        Console.WriteLine(FormattableString.Invariant($"{("CSV export:"),-32} {o.ExportedCsvPath}"));
    Console.WriteLine();
}

try
{
    var argv = Environment.GetCommandLineArgs().Skip(1).ToArray();
    if (argv.Length < 1)
    {
        PrintGlobalUsage();
        return 0;
    }

    var verb = argv[0];
    if (string.Equals(verb, "help", StringComparison.OrdinalIgnoreCase)
        || string.Equals(verb, "-h", StringComparison.OrdinalIgnoreCase)
        || string.Equals(verb, "--help", StringComparison.OrdinalIgnoreCase))
    {
        PrintGlobalUsage();
        return 0;
    }

    if (string.Equals(verb, "metadata", StringComparison.OrdinalIgnoreCase))
    {
        if (argv.Length < 2)
        {
            Console.Error.WriteLine("Missing video path. Example: ... -- metadata ./data/real_drone/session1.mp4");
            return 1;
        }

        var path = argv[1];
        if (!File.Exists(path))
        {
            PrintFileMissing(path);
            return 2;
        }

        var reader = new VideoMetadataReader();
        var meta = await reader.TryReadCompleteAsync(path, CancellationToken.None).ConfigureAwait(false);
        if (meta is null)
        {
            Console.Error.WriteLine("Could not read metadata for this file.");
            Console.Error.WriteLine("Common causes:");
            Console.Error.WriteLine("  - The file is not a supported video, or it is corrupted.");
            Console.Error.WriteLine("  - ffprobe is not on PATH (install FFmpeg) and OpenCV could not open the file.");
            Console.Error.WriteLine("  - On macOS, the OpenCV native runtime for OpenCvSharp may be missing (see Docs/overview.txt).");
            return 3;
        }

        PrintMetadataTable(meta);
        return 0;
    }

    if (string.Equals(verb, "analyze-video", StringComparison.OrdinalIgnoreCase))
    {
        if (argv.Length < 2)
        {
            Console.Error.WriteLine("Missing video path. Example: ... -- analyze-video ./data/real_drone/session1.mp4");
            return 1;
        }

        var videoPath = argv[1];
        if (!File.Exists(videoPath))
        {
            PrintFileMissing(videoPath);
            return 2;
        }

        var device = GetArg(argv, "--device") ?? "KY-UFO-LAB";
        var maxFrames = ParseIntArg(GetArg(argv, "--max-frames"));

        var dir = Path.GetDirectoryName(Path.GetFullPath(videoPath)) ?? ".";
        var baseName = Path.GetFileNameWithoutExtension(videoPath);
        var defaultCsv = Path.Combine(dir, baseName + "_analysis.csv");
        var csvPath = GetArg(argv, "--csv") ?? defaultCsv;

        var readOpts = new RecordedVideoReaderOptions { MaxDecodedFrames = maxFrames };

        RealDroneAnalysisResult result;
        try
        {
            var analyzer = new RealDroneAnalyzer();
            result = await analyzer.AnalyzeLocalVideoFileAsync(videoPath, device, readOpts, maxFrames, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (DllNotFoundException ex)
        {
            Console.Error.WriteLine("OpenCV native library could not be loaded (DllNotFoundException).");
            Console.Error.WriteLine($"Detail: {ex.Message}");
            Console.Error.WriteLine("Fix: install the OpenCvSharp runtime for your OS (see AeroTestBench.RealDrone.csproj and Docs/overview.txt).");
            return 4;
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine("The video could not be opened for decoding.");
            Console.Error.WriteLine($"Detail: {ex.Message}");
            Console.Error.WriteLine("Try: a different export format from the KY UFO app, re-encode with HandBrake/FFmpeg, or use metadata to confirm the file is readable.");
            return 5;
        }

        EnsureParentDirectoryExists(csvPath);
        await new RealDroneCsvExporter { IncludeSummaryPreamble = true }
            .ExportAsync(result, csvPath, CancellationToken.None)
            .ConfigureAwait(false);

        PrintAnalysisSummary(result, csvPath, videoPath);
        return 0;
    }

    if (string.Equals(verb, "probe-live-stream", StringComparison.OrdinalIgnoreCase))
    {
        var tryAll = ArgsContains(argv, "--try-all");
        var configPath = GetArg(argv, "--config") ?? LiveStreamProbe.TryResolveDefaultCandidatesPath();
        if (string.IsNullOrWhiteSpace(configPath))
        {
            Console.Error.WriteLine("Could not find stream candidates JSON.");
            Console.Error.WriteLine("  Set AEROTB_REAL_DRONE_STREAM_CANDIDATES to a file path, or place");
            Console.Error.WriteLine("  config/real_drone_stream_candidates.json under the current directory (or repo root).");
            return 2;
        }

        RealDroneStreamCandidatesDocument doc;
        try
        {
            doc = LiveStreamProbe.LoadCandidatesFromJson(configPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to read candidates file: {configPath}");
            Console.Error.WriteLine(ex.Message);
            return 3;
        }

        if (doc.Candidates.Count == 0)
        {
            Console.Error.WriteLine("The candidates file contains no entries.");
            return 4;
        }

        Console.WriteLine();
        Console.WriteLine("=== Live stream probe (read-only) ===");
        Console.WriteLine("Use only on YOUR drone WiFi or another private network you are authorized to use.");
        Console.WriteLine("This tool does not bypass authentication, attack unrelated networks, or scan public address space.");
        Console.WriteLine(FormattableString.Invariant($"Candidates file: {Path.GetFullPath(configPath)}"));
        if (!string.IsNullOrWhiteSpace(doc.About))
            Console.WriteLine(doc.About);
        Console.WriteLine(
            FormattableString.Invariant(
                $"Each endpoint is sampled for ~5 s with OpenCV/FFmpeg. Mode: {(tryAll ? "try all candidates" : "stop after first stream that yields frames")}."));
        Console.WriteLine();

        var probe = new LiveStreamProbe();
        IReadOnlyList<StreamConnectionResult> results;
        try
        {
            results = await probe.ProbeCandidatesAsync(doc.Candidates, tryAll, CancellationToken.None).ConfigureAwait(false);
        }
        catch (DllNotFoundException ex)
        {
            Console.Error.WriteLine("OpenCV native library could not be loaded (DllNotFoundException).");
            Console.Error.WriteLine($"Detail: {ex.Message}");
            return 5;
        }

        var successes = results.Where(static r => r.Succeeded).ToList();
        if (successes.Count == 0)
        {
            Console.WriteLine("No stream found.");
            Console.WriteLine(FormattableString.Invariant($"  Endpoints exercised this run: {results.Count}"));
            foreach (var r in results)
            {
                Console.WriteLine($"  - {r.Endpoint}");
                if (!string.IsNullOrWhiteSpace(r.ErrorDetail))
                    Console.WriteLine($"      {r.ErrorDetail}");
            }

            Console.WriteLine();
            return 6;
        }

        static void PrintSuccess(StreamConnectionResult r)
        {
            Console.WriteLine(FormattableString.Invariant($"  Endpoint used: {r.Endpoint}"));
            var fpsStr = r.EstimatedFps is { } f ? FormattableString.Invariant($"{f:F2} Hz (observed over sample window)") : "(unknown)";
            Console.WriteLine(FormattableString.Invariant($"  FPS: {fpsStr}"));
            var resStr = r.ResolutionWidth is { } ww && r.ResolutionHeight is { } hh
                ? FormattableString.Invariant($"{ww} x {hh}")
                : "(unknown)";
            Console.WriteLine(FormattableString.Invariant($"  Resolution: {resStr}"));
            Console.WriteLine(FormattableString.Invariant($"  Frames received: {r.FrameCount} (in {r.SampleWallDuration.TotalSeconds:F2} s)"));
        }

        Console.WriteLine("Stream found.");
        PrintSuccess(successes[0]);
        if (tryAll && successes.Count > 1)
        {
            Console.WriteLine();
            Console.WriteLine(FormattableString.Invariant($"Additional working endpoints ({successes.Count - 1}):"));
            foreach (var extra in successes.Skip(1))
            {
                Console.WriteLine($"  ---");
                PrintSuccess(extra);
            }
        }

        Console.WriteLine();
        return 0;
    }

    if (string.Equals(verb, "analyze-live-stream", StringComparison.OrdinalIgnoreCase))
    {
        var endpointStr = GetArg(argv, "--endpoint");
        Uri? endpoint = null;
        if (!string.IsNullOrWhiteSpace(endpointStr))
        {
            if (!Uri.TryCreate(endpointStr.Trim(), UriKind.Absolute, out var ep))
            {
                Console.Error.WriteLine("Invalid --endpoint URL. Use an absolute URI, e.g. rtsp://192.168.1.1/live");
                return 1;
            }

            endpoint = ep;
        }

        var durationSec = ParseDoubleArg(GetArg(argv, "--duration")) ?? 30.0;
        if (durationSec is < 0.5 or > 3600)
        {
            Console.Error.WriteLine("--duration must be between 0.5 and 3600 seconds.");
            return 1;
        }

        var expectedFps = ParseDoubleArg(GetArg(argv, "--expected-fps")) ?? 30.0;
        if (expectedFps is < 0.1 or > 240)
        {
            Console.Error.WriteLine("--expected-fps must be between 0.1 and 240.");
            return 1;
        }

        var dropoutTh = ParseDoubleArg(GetArg(argv, "--dropout-threshold-ms"));
        if (dropoutTh is <= 0)
            dropoutTh = null;

        var candidatesConfig = GetArg(argv, "--config");
        var csvArg = GetArg(argv, "--csv");
        var defaultCsv = Path.Combine(
            Directory.GetCurrentDirectory(),
            FormattableString.Invariant($"live_stream_analysis_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv"));
        var csvPath = string.IsNullOrWhiteSpace(csvArg) ? defaultCsv : csvArg.Trim();

        var opts = new LiveStreamAnalyzerOptions
        {
            Endpoint = endpoint,
            SampleDuration = TimeSpan.FromSeconds(durationSec),
            ExpectedFramesPerSecond = expectedFps,
            DropoutThresholdMs = dropoutTh,
            StreamCandidatesJsonPath = candidatesConfig,
            CsvOutputPath = csvPath,
        };

        LiveStreamAnalysisOutcome? outcome;
        try
        {
            outcome = await new LiveStreamAnalyzer().RunAsync(opts, CancellationToken.None).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 7;
        }
        catch (DllNotFoundException ex)
        {
            Console.Error.WriteLine("OpenCV native library could not be loaded (DllNotFoundException).");
            Console.Error.WriteLine($"Detail: {ex.Message}");
            return 5;
        }

        if (outcome is null)
        {
            Console.WriteLine("No stream found.");
            Console.WriteLine("The analyzer could not discover a working URL (missing candidates file, empty list, or no endpoint responded).");
            Console.WriteLine("Try:");
            Console.WriteLine("  - Connect this computer to your drone WiFi (or authorized private lab LAN) only.");
            Console.WriteLine("  - Edit config/real_drone_stream_candidates.json to match your drone’s stream URL.");
            Console.WriteLine("  - Or pass an explicit URL: ... analyze-live-stream --endpoint rtsp://192.168.x.x/...");
            Console.WriteLine("  - Run probe-live-stream first to see which candidate works.");
            Console.WriteLine();
            return 8;
        }

        PrintLiveStreamAnalysisOutcome(outcome);
        return 0;
    }

    if (string.Equals(verb, "compare-real-sim", StringComparison.OrdinalIgnoreCase))
    {
        var realCsv = GetArg(argv, "--real");
        var simCsv = GetArg(argv, "--sim");
        if (string.IsNullOrWhiteSpace(realCsv) || string.IsNullOrWhiteSpace(simCsv))
        {
            Console.Error.WriteLine("Missing --real and/or --sim CSV paths.");
            Console.Error.WriteLine("Example: ... compare-real-sim --real ./data/real_drone/session1_analysis.csv --sim ./data/sim/session1_sim.csv");
            return 1;
        }

        var nominalReal = ParseDoubleArg(GetArg(argv, "--expected-real-fps")) ?? 30.0;
        if (nominalReal is < 0.1 or > 240)
        {
            Console.Error.WriteLine("--expected-real-fps must be between 0.1 and 240.");
            return 1;
        }

        var nominalSimHz = ParseDoubleArg(GetArg(argv, "--expected-sim-hz"));
        if (nominalSimHz is <= 0)
            nominalSimHz = null;
        else if (nominalSimHz is < 0.1 or > 240)
        {
            Console.Error.WriteLine("--expected-sim-hz must be between 0.1 and 240 when provided.");
            return 1;
        }

        var reportCsvArg = GetArg(argv, "--report-csv");
        var reportCsvPath = string.IsNullOrWhiteSpace(reportCsvArg)
            ? Path.Combine(Directory.GetCurrentDirectory(), RealVsSimComparisonReportCsvAppender.DefaultRelativeReportPath)
            : Path.GetFullPath(reportCsvArg.Trim());

        if (!RealDronePerFrameAnalysisCsvLoader.TryLoad(realCsv, nominalReal, "KY-UFO-LAB", out var realResult, out var realErr))
        {
            Console.Error.WriteLine(realErr ?? "Could not load real per-frame CSV.");
            return 2;
        }

        if (!TelemetrySessionCsvLoader.TryLoad(simCsv, out var simFrames, out var simErr))
        {
            Console.Error.WriteLine(simErr ?? "Could not load simulated telemetry CSV.");
            return 3;
        }

        var compareOpts = new RealVsSimComparisonOptions
        {
            RealNominalFramesPerSecondHint = nominalReal,
            SimulatedNominalTelemetryHz = nominalSimHz,
        };

        var report = new SimulationComparisonService().BuildRealVsSimComparisonReport(realResult!, simFrames, compareOpts);
        await RealVsSimComparisonReportCsvAppender.AppendAsync(reportCsvPath, report, CancellationToken.None).ConfigureAwait(false);
        PrintRealVsSimReport(report, reportCsvPath);
        return 0;
    }

    Console.Error.WriteLine($"Unknown command: {verb}");
    PrintGlobalUsage();
    return 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Something went wrong.");
    Console.Error.WriteLine(ex.Message);
    if (ex.InnerException is not null)
        Console.Error.WriteLine($"Inner: {ex.InnerException.Message}");
    Console.Error.WriteLine();
    Console.Error.WriteLine("Full detail (for bug reports):");
    Console.Error.WriteLine(ex.ToString());
    return 10;
}
