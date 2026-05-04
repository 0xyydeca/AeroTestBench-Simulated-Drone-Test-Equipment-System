using System.Linq;

namespace AeroTestBench.Core.Security;

/// <summary>
/// Fixed verb allowlist for the simulated secure TCP command line (defense-in-depth after MAC verify).
/// </summary>
public static class SecureCommandAllowlist
{
    private static readonly HashSet<string> AllowedVerbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "START",
        "STOP",
        "TAKEOFF",
        "LAND",
        "STATUS",
        "RESET_FAULTS",
        "CLEAR_FAULTS",
        "RUN_DIAGNOSTIC",
        "INJECT_FAULT",
        "SET_RATE"
    };

    /// <summary>True when the first whitespace-delimited token is an allowed verb.</summary>
    public static bool IsAllowedCommandLine(string commandLineTrimmed)
    {
        if (string.IsNullOrWhiteSpace(commandLineTrimmed))
            return false;

        var t = commandLineTrimmed.Trim();
        var space = t.IndexOf(' ', StringComparison.Ordinal);
        var verb = space < 0 ? t : t[..space];
        return AllowedVerbs.Contains(verb.Trim());
    }

    /// <summary>Human-readable list for errors / docs.</summary>
    public static string AllowedVerbsDisplay =>
        string.Join(", ", AllowedVerbs.OrderBy(s => s, StringComparer.Ordinal));
}
