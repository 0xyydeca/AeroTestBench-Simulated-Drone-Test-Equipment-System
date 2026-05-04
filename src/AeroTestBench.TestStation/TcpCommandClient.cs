using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using AeroTestBench.Core.Security;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.TestStation;

/// <summary>
/// Sends one line at a time to the <b>device simulator</b> over TCP and reads one line of response.
/// </summary>
/// <remarks>
/// <para><b>TCP vs UDP (beginner view)</b>: the test station still <b>receives telemetry over UDP</b> (fast, one-way bursts).
/// To <b>control</b> the pretend drone we open a <b>TCP</b> connection to the simulator: TCP is connection-oriented and
/// reliable, which is a good fit for “please change your sample rate” style commands.</para>
/// </remarks>
public sealed class TcpCommandClient : IAsyncDisposable
{
    private readonly string _host;
    private readonly int _port;
    private readonly ILogger<TcpCommandClient> _logger;
    private readonly TcpClientCommandSecurityOptions _commandSecurity;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private long _outboundCommandSequence;
    private TcpClient? _tcp;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    public TcpCommandClient(
        string host,
        int port,
        ILogger<TcpCommandClient> logger,
        TcpClientCommandSecurityOptions? commandSecurity = null)
    {
        _host = host;
        _port = port;
        _logger = logger;
        _commandSecurity = commandSecurity ?? TcpClientCommandSecurityOptions.SignedDefault();
    }

    /// <summary>Sends a command line (newline added automatically) and returns the first response line.</summary>
    public async Task<string> SendLineAsync(string line, CancellationToken cancellationToken = default)
    {
        await _sendGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);

                try
                {
                    var wire = BuildWireCommand(line);
                    _logger.LogInformation("TCP command sent to device {Host}:{Port}: {Command}", _host, _port, wire);
                    await _writer!.WriteLineAsync(wire.AsMemory(), cancellationToken).ConfigureAwait(false);
                    var response = await _reader!.ReadLineAsync(cancellationToken).ConfigureAwait(false) ?? string.Empty;
                    _logger.LogInformation("TCP command response from device {Host}:{Port}: {Response}", _host, _port, response);
                    return response;
                }
                catch (IOException ex)
                {
                    _logger.LogWarning(ex, "TCP I/O error talking to device {Host}:{Port}; retrying once.", _host, _port);
                    DisposeConnection();
                }
                catch (SocketException ex)
                {
                    _logger.LogWarning(ex, "TCP socket error during I/O to device {Host}:{Port}; retrying once.", _host, _port);
                    DisposeConnection();
                }
            }

            _logger.LogWarning("TCP command to {Host}:{Port} returned no response after retries.", _host, _port);
            return "ERROR NO_RESPONSE";
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private string BuildWireCommand(string operatorLine)
    {
        if (!_commandSecurity.UseSignedCommands || _commandSecurity.HmacKey.IsEmpty)
            return operatorLine;

        var seq = Interlocked.Increment(ref _outboundCommandSequence);
        return SecureCommandWire.CreateSignedCommandLine(
            operatorLine,
            _commandSecurity.HmacKey.Span,
            seq,
            DateTimeOffset.UtcNow);
    }

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (_tcp?.Connected == true && _reader is not null && _writer is not null)
            return;

        DisposeConnection();
        _tcp = new TcpClient();
        try
        {
            await _tcp.ConnectAsync(_host, _port, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "TCP connect failed to device {Host}:{Port}.", _host, _port);
            throw;
        }

        _logger.LogInformation("TCP connected to device {Host}:{Port}.", _host, _port);
        var stream = _tcp.GetStream();
        _reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        _writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
    }

    private void DisposeConnection()
    {
        _reader?.Dispose();
        _writer?.Dispose();
        _tcp?.Dispose();
        _reader = null;
        _writer = null;
        _tcp = null;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        DisposeConnection();
        _sendGate.Dispose();
        return ValueTask.CompletedTask;
    }
}
