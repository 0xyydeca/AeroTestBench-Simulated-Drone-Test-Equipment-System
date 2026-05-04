using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Sends UTF-8 text (our JSON telemetry line) over <b>UDP</b> to a remote IP and port.
/// </summary>
/// <remarks>
/// <para><b>What is UDP?</b> UDP (User Datagram Protocol) is a simple, lightweight way to send small
/// messages called <b>datagrams</b>. Unlike TCP, UDP does <b>not</b> guarantee delivery, order, or
/// retries—think of it like dropping postcards into a mailbox: most arrive quickly, but some can be
/// lost on a busy network. That is acceptable for fast telemetry where the next sample will arrive
/// very soon anyway.</para>
/// <para><b>Why UDP for telemetry?</b> Many test rigs stream sensor-style data at a fixed rate. UDP
/// avoids the handshake overhead of TCP and fits "fire and forget" measurements when your software
/// tolerates occasional gaps.</para>
/// </remarks>
public sealed class UdpTelemetrySender : IAsyncDisposable
{
    private readonly UdpClient _udp;
    private readonly IPEndPoint _remote;
    private readonly ILogger<UdpTelemetrySender> _logger;

    /// <summary>Remote host string for friendly console messages.</summary>
    public string RemoteHostDisplay => _remote.Address.ToString();

    /// <summary>Remote UDP port.</summary>
    public int RemotePort => _remote.Port;

    /// <summary>
    /// Creates a sender bound to an ephemeral local port (0) so the OS picks a free port for replies
    /// (not used in this demo, but common for real devices).
    /// </summary>
    public UdpTelemetrySender(IPAddress remoteHost, int remotePort, ILogger<UdpTelemetrySender> logger)
    {
        _udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
        _remote = new IPEndPoint(remoteHost, remotePort);
        _logger = logger;
    }

    /// <summary>Sends one JSON line as a single datagram to <see cref="_remote"/>.</summary>
    public async Task SendJsonLineAsync(string jsonLine, CancellationToken cancellationToken = default)
    {
        var bytes = Encoding.UTF8.GetBytes(jsonLine);
        try
        {
            _ = await _udp.SendAsync(bytes, _remote, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "UDP telemetry sent to {Host}:{Port}, {ByteCount} bytes.",
                _remote.Address,
                _remote.Port,
                bytes.Length);
        }
        catch (SocketException ex)
        {
            _logger.LogError(ex, "UDP send failed (network error) to {Host}:{Port}.", _remote.Address, _remote.Port);
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "UDP send failed to {Host}:{Port}.", _remote.Address, _remote.Port);
            throw;
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _udp.Dispose();
        return ValueTask.CompletedTask;
    }
}
