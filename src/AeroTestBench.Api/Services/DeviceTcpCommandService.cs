using System.Net.Sockets;
using System.Text;
using AeroTestBench.Api.Options;
using AeroTestBench.Core.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AeroTestBench.Api.Services;

/// <inheritdoc />
public sealed class DeviceTcpCommandService : IDeviceTcpCommandService
{
    private readonly DeviceSimulatorOptions _options;
    private readonly ILogger<DeviceTcpCommandService> _logger;
    private readonly byte[] _commandHmacKeyBytes;
    private readonly bool _useSignedCommands;
    private long _outboundSequence;

    public DeviceTcpCommandService(IOptions<DeviceSimulatorOptions> options, ILogger<DeviceTcpCommandService> logger)
    {
        _options = options.Value;
        _logger = logger;
        _commandHmacKeyBytes = ResolveCommandHmacKeyBytes(_options);
        _useSignedCommands = _options.UseSecureTcpCommands && _commandHmacKeyBytes.Length >= 16;
        if (_options.UseSecureTcpCommands && _commandHmacKeyBytes.Length < 16)
        {
            throw new InvalidOperationException(
                "DeviceSimulator:UseSecureTcpCommands is true but the resolved command HMAC key is shorter than 16 UTF-8 bytes. Set CommandHmacKey or a suitable environment variable.");
        }
    }

    /// <inheritdoc />
    public async Task<DeviceTcpCommandOutcome> SendLineAsync(string commandLine, CancellationToken cancellationToken)
    {
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linked.CancelAfter(TimeSpan.FromSeconds(5));

            using var tcp = new TcpClient();
            await tcp.ConnectAsync(_options.Host, _options.TcpPort, linked.Token).ConfigureAwait(false);

            using var stream = tcp.GetStream();
            using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);

            var wire = _useSignedCommands
                ? SecureCommandWire.CreateSignedCommandLine(
                    commandLine,
                    _commandHmacKeyBytes,
                    Interlocked.Increment(ref _outboundSequence),
                    DateTimeOffset.UtcNow)
                : commandLine;

            await writer.WriteLineAsync(wire.AsMemory(), linked.Token).ConfigureAwait(false);
            var line = await reader.ReadLineAsync(linked.Token).ConfigureAwait(false);
            return new DeviceTcpCommandOutcome(true, line ?? string.Empty);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Network error forwarding TCP command to device simulator {Host}:{Port}.",
                _options.Host,
                _options.TcpPort);
            return new DeviceTcpCommandOutcome(false, ex.Message);
        }
    }

    private static byte[] ResolveCommandHmacKeyBytes(DeviceSimulatorOptions o)
    {
        var envCmd = Environment.GetEnvironmentVariable("AEROTESTBENCH_COMMAND_HMAC_KEY");
        var envTel = Environment.GetEnvironmentVariable("AEROTESTBENCH_TELEMETRY_HMAC_KEY");
        var s = !string.IsNullOrEmpty(o.CommandHmacKey)
            ? o.CommandHmacKey
            : !string.IsNullOrEmpty(envCmd)
                ? envCmd
                : envTel;
        if (string.IsNullOrEmpty(s))
            return TelemetrySecurityConstants.DemoSharedKeyUtf8.ToArray();

        return Encoding.UTF8.GetBytes(s);
    }
}
