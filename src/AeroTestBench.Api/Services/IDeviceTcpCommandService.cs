namespace AeroTestBench.Api.Services;

/// <summary>Sends a single line to the device simulator over TCP and reads one response line.</summary>
public interface IDeviceTcpCommandService
{
    /// <summary>Opens a short-lived connection, sends <paramref name="commandLine"/>, returns the device text.</summary>
    Task<DeviceTcpCommandOutcome> SendLineAsync(string commandLine, CancellationToken cancellationToken = default);
}

/// <summary>Result of a device TCP exchange.</summary>
public readonly record struct DeviceTcpCommandOutcome(bool Ok, string ResponseOrError);
