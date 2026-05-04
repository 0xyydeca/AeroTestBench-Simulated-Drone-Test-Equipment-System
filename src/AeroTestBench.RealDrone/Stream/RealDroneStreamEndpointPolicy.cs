using System.Net;
using System.Net.Sockets;

namespace AeroTestBench.RealDrone.Stream;

/// <summary>
/// Ensures the live-stream probe only targets addresses that are plausibly on <b>your</b> current LAN /
/// drone WiFi — not arbitrary Internet hosts. This is <b>not</b> a substitute for operator judgment:
/// connect only to networks and devices you own or are explicitly authorized to use. The tool does not
/// bypass authentication or perform wide scans; it only opens URLs you list in your own config file.
/// </summary>
public static class RealDroneStreamEndpointPolicy
{
    private static readonly HashSet<string> AllowedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "udp", "tcp", "rtsp", "rtsps", "http", "https",
    };

    /// <summary>Returns <c>true</c> when the URI may be opened by the bench probe; otherwise <paramref name="reason"/> explains the skip.</summary>
    public static bool IsPermitted(Uri uri, out string? reason)
    {
        reason = null;
        if (!uri.IsAbsoluteUri)
        {
            reason = "Relative URIs are not allowed.";
            return false;
        }

        if (!AllowedSchemes.Contains(uri.Scheme))
        {
            reason = $"Scheme '{uri.Scheme}' is not in the allowed set (udp, tcp, rtsp, http, https).";
            return false;
        }

        var host = uri.IdnHost;
        if (string.IsNullOrWhiteSpace(host))
        {
            reason = "Endpoint has no host — refusing ambiguous URLs (this tool only probes explicit private LAN targets).";
            return false;
        }

        if (!IPAddress.TryParse(host, out var ip))
        {
            return IsPermittedHostname(host, out reason);
        }

        if (!IsPrivateOrLoopbackOrLinkLocal(ip))
        {
            reason = $"Address {ip} is not a private, loopback, or IPv6 ULA/link-local range — refusing to avoid probing unrelated networks.";
            return false;
        }

        return true;
    }

    private static bool IsPermittedHostname(string host, out string? reason)
    {
        reason = null;
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
            return true;

        try
        {
            var addrs = Dns.GetHostAddresses(host);
            if (addrs.Length == 0)
            {
                reason = $"DNS returned no addresses for '{host}'.";
                return false;
            }

            foreach (var a in addrs)
            {
                if (!IsPrivateOrLoopbackOrLinkLocal(a))
                {
                    reason = $"Host '{host}' resolves to {a}, which is not an all-private LAN result — refusing.";
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            reason = $"Could not resolve '{host}': {ex.Message}";
            return false;
        }
    }

    private static bool IsPrivateOrLoopbackOrLinkLocal(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip))
            return true;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            if (b.Length != 4)
                return false;

            // 10.0.0.0/8
            if (b[0] == 10)
                return true;
            // 172.16.0.0/12
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                return true;
            // 192.168.0.0/16
            if (b[0] == 192 && b[1] == 168)
                return true;
            // 169.254.0.0/16 (link-local; common on direct AP links)
            if (b[0] == 169 && b[1] == 254)
                return true;
            return false;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal)
                return true;
            // Unique local fc00::/7
            var bytes = ip.GetAddressBytes();
            return bytes.Length > 0 && (bytes[0] & 0xFE) == 0xFC;
        }

        return false;
    }
}
