using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Interfaces;

/// <summary>
/// A client that can <b>send commands</b> to the test station (for example, a GUI or automated script).
/// </summary>
public interface ICommandClient
{
    /// <summary>Sends one command and returns the first line of the textual response.</summary>
    Task<string> SendAsync(CommandMessage command, CancellationToken cancellationToken = default);
}
