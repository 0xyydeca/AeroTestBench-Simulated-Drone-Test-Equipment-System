using System.Globalization;
using System.Net;
using System.Text;
using AeroTestBench.Core.Security;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// Simple command-line settings for the simulator (host, port, how often faults appear, etc.).
/// </summary>
public sealed class SimulatorOptions
{
    /// <summary>Where to send UDP datagrams (usually your own machine during development).</summary>
    public IPAddress RemoteHost { get; set; } = IPAddress.Loopback;

    /// <summary>UDP port on the <see cref="RemoteHost"/> that the test station listens on.</summary>
    public int RemotePort { get; set; } = 5005;

    /// <summary>String that shows up inside each telemetry frame (like a pretend serial number).</summary>
    public string DeviceId { get; set; } = "SIM-UUT-001";

    /// <summary>0.0 = almost never inject faults, 1.0 = try every second. 0.05 is a gentle demo default.</summary>
    public double FaultInjectionProbability { get; set; } = 0.05;

    /// <summary>Optional seed so random numbers repeat the same way when debugging.</summary>
    public int? RandomSeed { get; set; }

    /// <summary>TCP port where this device listens for operator commands (START, STOP, …).</summary>
    public int TcpCommandPort { get; set; } = 6000;

    /// <summary>
    /// When false, the simulator never loads the optional C++ <c>AeroTestBench.NativeDriver</c> library (pure C# drivers).
    /// </summary>
    public bool PreferNativeDriver { get; set; } = true;

    /// <summary>When true (default), UDP uses HMAC-SHA256 authenticated envelopes; when false, legacy unsigned JSON.</summary>
    public bool UseAuthenticatedTelemetry { get; set; } = true;

    /// <summary>Optional UTF-8 shared secret for telemetry MAC (≥16 bytes). Null uses the demo portfolio key.</summary>
    public string? TelemetryHmacKey { get; set; }

    /// <summary>When true (default), TCP commands must be HMAC-signed JSON; <c>--tcp-plain-commands</c> disables.</summary>
    public bool UseSecureTcpCommands { get; set; } = true;

    /// <summary>Optional UTF-8 PSK for TCP command MAC (≥16 bytes). Falls back to telemetry key / env / demo.</summary>
    public string? CommandHmacKey { get; set; }

    public static SimulatorOptions Parse(string[] args)
    {
        var o = new SimulatorOptions();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--host" when i + 1 < args.Length:
                    o.RemoteHost = IPAddress.Parse(args[++i]);
                    break;
                case "--port" when i + 1 < args.Length:
                    o.RemotePort = int.Parse(args[++i], CultureInfo.InvariantCulture);
                    break;
                case "--device-id" when i + 1 < args.Length:
                    o.DeviceId = args[++i];
                    break;
                case "--fault-rate" when i + 1 < args.Length:
                    o.FaultInjectionProbability = double.Parse(args[++i], CultureInfo.InvariantCulture);
                    break;
                case "--seed" when i + 1 < args.Length:
                    o.RandomSeed = int.Parse(args[++i], CultureInfo.InvariantCulture);
                    break;
                case "--tcp-command-port" when i + 1 < args.Length:
                    o.TcpCommandPort = int.Parse(args[++i], CultureInfo.InvariantCulture);
                    break;
                case "--no-native":
                    o.PreferNativeDriver = false;
                    break;
                case "--telemetry-plain":
                    o.UseAuthenticatedTelemetry = false;
                    break;
                case "--hmac-key" when i + 1 < args.Length:
                    o.TelemetryHmacKey = args[++i];
                    break;
                case "--tcp-plain-commands":
                    o.UseSecureTcpCommands = false;
                    break;
                case "--command-hmac-key" when i + 1 < args.Length:
                    o.CommandHmacKey = args[++i];
                    break;
                case "-h":
                case "--help":
                    PrintUsage();
                    Environment.Exit(0);
                    break;
                default:
                    Console.Error.WriteLine("Unknown argument: {0}", args[i]);
                    PrintUsage();
                    Environment.Exit(1);
                    break;
            }
        }

        return o;
    }

    /// <summary>Resolves CLI key or <paramref name="environmentUtf8Key"/> to UTF-8 bytes (≥16 bytes), or the demo key.</summary>
    public byte[] ResolveTelemetryHmacKeyBytes(string? environmentUtf8Key)
    {
        var s = !string.IsNullOrEmpty(TelemetryHmacKey) ? TelemetryHmacKey : environmentUtf8Key;
        if (string.IsNullOrEmpty(s))
            return TelemetrySecurityConstants.DemoSharedKeyUtf8.ToArray();

        var bytes = Encoding.UTF8.GetBytes(s);
        if (bytes.Length < 16)
        {
            Console.Error.WriteLine("Telemetry HMAC key must be at least 16 UTF-8 bytes.");
            Environment.Exit(1);
        }

        return bytes;
    }

    /// <summary>
    /// Command PSK: <see cref="CommandHmacKey"/>, then <paramref name="environmentCommandKey"/>, then
    /// <see cref="TelemetryHmacKey"/>, then <paramref name="environmentTelemetryKey"/>, else demo key.
    /// </summary>
    public byte[] ResolveCommandHmacKeyBytes(string? environmentCommandKey, string? environmentTelemetryKey)
    {
        var s = !string.IsNullOrEmpty(CommandHmacKey)
            ? CommandHmacKey
            : !string.IsNullOrEmpty(environmentCommandKey)
                ? environmentCommandKey
                : !string.IsNullOrEmpty(TelemetryHmacKey)
                    ? TelemetryHmacKey
                    : environmentTelemetryKey;
        if (string.IsNullOrEmpty(s))
            return TelemetrySecurityConstants.DemoSharedKeyUtf8.ToArray();

        var bytes = Encoding.UTF8.GetBytes(s);
        if (bytes.Length < 16)
        {
            Console.Error.WriteLine("Command HMAC key must be at least 16 UTF-8 bytes.");
            Environment.Exit(1);
        }

        return bytes;
    }

    private static void PrintUsage()
    {
        Console.WriteLine(
            """
            AeroTestBench DeviceSimulator — simulated drone-like UUT (UDP + TCP commands).

            Usage:
              AeroTestBench.DeviceSimulator [--host <ip>] [--port <udpPort>] [--tcp-command-port <tcpPort>]
                  [--device-id <id>] [--fault-rate <0-1>] [--seed <int>] [--no-native]
                  [--telemetry-plain] [--hmac-key <utf8Secret>] [--tcp-plain-commands] [--command-hmac-key <utf8Secret>]

            Telemetry security (default: HMAC-SHA256 authenticated JSON per datagram):
              Omit --telemetry-plain to send signed envelopes. Shared secret defaults to the portfolio demo key unless
              you pass --hmac-key or set AEROTESTBENCH_TELEMETRY_HMAC_KEY in the environment (≥16 UTF-8 bytes).

            TCP command security (default: signed JSON per line, schema aerobench.cmd.v1):
              Use --tcp-plain-commands for legacy plaintext lines. Command PSK defaults to the same demo key as
              telemetry unless you set --command-hmac-key or AEROTESTBENCH_COMMAND_HMAC_KEY (else falls back to
              telemetry CLI/env keys).

            Optional native driver: build AeroTestBench.NativeDriver (CMake) and copy the shared library next to this
            executable. Use --no-native to force pure C# simulated drivers.

            Defaults: UDP target 127.0.0.1:5005, TCP command server on port 6000, telemetry period 1000 ms.
            """);
    }
}
