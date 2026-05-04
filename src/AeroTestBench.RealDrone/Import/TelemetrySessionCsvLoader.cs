using System.Globalization;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;

namespace AeroTestBench.RealDrone.Import;

/// <summary>
/// Loads simulated <see cref="TelemetryFrame"/> rows from CSV. Expected header:
/// <c>sequence,timestamp_utc,device_id,battery_percent,temperature_celsius,altitude_meters,speed_meters_per_second,latitude_degrees,longitude_degrees,motor_rpm,active_fault</c>
/// (export this format from your simulator run or convert UDP JSON logs).
/// </summary>
public static class TelemetrySessionCsvLoader
{
    public const string ExpectedHeader =
        "sequence,timestamp_utc,device_id,battery_percent,temperature_celsius,altitude_meters,speed_meters_per_second,latitude_degrees,longitude_degrees,motor_rpm,active_fault";

    public static bool TryLoad(string csvFilePath, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out List<TelemetryFrame>? frames, out string? errorMessage)
    {
        frames = null;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(csvFilePath) || !File.Exists(csvFilePath))
        {
            errorMessage = "Simulated CSV path is missing or the file does not exist.";
            return false;
        }

        var list = new List<TelemetryFrame>();
        var sawHeader = false;
        foreach (var raw in File.ReadLines(csvFilePath))
        {
            var line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                continue;

            if (!sawHeader)
            {
                if (line.StartsWith("sequence,", StringComparison.OrdinalIgnoreCase))
                {
                    sawHeader = true;
                    continue;
                }

                errorMessage = $"Simulated CSV must start with header: {ExpectedHeader}";
                return false;
            }

            var row = ParseRow(line);
            if (row is null)
            {
                errorMessage = $"Unparseable simulated telemetry row: {line}";
                return false;
            }

            list.Add(row);
        }

        if (list.Count == 0)
        {
            errorMessage = "Simulated CSV contained no data rows.";
            return false;
        }

        list.Sort(static (a, b) => a.Sequence.CompareTo(b.Sequence));
        frames = list;
        return true;
    }

    private static TelemetryFrame? ParseRow(string line)
    {
        var p = CsvLineTokenizer.Split(line);
        if (p.Count < 11)
            return null;

        if (!CsvLineTokenizer.TryParseLong(p[0], out var seq))
            return null;
        if (!DateTimeOffset.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var ts))
            return null;

        var device = p[2];
        if (!CsvLineTokenizer.TryParseDouble(p[3], out var bat))
            return null;
        if (!CsvLineTokenizer.TryParseDouble(p[4], out var temp))
            return null;
        if (!CsvLineTokenizer.TryParseDouble(p[5], out var alt))
            return null;
        if (!CsvLineTokenizer.TryParseDouble(p[6], out var spd))
            return null;
        if (!CsvLineTokenizer.TryParseDouble(p[7], out var lat))
            return null;
        if (!CsvLineTokenizer.TryParseDouble(p[8], out var lon))
            return null;
        if (!CsvLineTokenizer.TryParseDouble(p[9], out var rpm))
            return null;

        var faultPart = p[10].Trim();
        FaultType fault;
        if (!Enum.TryParse(faultPart, ignoreCase: true, out fault))
        {
            if (!int.TryParse(faultPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fi) ||
                !Enum.IsDefined(typeof(FaultType), fi))
            {
                return null;
            }

            fault = (FaultType)fi;
        }

        return new TelemetryFrame(
            seq,
            ts,
            device,
            bat,
            temp,
            alt,
            spd,
            lat,
            lon,
            rpm,
            fault);
    }
}
