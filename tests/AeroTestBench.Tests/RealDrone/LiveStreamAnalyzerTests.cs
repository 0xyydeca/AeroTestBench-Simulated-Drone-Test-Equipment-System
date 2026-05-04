using AeroTestBench.RealDrone.Analysis;

namespace AeroTestBench.Tests.RealDrone;

public sealed class LiveStreamAnalyzerTests
{
    [Fact]
    public async Task RunAsync_throws_when_endpoint_is_public_internet()
    {
        var analyzer = new LiveStreamAnalyzer();
        var options = new LiveStreamAnalyzerOptions
        {
            Endpoint = new Uri("http://8.8.8.8/video", UriKind.Absolute),
            SampleDuration = TimeSpan.FromMilliseconds(100),
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => analyzer.RunAsync(options, CancellationToken.None));
    }
}
