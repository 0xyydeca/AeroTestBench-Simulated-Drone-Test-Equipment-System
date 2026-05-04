namespace AeroTestBench.Core.Interfaces;

/// <summary>
/// The side that <b>listens</b> for TCP commands and executes them (the test station command service).
/// </summary>
public interface ICommandServer
{
    /// <summary>Begins accepting TCP connections until stopped.</summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>Stops accepting new connections and shuts down listeners gracefully.</summary>
    Task StopAsync(CancellationToken cancellationToken = default);
}
