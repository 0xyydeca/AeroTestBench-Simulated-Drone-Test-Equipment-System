using System.Net;
using System.Net.Sockets;
using System.Text;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Telemetry;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.TestStation;

/// <summary>
/// Listens on a UDP port, decodes <b>one JSON object per datagram</b> (optionally HMAC-authenticated),
/// and forwards parsed <see cref="TelemetryFrame"/> instances to the <see cref="TestEquipmentController"/>.
/// </summary>
public sealed class UdpTelemetryReceiver : IAsyncDisposable
{
    private readonly UdpClient _udp;
    private readonly TestEquipmentController _controller;
    private readonly IStationLogger _stationLogger;
    private readonly ILogger<UdpTelemetryReceiver> _logger;
    private readonly TelemetryUdpIngressOptions _ingressOptions;

    public UdpTelemetryReceiver(
        int listenPort,
        TestEquipmentController controller,
        IStationLogger stationLogger,
        ILogger<UdpTelemetryReceiver> logger,
        TelemetryUdpIngressOptions ingressOptions)
    {
        _udp = new UdpClient(listenPort);
        _controller = controller;
        _stationLogger = stationLogger;
        _logger = logger;
        _ingressOptions = ingressOptions;
    }

    /// <summary>Receive loop until cancellation (dispose or Ctrl+C upstream).</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var packet = await _udp.ReceiveAsync(cancellationToken).ConfigureAwait(false);
                var text = Encoding.UTF8.GetString(packet.Buffer.AsSpan(0, packet.Buffer.Length)).Trim();

                if (TelemetryTransport.TryDecodeUdpDatagram(text, in _ingressOptions, out var frame, out var authFailure)
                    && frame is not null)
                {
                    if (!_controller.TryAcceptTelemetryForReplayPolicy(frame))
                    {
                        _controller.NotifyReplayRejected(frame, text);
                        continue;
                    }

                    _controller.OnTelemetryReceived(frame);
                    continue;
                }

                if (authFailure is { } f)
                    _controller.NotifyAuthenticationRejected(f, text);
                else if (!_ingressOptions.HmacKey.IsEmpty && !_ingressOptions.AllowPlaintextFallback
                         && !TelemetryTransport.IsAuthenticatedEnvelopeShape(text))
                    _controller.NotifyUnsignedTelemetryRejected(text);
                else
                    _controller.NotifyMalformedDatagram(text);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "UDP receive loop network error on listen port.");
                _stationLogger.LogUdpError(ex.Message);
            }
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _udp.Dispose();
        return ValueTask.CompletedTask;
    }
}
