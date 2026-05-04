using System.Diagnostics;

namespace AeroTestBench.Tests.RealDrone;

/// <summary>Creates a tiny H.264 MP4 via system <c>ffmpeg</c> when available (no binary fixture in git).</summary>
internal static class RealDroneVideoFixture
{
    /// <summary>Returns <c>false</c> when <c>ffmpeg</c> is not on PATH (test may return early).</summary>
    public static bool TryCreateMinimalMp4([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? filePath)
    {
        filePath = null;
        string? createdPath = null;
        try
        {
            var temp = Path.Combine(Path.GetTempPath(), "aerotb_reldrone_fixture_" + Guid.NewGuid().ToString("N") + ".mp4");
            createdPath = temp;
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg",
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                },
            };

            proc.StartInfo.ArgumentList.Add("-hide_banner");
            proc.StartInfo.ArgumentList.Add("-loglevel");
            proc.StartInfo.ArgumentList.Add("error");
            proc.StartInfo.ArgumentList.Add("-y");
            proc.StartInfo.ArgumentList.Add("-f");
            proc.StartInfo.ArgumentList.Add("lavfi");
            proc.StartInfo.ArgumentList.Add("-i");
            proc.StartInfo.ArgumentList.Add("testsrc=duration=1:size=64x48:rate=25");
            proc.StartInfo.ArgumentList.Add("-pix_fmt");
            proc.StartInfo.ArgumentList.Add("yuv420p");
            proc.StartInfo.ArgumentList.Add("-c:v");
            proc.StartInfo.ArgumentList.Add("libx264");
            proc.StartInfo.ArgumentList.Add(temp);

            if (!proc.Start())
                return false;

            proc.WaitForExit(60_000);
            if (proc.ExitCode != 0 || !File.Exists(temp) || new FileInfo(temp).Length < 100)
            {
                TryDelete(temp);
                return false;
            }

            filePath = temp;
            return true;
        }
        catch
        {
            if (createdPath is not null)
                TryDelete(createdPath);
            return false;
        }
    }

    public static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best effort.
        }
    }
}
