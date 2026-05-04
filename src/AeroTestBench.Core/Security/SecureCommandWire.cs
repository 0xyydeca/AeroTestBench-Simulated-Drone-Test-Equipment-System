using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AeroTestBench.Core.Security;

/// <summary>
/// HMAC-SHA256 signed JSON lines for the simulated <b>TCP command</b> channel (one JSON object per line).
/// Binds <see cref="long"/> monotonic sequence and <see cref="DateTimeOffset"/> for replay and freshness checks.
/// </summary>
public static class SecureCommandWire
{
    public const string AlgorithmHmacSha256 = "HMAC-SHA256";

    /// <summary>Default ± skew for <c>timestampUtc</c> vs verifier clock (portfolio default).</summary>
    public static readonly TimeSpan DefaultMaxClockSkew = TimeSpan.FromSeconds(120);

    private static readonly JsonSerializerOptions EnvelopeWireOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>Creates a one-line signed JSON command for TCP.</summary>
    public static string CreateSignedCommandLine(
        string commandLine,
        ReadOnlySpan<byte> hmacKey,
        long sequence,
        DateTimeOffset timestampUtc)
    {
        if (hmacKey.Length < 16)
            throw new ArgumentException("HMAC key must be at least 16 bytes.", nameof(hmacKey));

        var normalized = commandLine.Trim();
        if (normalized.Length == 0)
            throw new ArgumentException("Command line cannot be empty.", nameof(commandLine));

        if (!SecureCommandAllowlist.IsAllowedCommandLine(normalized))
            throw new ArgumentException(
                $"Command is not on the allowlist (verb must be one of: {SecureCommandAllowlist.AllowedVerbsDisplay}).",
                nameof(commandLine));

        var tsMs = timestampUtc.ToUnixTimeMilliseconds();
        var canonicalUtf8 = BuildCanonicalUtf8(sequence, tsMs, normalized);
        Span<byte> mac = stackalloc byte[32];
        HMACSHA256.HashData(hmacKey, canonicalUtf8, mac);
        var macB64 = Convert.ToBase64String(mac);

        var dto = new CommandEnvelopeDto
        {
            Schema = TelemetrySecurityConstants.AuthenticatedCommandSchema,
            Sequence = sequence,
            TimestampUtc = timestampUtc,
            Algorithm = AlgorithmHmacSha256,
            CommandLine = normalized,
            Mac = macB64
        };

        return JsonSerializer.Serialize(dto, EnvelopeWireOptions);
    }

    /// <summary>True when JSON declares the signed command schema (does not verify MAC).</summary>
    public static bool IsAuthenticatedCommandEnvelope(string trimmedLine)
    {
        if (string.IsNullOrWhiteSpace(trimmedLine) || !trimmedLine.TrimStart().StartsWith('{'))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(trimmedLine);
            return doc.RootElement.TryGetProperty("schema", out var schema)
                   && schema.ValueKind == JsonValueKind.String
                   && schema.GetString() == TelemetrySecurityConstants.AuthenticatedCommandSchema;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Verifies MAC, freshness, allowlist, and strictly increasing <paramref name="lastAcceptedSequence"/>; updates
    /// the high-water sequence on success.
    /// </summary>
    public static bool TryVerifyAndUnwrap(
        string envelopeJson,
        ReadOnlySpan<byte> hmacKey,
        DateTimeOffset verifierClockUtc,
        TimeSpan maxClockSkew,
        ref long lastAcceptedSequence,
        [NotNullWhen(true)] out string? commandLine,
        out SecureCommandRejectReason? failure)
    {
        commandLine = null;
        failure = null;

        if (string.IsNullOrWhiteSpace(envelopeJson))
        {
            failure = SecureCommandRejectReason.MalformedEnvelope;
            return false;
        }

        CommandEnvelopeDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<CommandEnvelopeDto>(envelopeJson, EnvelopeWireOptions);
        }
        catch (JsonException)
        {
            failure = SecureCommandRejectReason.MalformedEnvelope;
            return false;
        }

        if (dto is null
            || dto.Schema != TelemetrySecurityConstants.AuthenticatedCommandSchema
            || !string.Equals(dto.Algorithm, AlgorithmHmacSha256, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(dto.CommandLine)
            || string.IsNullOrWhiteSpace(dto.Mac))
        {
            failure = SecureCommandRejectReason.MalformedEnvelope;
            return false;
        }

        var cmd = dto.CommandLine.Trim();
        if (!SecureCommandAllowlist.IsAllowedCommandLine(cmd))
        {
            failure = SecureCommandRejectReason.UnknownVerb;
            return false;
        }

        var tsMs = dto.TimestampUtc.ToUnixTimeMilliseconds();
        var canonicalUtf8 = BuildCanonicalUtf8(dto.Sequence, tsMs, cmd);
        if (!TryDecodeMacBase64(dto.Mac, out var macBytes) || macBytes.Length != 32)
        {
            failure = SecureCommandRejectReason.MalformedEnvelope;
            return false;
        }

        Span<byte> computed = stackalloc byte[32];
        HMACSHA256.HashData(hmacKey, canonicalUtf8, computed);
        if (!CryptographicOperations.FixedTimeEquals(computed, macBytes))
        {
            failure = SecureCommandRejectReason.BadMacOrWrongKey;
            return false;
        }

        var skew = dto.TimestampUtc - verifierClockUtc;
        if (skew < -maxClockSkew)
        {
            failure = SecureCommandRejectReason.StaleTimestamp;
            return false;
        }

        if (skew > maxClockSkew)
        {
            failure = SecureCommandRejectReason.FutureTimestamp;
            return false;
        }

        if (dto.Sequence <= lastAcceptedSequence)
        {
            failure = SecureCommandRejectReason.ReplayOrNonMonotonicSequence;
            return false;
        }

        lastAcceptedSequence = dto.Sequence;
        commandLine = cmd;
        return true;
    }

    internal static byte[] BuildCanonicalUtf8(long sequence, long timestampUnixMs, string commandLineTrimmed)
    {
        var prefix = string.Create(
            CultureInfo.InvariantCulture,
            $"CMDv1|{sequence}|{timestampUnixMs}|");
        var enc = Encoding.UTF8;
        var p = enc.GetByteCount(prefix);
        var c = enc.GetByteCount(commandLineTrimmed);
        var buf = new byte[p + c];
        enc.GetBytes(prefix, buf.AsSpan(0, p));
        enc.GetBytes(commandLineTrimmed, buf.AsSpan(p, c));
        return buf;
    }

    private static bool TryDecodeMacBase64(string macBase64, [NotNullWhen(true)] out byte[]? macBytes)
    {
        macBytes = null;
        try
        {
            macBytes = Convert.FromBase64String(macBase64);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private sealed class CommandEnvelopeDto
    {
        public string Schema { get; set; } = "";
        public long Sequence { get; set; }
        public DateTimeOffset TimestampUtc { get; set; }
        public string Algorithm { get; set; } = "";
        public string CommandLine { get; set; } = "";
        public string Mac { get; set; } = "";
    }
}

/// <summary>Why a signed TCP command was rejected.</summary>
public enum SecureCommandRejectReason
{
    MalformedEnvelope,
    BadMacOrWrongKey,
    StaleTimestamp,
    FutureTimestamp,
    UnknownVerb,
    ReplayOrNonMonotonicSequence
}
