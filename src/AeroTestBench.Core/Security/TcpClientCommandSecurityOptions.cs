namespace AeroTestBench.Core.Security;

/// <summary>How a TCP client (test station or API) formats outbound device commands.</summary>
public readonly struct TcpClientCommandSecurityOptions
{
    public TcpClientCommandSecurityOptions(ReadOnlyMemory<byte> hmacKey, bool useSignedCommands)
    {
        HmacKey = hmacKey;
        UseSignedCommands = useSignedCommands;
    }

    public ReadOnlyMemory<byte> HmacKey { get; }

    public bool UseSignedCommands { get; }

    /// <summary>Portfolio default: sign with demo PSK.</summary>
    public static TcpClientCommandSecurityOptions SignedDefault() =>
        new(TelemetrySecurityConstants.DemoSharedKeyUtf8, useSignedCommands: true);

    public static TcpClientCommandSecurityOptions Plaintext() =>
        new(ReadOnlyMemory<byte>.Empty, useSignedCommands: false);
}
