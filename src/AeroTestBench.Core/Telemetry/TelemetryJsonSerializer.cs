using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Telemetry;

/// <summary>
/// Converts <see cref="TelemetryFrame"/> to/from JSON so UDP payloads can be human-readable
/// (great for learning) while staying easy to parse in any language.
/// </summary>
public static class TelemetryJsonSerializer
{
    /// <summary>Compact JSON for the wire (one line per datagram).</summary>
    public static JsonSerializerOptions WireOptions { get; } = CreateOptions(writeIndented: false);

    /// <summary>Pretty JSON for the console so beginners can read each field at a glance.</summary>
    public static JsonSerializerOptions DisplayOptions { get; } = CreateOptions(writeIndented: true);

    private static JsonSerializerOptions CreateOptions(bool writeIndented) =>
        new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = writeIndented,
            Converters =
            {
                new FaultTypeJsonConverter(),
                new JsonStringEnumConverter(null, allowIntegerValues: true)
            }
        };

    /// <summary>Serializes one frame to a single-line JSON string suitable for UDP.</summary>
    public static string SerializeWire(TelemetryFrame frame) =>
        JsonSerializer.Serialize(frame, WireOptions);

    /// <summary>Serializes with indentation for logging / demos.</summary>
    public static string SerializeDisplay(TelemetryFrame frame) =>
        JsonSerializer.Serialize(frame, DisplayOptions);

    /// <summary>Tries to parse JSON produced by <see cref="SerializeWire"/>.</summary>
    public static bool TryDeserialize(string? json, [NotNullWhen(true)] out TelemetryFrame? frame)
    {
        frame = null;
        if (string.IsNullOrWhiteSpace(json))
            return false;

        try
        {
            frame = JsonSerializer.Deserialize<TelemetryFrame>(json, WireOptions);
            return frame is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
