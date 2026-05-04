using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Telemetry;

/// <summary>
/// Converts a <see cref="TelemetryFrame"/> to/from a compact ASCII line for UDP transport.
/// The first field is a version token so we can evolve the format later without breaking old tools.
/// </summary>
public static class TelemetryFrameCodec
{
    /// <summary>Current on-wire layout (pipe-separated fields, UTF-8 text).</summary>
    public const string VersionToken = "V2";

    /// <summary>Encodes a frame for UDP transmission (no trailing newline; caller may add one).</summary>
    public static string Encode(TelemetryFrame frame)
    {
        var ms = frame.TimestampUtc.ToUnixTimeMilliseconds();
        return string.Join(
            '|',
            VersionToken,
            frame.Sequence.ToString(CultureInfo.InvariantCulture),
            ms.ToString(CultureInfo.InvariantCulture),
            frame.DeviceId,
            frame.BatteryPercent.ToString("F2", CultureInfo.InvariantCulture),
            frame.TemperatureCelsius.ToString("F2", CultureInfo.InvariantCulture),
            frame.AltitudeMeters.ToString("F2", CultureInfo.InvariantCulture),
            frame.SpeedMetersPerSecond.ToString("F3", CultureInfo.InvariantCulture),
            frame.LatitudeDegrees.ToString("F6", CultureInfo.InvariantCulture),
            frame.LongitudeDegrees.ToString("F6", CultureInfo.InvariantCulture),
            frame.MotorRpm.ToString("F0", CultureInfo.InvariantCulture),
            ((int)frame.ActiveFault).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Tries to parse a datagram payload into a <see cref="TelemetryFrame"/>.</summary>
    public static bool TryDecode(string? line, [NotNullWhen(true)] out TelemetryFrame? frame)
    {
        frame = null;
        if (string.IsNullOrWhiteSpace(line))
            return false;

        var parts = line.Split('|', StringSplitOptions.TrimEntries);
        if (parts.Length != 12)
            return false;

        if (!string.Equals(parts[0], VersionToken, StringComparison.Ordinal))
            return false;

        if (!long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seq))
            return false;

        if (!long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms))
            return false;

        var deviceId = parts[3];
        if (string.IsNullOrWhiteSpace(deviceId) || deviceId.Length > 64)
            return false;

        if (!double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var battery))
            return false;

        if (!double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var temp))
            return false;

        if (!double.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out var alt))
            return false;

        if (!double.TryParse(parts[7], NumberStyles.Float, CultureInfo.InvariantCulture, out var speed))
            return false;

        if (!double.TryParse(parts[8], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat))
            return false;

        if (!double.TryParse(parts[9], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            return false;

        if (!double.TryParse(parts[10], NumberStyles.Float, CultureInfo.InvariantCulture, out var rpm))
            return false;

        if (!int.TryParse(parts[11], NumberStyles.Integer, CultureInfo.InvariantCulture, out var faultCode))
            return false;

        if (!Enum.IsDefined(typeof(FaultType), faultCode))
            return false;

        var fault = (FaultType)faultCode;
        var ts = DateTimeOffset.FromUnixTimeMilliseconds(ms);
        frame = new TelemetryFrame(
            seq,
            ts,
            deviceId,
            battery,
            temp,
            alt,
            speed,
            lat,
            lon,
            rpm,
            fault);

        return true;
    }
}
