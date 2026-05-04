using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.RealDrone.Models;

/// <summary>
/// One **per-frame** observation row during analysis (timing / dropout / rolling FPS). For session-level
/// bench telemetry use <see cref="AeroTestBench.Core.Models.RealDroneTelemetry"/> and <see cref="Telemetry.RealDroneTelemetryMapper"/>.
/// </summary>
public sealed record RealDroneFrameTelemetry(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string DeviceId,
    double? InterFrameMsSincePrevious,
    bool SuspectedStreamDropout,
    double StreamRollingMeanFpsHz)
{
    /// <summary>Builds a per-frame row from one analyzed <see cref="VideoFrameMetric"/>.</summary>
    public static RealDroneFrameTelemetry FromVideoFrameMetric(string logicalDeviceId, VideoFrameMetric frame)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalDeviceId);
        return new RealDroneFrameTelemetry(
            Sequence: frame.FrameIndex,
            TimestampUtc: frame.ReceivedAtUtc,
            DeviceId: logicalDeviceId,
            InterFrameMsSincePrevious: frame.InterFrameMsSincePrevious,
            SuspectedStreamDropout: frame.SuspectedDropout,
            StreamRollingMeanFpsHz: frame.RollingMeanFpsHz);
    }

    /// <summary>Prefix recommended for <see cref="DeviceId"/> so logs show observation mode.</summary>
    public const string ObservationDeviceIdPrefix = "REAL-OBS:";

    /// <summary>
    /// Maps into the shared bench record for side-by-side tooling. <see cref="TelemetryFrame.SpeedMetersPerSecond"/>
    /// carries <see cref="StreamRollingMeanFpsHz"/> (Hz) — <b>not</b> true airspeed.
    /// </summary>
    public TelemetryFrame ToTelemetryFrame(
        double neutralBatteryPercent = 100.0,
        double neutralTemperatureC = 25.0)
    {
        var id = DeviceId.StartsWith(ObservationDeviceIdPrefix, StringComparison.Ordinal)
            ? DeviceId
            : ObservationDeviceIdPrefix + DeviceId;

        var fps = Math.Clamp(StreamRollingMeanFpsHz, 0.0, 200.0);

        return new TelemetryFrame(
            Sequence: Sequence,
            TimestampUtc: TimestampUtc,
            DeviceId: id,
            BatteryPercent: neutralBatteryPercent,
            TemperatureCelsius: neutralTemperatureC,
            AltitudeMeters: 0.0,
            SpeedMetersPerSecond: fps,
            LatitudeDegrees: 0.0,
            LongitudeDegrees: 0.0,
            MotorRpm: 0.0,
            ActiveFault: FaultType.None);
    }
}
