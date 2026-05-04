using System.Globalization;
using System.Text;
using AeroTestBench.Core.Security;
using AeroTestBench.Core.Telemetry;
using AeroTestBench.Core.Validation;
using AeroTestBench.Logging;
using AeroTestBench.RealDrone.Analysis;
using AeroTestBench.RealDrone.Telemetry;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.TestStation;

/// <summary>Wires UDP telemetry ingest, the bench controller, and the operator TCP client to the device.</summary>
public static class StationApplication
{
    public static async Task RunAsync(string[] args)
    {
        BenchLogging.ConfigureGlobalLogger("AeroTestBench.TestStation");
        using var loggerFactory = BenchLogging.CreateLoggerFactory();
        var rootLog = loggerFactory.CreateLogger("AeroTestBench.TestStation");

        var udpPort = 5005;
        var deviceHost = "127.0.0.1";
        var deviceTcpPort = 6000;
        var telemetryPlain = false;
        var allowPlaintextTelemetry = false;
        var tcpPlainCommands = false;
        string? hmacKeyCli = null;
        string? commandHmacKeyCli = null;
        string? realDroneVideoPath = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--real-drone-video" when i + 1 < args.Length:
                    realDroneVideoPath = args[++i];
                    break;
                case "--udp" when i + 1 < args.Length:
                    udpPort = int.Parse(args[++i], CultureInfo.InvariantCulture);
                    break;
                case "--device-host" when i + 1 < args.Length:
                    deviceHost = args[++i];
                    break;
                case "--device-tcp" when i + 1 < args.Length:
                    deviceTcpPort = int.Parse(args[++i], CultureInfo.InvariantCulture);
                    break;
                case "--telemetry-plain":
                    telemetryPlain = true;
                    break;
                case "--allow-plain-telemetry":
                    allowPlaintextTelemetry = true;
                    break;
                case "--hmac-key" when i + 1 < args.Length:
                    hmacKeyCli = args[++i];
                    break;
                case "--tcp-plain-commands":
                    tcpPlainCommands = true;
                    break;
                case "--command-hmac-key" when i + 1 < args.Length:
                    commandHmacKeyCli = args[++i];
                    break;
                case "-h":
                case "--help":
                    PrintUsage();
                    return;
                default:
                    Console.Error.WriteLine("Unknown argument: {0}", args[i]);
                    PrintUsage();
                    return;
            }
        }

        var ingress = ResolveIngressOptions(telemetryPlain, allowPlaintextTelemetry, hmacKeyCli);
        var tcpClientSecurity = ResolveTcpClientCommandSecurity(tcpPlainCommands, commandHmacKeyCli, hmacKeyCli);

        rootLog.LogInformation(
            "Test station starting. UDP listen port {UdpPort}, device TCP {DeviceHost}:{DeviceTcpPort}, udpIngress={Ingress}, tcpCommands={TcpCmd}. Logs directory: {LogDir}",
            udpPort,
            deviceHost,
            deviceTcpPort,
            DescribeIngress(ingress),
            DescribeTcpCommands(tcpClientSecurity),
            BenchLogging.LogDirectory);

        var telemetryStore = new TelemetryStore();
        var testResultStore = new TestResultStore(capacity: 200);
        var stationLog = new ConsoleStationLogger(loggerFactory.CreateLogger<ConsoleStationLogger>());
        var validator = TelemetryValidator.Default;
        var controller = new TestEquipmentController(telemetryStore, testResultStore, validator, stationLog);

        await using var udpReceiver = new UdpTelemetryReceiver(
            udpPort,
            controller,
            stationLog,
            loggerFactory.CreateLogger<UdpTelemetryReceiver>(),
            ingress);
        var udpCts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            udpCts.Cancel();
        };

        var udpTask = Task.Run(() => udpReceiver.RunAsync(udpCts.Token), udpCts.Token);

        if (!string.IsNullOrWhiteSpace(realDroneVideoPath))
        {
            try
            {
                if (!File.Exists(realDroneVideoPath))
                {
                    var abs = Path.GetFullPath(realDroneVideoPath);
                    rootLog.LogWarning("Real-drone import skipped — file not found: {Path}", abs);
                    stationLog.LogRealDroneImportFailed(realDroneVideoPath, $"File not found (resolved: {abs}).");
                }
                else
                {
                    var analyzer = new RealDroneAnalyzer();
                    var analysis = await analyzer.AnalyzeLocalVideoFileAsync(
                            realDroneVideoPath,
                            logicalDeviceId: "KY-UFO-LAB",
                            readOptions: null,
                            maxFrames: null,
                            udpCts.Token)
                        .ConfigureAwait(false);
                    var mapper = new RealDroneTelemetryMapper();
                    var row = mapper.MapToSessionTelemetry(analysis);
                    telemetryStore.UpdateLatestRealDroneStream(row);
                    stationLog.LogRealDroneStreamTelemetry(row);
                    rootLog.LogInformation("Real-drone video import finished for {Path}", realDroneVideoPath);
                }
            }
            catch (OperationCanceledException)
            {
                // Shutting down during decode.
            }
            catch (Exception ex)
            {
                var fail = RealDroneTelemetryMapper.CreateFailure(
                    sessionId: Guid.NewGuid(),
                    timestampUtc: DateTimeOffset.UtcNow,
                    notes: $"Import failed: {ex.Message}");
                telemetryStore.UpdateLatestRealDroneStream(fail);
                stationLog.LogRealDroneImportFailed(realDroneVideoPath, ex.Message);
            }
        }

        await using var tcpClient = new TcpCommandClient(
            deviceHost,
            deviceTcpPort,
            loggerFactory.CreateLogger<TcpCommandClient>(),
            tcpClientSecurity);
        var operatorConsole = new OperatorConsole(tcpClient, telemetryStore);

        try
        {
            await operatorConsole.RunAsync(udpCts.Token).ConfigureAwait(false);
        }
        finally
        {
            udpCts.Cancel();
            try
            {
                await udpTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            rootLog.LogInformation("Test station stopped.");
            await BenchLogging.CloseAndFlushAsync().ConfigureAwait(false);
        }
    }

    private static TelemetryUdpIngressOptions ResolveIngressOptions(
        bool telemetryPlain,
        bool allowPlaintextTelemetry,
        string? hmacKeyCli)
    {
        if (telemetryPlain)
            return TelemetryUdpIngressOptions.PlaintextOnly;

        var env = Environment.GetEnvironmentVariable("AEROTESTBENCH_TELEMETRY_HMAC_KEY");
        var keyText = !string.IsNullOrEmpty(hmacKeyCli) ? hmacKeyCli : env;
        if (string.IsNullOrEmpty(keyText))
            return new TelemetryUdpIngressOptions(TelemetrySecurityConstants.DemoSharedKeyUtf8, allowPlaintextTelemetry);

        var bytes = Encoding.UTF8.GetBytes(keyText);
        if (bytes.Length < 16)
        {
            Console.Error.WriteLine("Telemetry HMAC key must be at least 16 UTF-8 bytes.");
            Environment.Exit(1);
        }

        return new TelemetryUdpIngressOptions(bytes, allowPlaintextTelemetry);
    }

    private static TcpClientCommandSecurityOptions ResolveTcpClientCommandSecurity(
        bool tcpPlainCommands,
        string? commandHmacKeyCli,
        string? telemetryHmacKeyCli)
    {
        if (tcpPlainCommands)
            return TcpClientCommandSecurityOptions.Plaintext();

        var envCmd = Environment.GetEnvironmentVariable("AEROTESTBENCH_COMMAND_HMAC_KEY");
        var envTel = Environment.GetEnvironmentVariable("AEROTESTBENCH_TELEMETRY_HMAC_KEY");
        var keyText = !string.IsNullOrEmpty(commandHmacKeyCli)
            ? commandHmacKeyCli
            : !string.IsNullOrEmpty(envCmd)
                ? envCmd
                : !string.IsNullOrEmpty(telemetryHmacKeyCli)
                    ? telemetryHmacKeyCli
                    : envTel;

        if (string.IsNullOrEmpty(keyText))
            return TcpClientCommandSecurityOptions.SignedDefault();

        var bytes = Encoding.UTF8.GetBytes(keyText);
        if (bytes.Length < 16)
        {
            Console.Error.WriteLine("Command HMAC key must be at least 16 UTF-8 bytes.");
            Environment.Exit(1);
        }

        return new TcpClientCommandSecurityOptions(bytes, useSignedCommands: true);
    }

    private static string DescribeTcpCommands(TcpClientCommandSecurityOptions o) =>
        o.UseSignedCommands ? "signed JSON (HMAC)" : "plaintext (legacy)";

    private static string DescribeIngress(TelemetryUdpIngressOptions o)
    {
        if (o.HmacKey.IsEmpty)
            return "plaintext-only (legacy)";
        return o.AllowPlaintextFallback
            ? "HMAC verified when present; unsigned JSON/pipe allowed"
            : "HMAC-SHA256 authenticated UDP only (demo or custom key)";
    }

    private static void PrintUsage()
    {
        Console.WriteLine(
            """
            AeroTestBench TestStation — UDP telemetry + TCP operator client to device.

            Usage:
              AeroTestBench.TestStation [--udp <listenPort>] [--device-host <ip>] [--device-tcp <port>]
                  [--telemetry-plain] [--allow-plain-telemetry] [--hmac-key <utf8Secret>]
                  [--tcp-plain-commands] [--command-hmac-key <utf8Secret>]

            Telemetry security (default: authenticated UDP with portfolio demo HMAC key):
              --telemetry-plain          Accept only legacy unsigned JSON / pipe (no MAC verification).
              --allow-plain-telemetry    Verify HMAC when the datagram is signed; still accept unsigned frames.
              --hmac-key <utf8Secret>    Override shared secret (≥16 UTF-8 bytes), or set AEROTESTBENCH_TELEMETRY_HMAC_KEY.

            TCP command security (default: signed JSON lines to match the device):
              --tcp-plain-commands       Send legacy plaintext (requires device --tcp-plain-commands).
              --command-hmac-key         Override command PSK, or AEROTESTBENCH_COMMAND_HMAC_KEY; else same as telemetry key/env.

            Defaults: udp 5005, device 127.0.0.1:6000. Start DeviceSimulator first so TCP and UDP endpoints exist.

            Real-drone observation (optional, separate from simulated UDP):
              --real-drone-video <path.mp4>   Analyze a local recording at startup and store a labeled
                                             [REAL DRONE STREAM] session row (type `telemetry` in the console to view).
            """);
    }
}
