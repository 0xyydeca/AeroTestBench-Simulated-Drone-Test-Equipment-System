using System.Globalization;
using System.Text;

namespace AeroTestBench.RealDrone.Import;

/// <summary>Minimal RFC-4180-style field splitter for bench CSVs (no external dependency).</summary>
internal static class CsvLineTokenizer
{
    public static IReadOnlyList<string> Split(string line)
    {
        var fields = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            else
            {
                if (c == '"')
                    inQuotes = true;
                else if (c == ',')
                {
                    fields.Add(sb.ToString());
                    sb.Clear();
                }
                else
                {
                    sb.Append(c);
                }
            }
        }

        fields.Add(sb.ToString());
        return fields;
    }

    public static bool TryParseDouble(string? s, out double v)
    {
        v = 0;
        return !string.IsNullOrWhiteSpace(s) &&
               double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    public static bool TryParseInt(string? s, out int v)
    {
        v = 0;
        return !string.IsNullOrWhiteSpace(s) &&
               int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
    }

    public static bool TryParseLong(string? s, out long v)
    {
        v = 0;
        return !string.IsNullOrWhiteSpace(s) &&
               long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
    }

    public static string StripOuterQuotes(string s)
    {
        s = s.Trim();
        if (s.Length >= 2 && s[0] == '"' && s[^1] == '"')
            return s[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal);
        return s;
    }
}
