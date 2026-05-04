using System.Net;
using AeroTestBench.DeviceSimulator.Drivers;
using AeroTestBench.Logging;
using Microsoft.Extensions.Logging;

namespace AeroTestBench.DeviceSimulator;

/// <summary>Entry point: starts UDP telemetry loop and TCP command server together.</summary>
public static class Program
{
    public static async Task Main(string[] args)
    {
        BenchLogging.ConfigureGlobalLogger("AeroTestBench.DeviceSimulator");
        using var loggerFactory = BenchLogging.CreateLoggerFactory();
        var rootLog = loggerFactory.CreateLogger("AeroTestBench.DeviceSimulator");

        try
        {
            var options = SimulatorOptions.Parse(args);

            // Register P/Invoke search paths before any simulated driver might touch native exports.
            NativeDriverInterop.ForceManagedFallback = !options.PreferNativeDriver;
            NativeDriverInterop.EnsureResolverRegistered();

            var random = options.RandomSeed is int seed
                ? new Random(seed)
                : new Random();

            if (options.PreferNativeDriver && NativeDriverInterop.IsNativeDriverLoaded)
                rootLog.LogInformation("Optional C++ native driver loaded (GetSimulatedTemperature / MotorRpm / BatteryVoltage).");
            else if (options.PreferNativeDriver)
                rootLog.LogInformation("Optional C++ native driver not found next to executable — using C# simulated drivers only.");

            var envHmac = Environment.GetEnvironmentVariable("AEROTESTBENCH_TELEMETRY_HMAC_KEY");
            var envCmdHmac = Environment.GetEnvironmentVariable("AEROTESTBENCH_COMMAND_HMAC_KEY");
            var telemetryHmacKey = options.UseAuthenticatedTelemetry
                ? options.ResolveTelemetryHmacKeyBytes(envHmac)
                : Array.Empty<byte>();
            var commandHmacKeyBytes = options.UseSecureTcpCommands
                ? options.ResolveCommandHmacKeyBytes(envCmdHmac, envHmac)
                : Array.Empty<byte>();
            var tcpCommandSecurity = options.UseSecureTcpCommands
                ? TcpCommandSecurityOptions.SignedOnly(new ReadOnlyMemory<byte>(commandHmacKeyBytes))
                : TcpCommandSecurityOptions.PlaintextOnly();

            rootLog.LogInformation(
                "Device simulator starting. UDP target {UdpHost}:{UdpPort}, TCP command port {TcpPort}, deviceId={DeviceId}, faultInjectionProbability={FaultRate}, telemetrySecurity={TelemetrySecurity}, tcpCommandSecurity={TcpCmdSecurity}",
                options.RemoteHost,
                options.RemotePort,
                options.TcpCommandPort,
                options.DeviceId,
                options.FaultInjectionProbability,
                options.UseAuthenticatedTelemetry ? "HMAC-SHA256" : "plaintext",
                options.UseSecureTcpCommands ? "signed JSON (aerobench.cmd.v1)" : "plaintext");

            var runtimeState = new DeviceRuntimeState();
            var halState = new SimulatedHalState(random);
            var accel = new SimulatedAccelerometerDriver(halState);
            var gyro = new SimulatedGyroscopeDriver(halState);
            var gps = new SimulatedGpsDriver(halState);
            var battery = new SimulatedBatteryDriver(halState);
            var motorDriver = new SimulatedMotorDriver(halState);
            var generator = new TelemetryGenerator(accel, gyro, gps, battery, motorDriver, options.DeviceId);
            var faultInjector = new FaultInjector(random, options.FaultInjectionProbability);
            var faultInjection = new FaultInjectionService(
                faultInjector,
                random,
                loggerFactory.CreateLogger<FaultInjectionService>());
            var commandProcessor = new CommandProcessor(runtimeState, faultInjection);

            await using var udpSender = new UdpTelemetrySender(
                options.RemoteHost,
                options.RemotePort,
                loggerFactory.CreateLogger<UdpTelemetrySender>());
            await using var tcpServer = new TcpCommandServer(
                IPAddress.Any,
                options.TcpCommandPort,
                commandProcessor,
                faultInjection,
                tcpCommandSecurity,
                loggerFactory.CreateLogger<TcpCommandServer>());

            var drone = new DroneDeviceSimulator(
                runtimeState,
                generator,
                faultInjector,
                faultInjection,
                udpSender,
                loggerFactory.CreateLogger<DroneDeviceSimulator>(),
                options.UseAuthenticatedTelemetry,
                telemetryHmacKey);

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };

            var tcpTask = tcpServer.RunAsync(cts.Token);
            var droneTask = drone.RunAsync(cts.Token);
            await Task.WhenAll(tcpTask, droneTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            rootLog.LogInformation("Simulator stopped (cancelled).");
        }
        catch (Exception ex)
        {
            rootLog.LogCritical(ex, "Device simulator terminated with an error.");
            throw;
        }
        finally
        {
            await BenchLogging.CloseAndFlushAsync().ConfigureAwait(false);
        }
    }
}
