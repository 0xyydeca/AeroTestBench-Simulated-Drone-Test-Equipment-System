using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace AeroTestBench.RealDrone.Internal;

/// <summary>
/// Locates the <c>ffmpeg</c> / <c>ffprobe</c> executables on the operator machine.
/// We do <b>not</b> ship vendor drone binaries—only standard open-source tools the user installs themselves.
/// </summary>
internal static class FfmpegLocator
{
    /// <summary>Environment variable override: full path to <c>ffmpeg</c> (or directory containing it).</summary>
    public const string FfmpegEnvironmentVariable = "AEROTB_FFMPEG";

    /// <summary>Environment variable override: full path to <c>ffprobe</c>.</summary>
    public const string FfprobeEnvironmentVariable = "AEROTB_FFPROBE";

    public static bool TryGetFfmpeg([NotNullWhen(true)] out string? path)
    {
        path = ResolveFromEnv(FfmpegEnvironmentVariable, "ffmpeg");
        return path is not null;
    }

    public static bool TryGetFfprobe([NotNullWhen(true)] out string? path)
    {
        path = ResolveFromEnv(FfprobeEnvironmentVariable, "ffprobe");
        return path is not null;
    }

    private static string? ResolveFromEnv(string envVar, string fileName)
    {
        var fromEnv = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            if (Directory.Exists(fromEnv))
            {
                var candidate = Path.Combine(fromEnv, fileName + (OperatingSystem.IsWindows() ? ".exe" : ""));
                if (File.Exists(candidate))
                    return candidate;
            }

            if (File.Exists(fromEnv))
                return fromEnv;
        }

        // PATH lookup (simple split — good enough for teaching; production might use PATHEXT on Windows).
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
            return null;

        var exe = OperatingSystem.IsWindows() ? fileName + ".exe" : fileName;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var full = Path.Combine(dir, exe);
                if (File.Exists(full))
                    return full;
            }
            catch
            {
                // Ignore malformed PATH segments.
            }
        }

        return null;
    }

    /// <summary>Runs a process with stdout/stderr captured; throws <see cref="InvalidOperationException"/> on failure.</summary>
    public static async Task<(int ExitCode, string StdOut, string StdErr)> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };

        foreach (var a in arguments)
            proc.StartInfo.ArgumentList.Add(a);

        if (!proc.Start())
            throw new InvalidOperationException($"Failed to start process: {fileName}");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(timeout);

        try
        {
            // Read stdout/stderr concurrently with process lifetime — avoids classic FFmpeg pipe deadlocks
            // when stderr fills the OS buffer while we only waited on exit.
            var readOut = proc.StandardOutput.ReadToEndAsync(linked.Token);
            var readErr = proc.StandardError.ReadToEndAsync(linked.Token);
            var wait = proc.WaitForExitAsync(linked.Token);
            await Task.WhenAll(readOut, readErr, wait).ConfigureAwait(false);
            return (proc.ExitCode, await readOut.ConfigureAwait(false), await readErr.ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch
            {
                // Best effort.
            }

            throw new TimeoutException($"{fileName} did not exit within {timeout.TotalSeconds:0.#} s.");
        }
    }
}
