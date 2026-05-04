using AeroTestBench.RealDrone.Stream;

namespace AeroTestBench.Tests.RealDrone;

public sealed class RealDroneStreamEndpointPolicyTests
{
    [Theory]
    [InlineData("rtsp://192.168.1.10/live")]
    [InlineData("udp://172.16.10.1:5000")]
    [InlineData("http://10.0.0.1:8080/video")]
    [InlineData("http://127.0.0.1:8080/video")]
    public void IsPermitted_accepts_private_and_loopback(string url)
    {
        var u = new Uri(url, UriKind.Absolute);
        Assert.True(RealDroneStreamEndpointPolicy.IsPermitted(u, out var reason), reason);
    }

    [Theory]
    [InlineData("rtsp://8.8.8.8/live")]
    [InlineData("http://1.1.1.1/")]
    [InlineData("ftp://192.168.1.1/x")]
    public void IsPermitted_rejects_public_or_bad_scheme(string url)
    {
        var u = new Uri(url, UriKind.Absolute);
        Assert.False(RealDroneStreamEndpointPolicy.IsPermitted(u, out _), url);
    }

    [Fact]
    public void LoadCandidatesFromJson_parses_repo_config_when_present()
    {
        var repoRoot = FindRepoRoot();
        var path = Path.Combine(repoRoot, "config", "real_drone_stream_candidates.json");
        if (!File.Exists(path))
            return;

        var doc = LiveStreamProbe.LoadCandidatesFromJson(path);
        Assert.NotEmpty(doc.Candidates);
        Assert.All(doc.Candidates, c => Assert.False(string.IsNullOrWhiteSpace(c.Url)));
    }

    private static string FindRepoRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                var p = Path.Combine(dir.FullName, "config", "real_drone_stream_candidates.json");
                if (File.Exists(p))
                    return dir.FullName;
            }
        }

        return Directory.GetCurrentDirectory();
    }
}
