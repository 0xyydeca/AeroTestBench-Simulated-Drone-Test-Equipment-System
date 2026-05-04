using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Security;

namespace AeroTestBench.Core.Telemetry;

/// <summary>
/// Accepts either <b>JSON</b> telemetry (starts with '{') or legacy <b>V2 pipe</b> lines from <see cref="TelemetryFrameCodec"/>,
/// and optionally <see cref="AuthenticatedTelemetryWire"/> HMAC envelopes on the UDP path.
/// </summary>
public static class TelemetryTransport
{
    /// <summary>Detects format and decodes into a <see cref="TelemetryFrame"/> (no HMAC verification).</summary>
    public static bool TryDecodeAny(string? payload, [NotNullWhen(true)] out TelemetryFrame? frame) =>
        TryDecodeAny(payload, ReadOnlyMemory<byte>.Empty, allowPlaintextFallback: true, out frame);

    /// <summary>
    /// When <paramref name="hmacKey"/> is non-empty, signed envelopes (<see cref="TelemetrySecurityConstants.AuthenticatedTelemetrySchema"/>)
    /// are verified first. Plaintext JSON/pipe is accepted only when <paramref name="allowPlaintextFallback"/> is true or the key is empty.
    /// </summary>
    public static bool TryDecodeAny(
        string? payload,
        ReadOnlyMemory<byte> hmacKey,
        bool allowPlaintextFallback,
        [NotNullWhen(true)] out TelemetryFrame? frame)
    {
        frame = null;
        if (string.IsNullOrWhiteSpace(payload))
            return false;

        var trimmed = payload.TrimStart();
        if (!hmacKey.IsEmpty && IsSignedAuthEnvelopeJson(trimmed))
        {
            return AuthenticatedTelemetryWire.TryVerifyDatagram(trimmed, hmacKey.Span, out frame, out _)
                && frame is not null;
        }

        if (hmacKey.IsEmpty || allowPlaintextFallback)
            return TryDecodePlain(trimmed, out frame);

        return false;
    }

    /// <summary>UDP ingest entry point: enforces auth-only or optional plaintext fallback based on <paramref name="options"/>.</summary>
    public static bool TryDecodeUdpDatagram(
        string? text,
        in TelemetryUdpIngressOptions options,
        [NotNullWhen(true)] out TelemetryFrame? frame,
        out AuthenticatedTelemetryVerifyFailure? authFailure)
    {
        authFailure = null;
        frame = null;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();

        if (!options.HmacKey.IsEmpty && !options.AllowPlaintextFallback && !IsSignedAuthEnvelopeJson(trimmed))
        {
            authFailure = null;
            return false;
        }

        if (!options.HmacKey.IsEmpty && IsSignedAuthEnvelopeJson(trimmed))
        {
            if (AuthenticatedTelemetryWire.TryVerifyDatagram(trimmed, options.HmacKey.Span, out frame, out var fail)
                && frame is not null)
                return true;

            authFailure = fail;
            return false;
        }

        if (options.HmacKey.IsEmpty || options.AllowPlaintextFallback)
            return TryDecodePlain(trimmed, out frame);

        return false;
    }

    private static bool TryDecodePlain(string trimmed, [NotNullWhen(true)] out TelemetryFrame? frame)
    {
        frame = null;
        if (trimmed.StartsWith('{'))
            return TelemetryJsonSerializer.TryDeserialize(trimmed, out frame);

        return TelemetryFrameCodec.TryDecode(trimmed, out frame);
    }

    /// <summary>True when JSON declares the authenticated telemetry schema (does not verify MAC).</summary>
    public static bool IsAuthenticatedEnvelopeShape(string trimmed) => IsSignedAuthEnvelopeJson(trimmed);

    private static bool IsSignedAuthEnvelopeJson(string trimmed)
    {
        if (!trimmed.StartsWith('{'))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            return doc.RootElement.TryGetProperty("schema", out var schema)
                   && schema.ValueKind == JsonValueKind.String
                   && schema.GetString() == TelemetrySecurityConstants.AuthenticatedTelemetrySchema;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
