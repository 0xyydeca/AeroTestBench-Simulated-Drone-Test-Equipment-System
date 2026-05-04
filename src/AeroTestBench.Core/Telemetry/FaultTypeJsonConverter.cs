using System.Text.Json;
using System.Text.Json.Serialization;
using AeroTestBench.Core.Enums;

namespace AeroTestBench.Core.Telemetry;

/// <summary>
/// Maps <see cref="FaultType"/> to the simulator wire strings (<c>NONE</c>, <c>LOW_BATTERY</c>, …) without requiring
/// <c>JsonStringEnumMemberName</c> (not in net8 reference assemblies; avoids pinning a newer out-of-band STJ package).
/// </summary>
public sealed class FaultTypeJsonConverter : JsonConverter<FaultType>
{
    public override FaultType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("Expected string for activeFault.");

        var s = reader.GetString();
        if (string.IsNullOrEmpty(s))
            return FaultType.None;

        return s switch
        {
            "NONE" => FaultType.None,
            "OVERHEAT" => FaultType.OverTemperature,
            "LOW_BATTERY" => FaultType.LowBattery,
            "MOTOR_FAILURE" => FaultType.MotorAnomaly,
            "ALTITUDE_ANOMALY" => FaultType.AltitudeAnomaly,
            "SENSOR_DROPOUT" => FaultType.SensorDropout,
            "OTHER" => FaultType.Other,
            _ => Enum.TryParse(s, ignoreCase: true, out FaultType parsed) ? parsed : FaultType.Other
        };
    }

    public override void Write(Utf8JsonWriter writer, FaultType value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value switch
        {
            FaultType.None => "NONE",
            FaultType.OverTemperature => "OVERHEAT",
            FaultType.LowBattery => "LOW_BATTERY",
            FaultType.MotorAnomaly => "MOTOR_FAILURE",
            FaultType.AltitudeAnomaly => "ALTITUDE_ANOMALY",
            FaultType.SensorDropout => "SENSOR_DROPOUT",
            FaultType.Other => "OTHER",
            _ => "OTHER"
        });
    }
}
