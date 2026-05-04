namespace AeroTestBench.TestStation;

/// <summary>
/// Lets a human operator type bench-style commands that are forwarded to the <see cref="TcpCommandClient"/>.
/// </summary>
/// <remarks>
/// UDP telemetry continues in the background. Type <c>telemetry</c> to print **labeled** snapshots of
/// simulated UDP samples vs optional real-drone video import — they are never mixed without headers.
/// </remarks>
public sealed class OperatorConsole
{
    private readonly TcpCommandClient _client;
    private readonly TelemetryStore _telemetryStore;

    public OperatorConsole(TcpCommandClient client, TelemetryStore telemetryStore)
    {
        _client = client;
        _telemetryStore = telemetryStore;
    }

    /// <summary>Read/eval loop until the user types <c>quit</c> or cancellation fires.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        PrintBanner();

        while (!cancellationToken.IsCancellationRequested)
        {
            Console.Write("device> ");
            var line = Console.ReadLine();
            if (line is null)
                break;

            var trimmed = line.Trim();
            if (trimmed.Length == 0)
                continue;

            if (trimmed.Equals("quit", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("exit", StringComparison.OrdinalIgnoreCase))
                break;

            if (trimmed.Equals("telemetry", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("bench-telemetry", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine();
                Console.WriteLine(_telemetryStore.FormatLabeledSnapshot());
                continue;
            }

            try
            {
                var response = await _client.SendLineAsync(trimmed, cancellationToken).ConfigureAwait(false);
                Console.WriteLine(response);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Could not reach device: " + ex.Message);
            }
        }
    }

    private static void PrintBanner()
    {
        Console.WriteLine(
            """
            --- Operator console (TCP → device simulator) ---
            UDP telemetry from the device is still received on the bench UDP port in parallel.

            Type: telemetry   — show labeled [SYNTHETIC UDP] vs [REAL DRONE STREAM] snapshots (sources kept separate).

            Commands are sent as signed JSON to the device (same demo key as UDP by default). Try:
                 START | TAKEOFF | LAND | STOP | STATUS | RESET_FAULTS | CLEAR_FAULTS | RUN_DIAGNOSTIC | SET_RATE 20
                 INJECT_FAULT LOW_BATTERY | OVERHEAT | MOTOR_FAILURE | SENSOR_DROPOUT
                 INJECT_FAULT INVALID_TELEMETRY | UDP_LOSS 0.35 | TCP_TIMEOUT 12000
            Type: quit
            """);
    }
}
