using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Listens for <b>TCP</b> connections and answers line-based commands from operators or automation scripts.
/// </summary>
/// <remarks>
/// <para><b>Why TCP for commands?</b> Unlike UDP telemetry, commands should usually arrive exactly once and in order.
/// TCP gives you a persistent connection and retransmissions under the hood, which is why configuration and control
/// ports on instruments are often TCP (or serial bridged to TCP).</para>
/// <para><b>Why UDP for telemetry?</b> High-rate measurements are often sent as small UDP datagrams because losing
/// one sample is acceptable when the next one arrives a moment later.</para>
/// </remarks>
public sealed class TcpCommandServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CommandProcessor _processor;
    private readonly FaultInjectionService _faultInjection;
    private readonly TcpCommandSecurityOptions _commandSecurity;
    private readonly ILogger<TcpCommandServer> _logger;

    public TcpCommandServer(
        IPAddress bindAddress,
        int port,
        CommandProcessor processor,
        FaultInjectionService faultInjection,
        TcpCommandSecurityOptions commandSecurity,
        ILogger<TcpCommandServer> logger)
    {
        _listener = new TcpListener(bindAddress, port);
        _processor = processor;
        _faultInjection = faultInjection;
        _commandSecurity = commandSecurity;
        _logger = logger;
    }

    /// <summary>Accepts clients until cancellation; each client is handled sequentially on this listener.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _listener.Start();
        _logger.LogInformation("TCP command server listening on {Endpoint}", _listener.LocalEndpoint);

        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            try
            {
                await HandleClientAsync(client, _commandSecurity, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "TCP client handler failed.");
            }
            finally
            {
                client.Dispose();
            }
        }
    }

    private async Task HandleClientAsync(
        TcpClient client,
        TcpCommandSecurityOptions commandSecurity,
        CancellationToken cancellationToken)
    {
        var remote = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        _logger.LogInformation("TCP client connected from {Remote}", remote);

        var commandSession = new TcpSecureCommandSession(commandSecurity);

        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };

        while (client.Connected && !cancellationToken.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "TCP read failed (client {Remote}).", remote);
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected TCP read error (client {Remote}).", remote);
                break;
            }

            if (line is null)
                break;

            _logger.LogInformation("TCP command received from {Remote}: {Command}", remote, line);

            var delayMs = _faultInjection.TcpCommandDelayMs;
            if (delayMs > 0)
                await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);

            var response = commandSession.ProcessLine(line, _processor);
            if (response.Length > 0)
            {
                await writer.WriteLineAsync(response.AsMemory(), cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("TCP command response sent to {Remote}: {Response}", remote, response);
            }
        }

        _logger.LogInformation("TCP client disconnected ({Remote}).", remote);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _listener.Stop();
        return ValueTask.CompletedTask;
    }
}
