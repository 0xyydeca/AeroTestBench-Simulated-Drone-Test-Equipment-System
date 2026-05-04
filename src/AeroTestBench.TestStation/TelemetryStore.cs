using System.Text;
using AeroTestBench.Core.Models;

namespace AeroTestBench.TestStation;

/// <summary>
/// Holds the latest telemetry from **two distinct sources**: simulated UDP aircraft samples and optional
/// **real-drone video import** rows. They are stored separately so the bench never confuses them silently.
/// </summary>
public sealed class TelemetryStore
{
    private readonly object _sync = new();
    private TelemetryFrame? _latestSimulatedUdp;
    private RealDroneTelemetry? _latestRealDroneStream;

    /// <summary>Newest decoded <see cref="TelemetryFrame"/> from the device simulator UDP link.</summary>
    public TelemetryFrame? LatestSimulatedUdp
    {
        get
        {
            lock (_sync)
                return _latestSimulatedUdp;
        }
    }

    /// <summary>Latest session row from a real-drone video analysis import (null until <c>--real-drone-video</c> succeeds).</summary>
    public RealDroneTelemetry? LatestRealDroneStream
    {
        get
        {
            lock (_sync)
                return _latestRealDroneStream;
        }
    }

    /// <summary>Same as <see cref="LatestSimulatedUdp"/> (UDP path only).</summary>
    public TelemetryFrame? Latest => LatestSimulatedUdp;

    /// <summary>Replaces the simulated UDP sample (after JSON deserialize + replay policy).</summary>
    public void UpdateLatest(TelemetryFrame frame)
    {
        lock (_sync)
            _latestSimulatedUdp = frame;
    }

    /// <summary>Stores the latest mapped real-drone session telemetry (does not touch simulated UDP).</summary>
    public void UpdateLatestRealDroneStream(RealDroneTelemetry telemetry)
    {
        ArgumentNullException.ThrowIfNull(telemetry);
        lock (_sync)
            _latestRealDroneStream = telemetry;
    }

    /// <summary>Human-readable snapshot for the operator console — each block is explicitly labeled.</summary>
    public string FormatLabeledSnapshot()
    {
        lock (_sync)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Bench telemetry snapshot (labeled sources — not interchangeable) ===");

            if (_latestSimulatedUdp is null)
            {
                sb.AppendLine("[SYNTHETIC UDP / SIMULATED DRONE] No telemetry yet. Is the device simulator sending signed JSON to this UDP port?");
            }
            else
            {
                var f = _latestSimulatedUdp;
                sb.AppendLine("[SYNTHETIC UDP / SIMULATED DRONE]");
                sb.Append("  Seq=").Append(f.Sequence)
                    .Append(" DeviceId=").Append(f.DeviceId)
                    .Append(" Battery%=").Append(f.BatteryPercent.ToString("F1"))
                    .Append(" TempC=").Append(f.TemperatureCelsius.ToString("F1"))
                    .Append(" AltM=").Append(f.AltitudeMeters.ToString("F1"))
                    .Append(" SpeedMps=").Append(f.SpeedMetersPerSecond.ToString("F2"))
                    .Append(" Fault=").Append(f.ActiveFault)
                    .AppendLine();
            }

            sb.AppendLine();
            if (_latestRealDroneStream is null)
            {
                sb.AppendLine("[REAL DRONE STREAM / VIDEO IMPORT] None loaded. Re-start with: --real-drone-video <path-to.mp4>");
            }
            else
            {
                var r = _latestRealDroneStream;
                sb.AppendLine("[REAL DRONE STREAM / VIDEO IMPORT]");
                sb.Append("  Source=").Append(r.Source)
                    .Append(" SessionId=").Append(r.SessionId)
                    .Append(" Status=").Append(r.ConnectionStatus)
                    .Append(" Score=").Append(r.StreamQualityScore).Append("/100")
                    .AppendLine();
                sb.Append("  Duration_s=").Append(r.VideoDurationSeconds?.ToString("F2") ?? "n/a")
                    .Append(" EstFps=").Append(r.EstimatedFps?.ToString("F2") ?? "n/a")
                    .Append(" ExpectedFps=").Append(r.ExpectedFps?.ToString("F2") ?? "n/a")
                    .AppendLine();
                sb.Append("  Resolution=").Append(r.ResolutionWidth?.ToString() ?? "?").Append('x').Append(r.ResolutionHeight?.ToString() ?? "?")
                    .Append(" Dropouts=").Append(r.DropoutCount)
                    .Append(" LongestDropoutMs=").Append(r.LongestDropoutMs.ToString("F1"))
                    .AppendLine();
                if (!string.IsNullOrWhiteSpace(r.Notes))
                    sb.Append("  Notes: ").AppendLine(r.Notes);
            }

            return sb.ToString();
        }
    }
}
