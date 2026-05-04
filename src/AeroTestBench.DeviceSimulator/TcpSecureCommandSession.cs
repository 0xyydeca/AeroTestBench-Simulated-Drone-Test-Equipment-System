using AeroTestBench.Core.Security;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Per-TCP-client state: verifies signed command lines (MAC, clock skew, allowlist, monotonic sequence) or accepts
/// legacy plaintext when <see cref="TcpCommandSecurityOptions.AllowPlaintextCommands"/> is true.
/// </summary>
public sealed class TcpSecureCommandSession
{
    private readonly object _gate = new();
    private readonly TcpCommandSecurityOptions _options;
    private long _lastAcceptedSequence;

    public TcpSecureCommandSession(TcpCommandSecurityOptions options) => _options = options;

    /// <summary>Parses and verifies one received line, then dispatches to <paramref name="processor"/>.</summary>
    public string ProcessLine(string rawLine, CommandProcessor processor)
    {
        if (string.IsNullOrWhiteSpace(rawLine))
            return string.Empty;

        var line = rawLine.Trim();

        lock (_gate)
        {
            if (SecureCommandWire.IsAuthenticatedCommandEnvelope(line) && !_options.HmacKey.IsEmpty)
            {
                if (!SecureCommandWire.TryVerifyAndUnwrap(
                        line,
                        _options.HmacKey.Span,
                        DateTimeOffset.UtcNow,
                        _options.MaxClockSkew,
                        ref _lastAcceptedSequence,
                        out var plaintext,
                        out var fail))
                    return MapRejectReason(fail);

                return processor.ProcessLine(plaintext);
            }

            if (_options.AllowPlaintextCommands)
                return processor.ProcessLine(line);

            return "ERROR SECURE_COMMAND_REQUIRED";
        }
    }

    private static string MapRejectReason(SecureCommandRejectReason? reason) =>
        reason switch
        {
            SecureCommandRejectReason.MalformedEnvelope => "ERROR MALFORMED_COMMAND",
            SecureCommandRejectReason.BadMacOrWrongKey => "ERROR BAD_MAC",
            SecureCommandRejectReason.StaleTimestamp => "ERROR STALE_TIMESTAMP",
            SecureCommandRejectReason.FutureTimestamp => "ERROR FUTURE_TIMESTAMP",
            SecureCommandRejectReason.UnknownVerb => "ERROR UNKNOWN_VERB",
            SecureCommandRejectReason.ReplayOrNonMonotonicSequence => "ERROR REPLAY_COMMAND",
            _ => "ERROR COMMAND_REJECTED"
        };
}

/// <summary>HMAC key material and policy for the device-side TCP command listener.</summary>
public readonly struct TcpCommandSecurityOptions
{
    public TcpCommandSecurityOptions(ReadOnlyMemory<byte> hmacKey, bool allowPlaintextCommands, TimeSpan maxClockSkew)
    {
        HmacKey = hmacKey;
        AllowPlaintextCommands = allowPlaintextCommands;
        MaxClockSkew = maxClockSkew <= TimeSpan.Zero ? SecureCommandWire.DefaultMaxClockSkew : maxClockSkew;
    }

    public ReadOnlyMemory<byte> HmacKey { get; }

    /// <summary>When true, non-JSON legacy lines are passed through (mixed mode).</summary>
    public bool AllowPlaintextCommands { get; }

    public TimeSpan MaxClockSkew { get; }

    /// <summary>Signed commands only; demo or configured PSK.</summary>
    public static TcpCommandSecurityOptions SignedOnly(ReadOnlyMemory<byte> hmacKey) =>
        new(hmacKey, allowPlaintextCommands: false, SecureCommandWire.DefaultMaxClockSkew);

    /// <summary>No HMAC (legacy bench / tests).</summary>
    public static TcpCommandSecurityOptions PlaintextOnly() =>
        new(ReadOnlyMemory<byte>.Empty, allowPlaintextCommands: true, SecureCommandWire.DefaultMaxClockSkew);
}
