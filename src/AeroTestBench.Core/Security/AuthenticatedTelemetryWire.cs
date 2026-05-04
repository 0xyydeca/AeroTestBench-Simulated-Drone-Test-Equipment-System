using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Telemetry;

namespace AeroTestBench.Core.Security;

/// <summary>
/// Builds and verifies <b>HMAC-SHA256</b> authenticated UDP telemetry envelopes (JSON one line per datagram).
/// Canonical MAC input binds <see cref="Guid"/> packet id, monotonic sequence, timestamp, and the exact inner telemetry JSON.
/// </summary>
public static class AuthenticatedTelemetryWire
{
    public const string AlgorithmHmacSha256 = "HMAC-SHA256";

    private static readonly JsonSerializerOptions EnvelopeWireOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>Creates a signed one-line JSON datagram for UDP.</summary>
    public static string CreateSignedDatagram(TelemetryFrame frame, ReadOnlySpan<byte> hmacKey, Guid packetId)
    {
        if (hmacKey.Length < 16)
            throw new ArgumentException("HMAC key must be at least 16 bytes for this demo profile.", nameof(hmacKey));

        var payloadJson = TelemetryJsonSerializer.SerializeWire(frame);
        var tsMs = frame.TimestampUtc.ToUnixTimeMilliseconds();
        var canonicalUtf8 = BuildCanonicalUtf8(packetId, frame.Sequence, tsMs, payloadJson);
        Span<byte> mac = stackalloc byte[32];
        HMACSHA256.HashData(hmacKey, canonicalUtf8, mac);
        var macBase64 = Convert.ToBase64String(mac);

        var dto = new AuthEnvelopeDto
        {
            Schema = TelemetrySecurityConstants.AuthenticatedTelemetrySchema,
            PacketId = packetId,
            Sequence = frame.Sequence,
            TimestampUtc = frame.TimestampUtc,
            Algorithm = AlgorithmHmacSha256,
            PayloadJson = payloadJson,
            Mac = macBase64
        };

        return JsonSerializer.Serialize(dto, EnvelopeWireOptions);
    }

    /// <summary>
    /// Verifies MAC and parses the inner <see cref="TelemetryFrame"/>. Returns false for tampering, wrong key,
    /// unknown schema, or malformed JSON.
    /// </summary>
    public static bool TryVerifyDatagram(
        string? datagramUtf8,
        ReadOnlySpan<byte> hmacKey,
        [NotNullWhen(true)] out TelemetryFrame? frame,
        out AuthenticatedTelemetryVerifyFailure? failure)
    {
        frame = null;
        failure = null;
        if (string.IsNullOrWhiteSpace(datagramUtf8))
        {
            failure = AuthenticatedTelemetryVerifyFailure.MalformedEnvelope;
            return false;
        }

        AuthEnvelopeDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<AuthEnvelopeDto>(datagramUtf8, EnvelopeWireOptions);
        }
        catch (JsonException)
        {
            failure = AuthenticatedTelemetryVerifyFailure.MalformedEnvelope;
            return false;
        }

        if (dto is null
            || dto.Schema != TelemetrySecurityConstants.AuthenticatedTelemetrySchema
            || !string.Equals(dto.Algorithm, AlgorithmHmacSha256, StringComparison.Ordinal)
            || string.IsNullOrEmpty(dto.PayloadJson)
            || string.IsNullOrEmpty(dto.Mac))
        {
            failure = AuthenticatedTelemetryVerifyFailure.MalformedEnvelope;
            return false;
        }

        if (!TelemetryJsonSerializer.TryDeserialize(dto.PayloadJson, out var inner) || inner is null)
        {
            failure = AuthenticatedTelemetryVerifyFailure.InvalidInnerTelemetry;
            return false;
        }

        if (inner.Sequence != dto.Sequence)
        {
            failure = AuthenticatedTelemetryVerifyFailure.SequenceMetadataMismatch;
            return false;
        }

        var tsMs = dto.TimestampUtc.ToUnixTimeMilliseconds();
        var canonicalUtf8 = BuildCanonicalUtf8(dto.PacketId, dto.Sequence, tsMs, dto.PayloadJson);
        if (!TryDecodeMacBase64(dto.Mac, out var macBytes) || macBytes.Length != 32)
        {
            failure = AuthenticatedTelemetryVerifyFailure.MalformedEnvelope;
            return false;
        }

        Span<byte> computed = stackalloc byte[32];
        HMACSHA256.HashData(hmacKey, canonicalUtf8, computed);
        if (!CryptographicOperations.FixedTimeEquals(computed, macBytes))
        {
            failure = AuthenticatedTelemetryVerifyFailure.BadMacOrWrongKey;
            return false;
        }

        frame = inner;
        return true;
    }

    /// <summary>UTF-8 bytes of the v1 canonical string: AUTHv1|packetId:N|sequence|unixMs|payloadJson|</summary>
    internal static byte[] BuildCanonicalUtf8(Guid packetId, long sequence, long timestampUnixMs, string payloadJson)
    {
        // Length hint avoids large reallocations on hot path.
        var prefix = string.Create(
            CultureInfo.InvariantCulture,
            $"AUTHv1|{packetId:N}|{sequence}|{timestampUnixMs}|");
        var enc = Encoding.UTF8;
        var p = enc.GetByteCount(prefix);
        var j = enc.GetByteCount(payloadJson);
        var buf = new byte[p + j];
        enc.GetBytes(prefix, buf.AsSpan(0, p));
        enc.GetBytes(payloadJson, buf.AsSpan(p, j));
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

    private sealed class AuthEnvelopeDto
    {
        public string Schema { get; set; } = "";
        public Guid PacketId { get; set; }
        public long Sequence { get; set; }
        public DateTimeOffset TimestampUtc { get; set; }
        public string Algorithm { get; set; } = "";
        public string PayloadJson { get; set; } = "";
        public string Mac { get; set; } = "";
    }
}

/// <summary>Why an authenticated datagram was rejected (for logging / metrics).</summary>
public enum AuthenticatedTelemetryVerifyFailure
{
    MalformedEnvelope,
    InvalidInnerTelemetry,
    SequenceMetadataMismatch,
    BadMacOrWrongKey
}
