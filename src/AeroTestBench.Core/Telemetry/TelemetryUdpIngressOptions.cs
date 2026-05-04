using AeroTestBench.Core.Security;

namespace AeroTestBench.Core.Telemetry;

/// <summary>How the test station (or other UDP ingest) treats HMAC-signed vs legacy plaintext telemetry.</summary>
public readonly struct TelemetryUdpIngressOptions
{
    public TelemetryUdpIngressOptions(ReadOnlyMemory<byte> hmacKey, bool allowPlaintextFallback)
    {
        HmacKey = hmacKey;
        AllowPlaintextFallback = allowPlaintextFallback;
    }

    /// <summary>PSK material for <see cref="AuthenticatedTelemetryWire"/>. When empty, only legacy JSON/pipe decoding runs.</summary>
    public ReadOnlyMemory<byte> HmacKey { get; }

    /// <summary>When true and <see cref="HmacKey"/> is set, unsigned JSON/pipe frames are still accepted after auth-shaped payloads fail.</summary>
    public bool AllowPlaintextFallback { get; }

    /// <summary>JSON + legacy pipe codecs, no HMAC (handy for focused unit tests).</summary>
    public static TelemetryUdpIngressOptions PlaintextOnly => new(ReadOnlyMemory<byte>.Empty, true);

    /// <summary>Portfolio default: verify HMAC with the demo key; reject unsigned datagrams.</summary>
    public static TelemetryUdpIngressOptions AuthenticatedOnly =>
        new(TelemetrySecurityConstants.DemoSharedKeyUtf8, allowPlaintextFallback: false);
}
