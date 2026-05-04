using System.Text;

namespace AeroTestBench.Core.Security;

/// <summary>
/// Shared demo material for <b>simulated</b> message-authentication on UDP telemetry.
/// Replace with a key-management story (HSM, sealed flash, provisioning) in a real embedded product.
/// </summary>
public static class TelemetrySecurityConstants
{
    /// <summary>32-byte UTF-8 secret used when no <c>--hmac-key</c> / env override is supplied (portfolio default).</summary>
    public const string DemoSharedSecretUtf8 = "AERO-DEMO-TELEMETRY-HMAC-KEY-32!";

    private static readonly byte[] DemoSharedKeyUtf8Bytes = Encoding.UTF8.GetBytes(DemoSharedSecretUtf8);

    /// <summary>UTF-8 bytes of <see cref="DemoSharedSecretUtf8"/> for HMAC-SHA256.</summary>
    public static ReadOnlyMemory<byte> DemoSharedKeyUtf8 => DemoSharedKeyUtf8Bytes;

    /// <summary>Wire schema token inside each signed datagram JSON.</summary>
    public const string AuthenticatedTelemetrySchema = "aerobench.auth.v1";

    /// <summary>Wire schema token for each signed TCP command JSON line.</summary>
    public const string AuthenticatedCommandSchema = "aerobench.cmd.v1";
}
