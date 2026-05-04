using System.Diagnostics;
using System.Globalization;
using System.Text;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.SecureBoot;
using AeroTestBench.Core.Security;
using Xunit;
using Xunit.Abstractions;

namespace AeroTestBench.Tests;

/// <summary>
/// Micro-benchmarks for simulated security paths (portfolio: real-time cost of crypto + JSON).
/// Normative ceiling: <b>SEC-PERF-001</b> in <c>docs/REQUIREMENTS.md</c>.
/// </summary>
public sealed class SecurityPerformanceBenchmarkTests
{
    private const int TelemetryWarmup = 400;
    private const int TelemetryIterations = 4_000;
    private const int CommandWarmup = 400;
    private const int CommandIterations = 3_000;
    private const int SecureBootWarmup = 10;
    private const int SecureBootIterations = 80;

    private static string RepoFirmwareDir =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "firmware");

    private readonly ITestOutputHelper _output;

    public SecurityPerformanceBenchmarkTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// Prints mean verify latency and enforces <b>SEC-PERF-001</b> (telemetry mean &lt; 5 ms).
    /// Set <c>AERO_ENFORCE_SEC_PERF=0</c> to skip the ceiling assert (still prints metrics).
    /// </summary>
    [Fact]
    public void Security_crypto_benchmarks_print_means_and_enforce_SEC_PERF_001()
    {
        var enforcePerf = Environment.GetEnvironmentVariable("AERO_ENFORCE_SEC_PERF") is not "0";

        var clock = DateTimeOffset.Parse("2026-05-10T10:00:00Z", CultureInfo.InvariantCulture);
        var key = TelemetrySecurityConstants.DemoSharedKeyUtf8.Span;
        var packetId = Guid.Parse("a1b2c3d4-e5f6-4789-a012-3456789abcde");
        var frame = new TelemetryFrame(
            Sequence: 42,
            TimestampUtc: clock,
            DeviceId: "PERF-UUT-1",
            BatteryPercent: 88,
            TemperatureCelsius: 24,
            AltitudeMeters: 12,
            SpeedMetersPerSecond: 0,
            LatitudeDegrees: 0,
            LongitudeDegrees: 0,
            MotorRpm: 2400,
            ActiveFault: FaultType.None);
        var datagram = AuthenticatedTelemetryWire.CreateSignedDatagram(frame, key, packetId);

        for (var i = 0; i < TelemetryWarmup; i++)
        {
            Assert.True(
                AuthenticatedTelemetryWire.TryVerifyDatagram(datagram, key, out _, out _),
                "warmup telemetry verify");
        }

        var swTel = Stopwatch.StartNew();
        for (var i = 0; i < TelemetryIterations; i++)
        {
            Assert.True(
                AuthenticatedTelemetryWire.TryVerifyDatagram(datagram, key, out _, out _),
                "telemetry verify");
        }

        swTel.Stop();
        var telemetryMs = swTel.Elapsed.TotalMilliseconds / TelemetryIterations;

        var cmdKey = Encoding.UTF8.GetBytes("unit-test-tcp-cmd-hmac-key-32b!");
        long lastSeq = 0;
        for (var i = 0; i < CommandWarmup; i++)
        {
            var line = SecureCommandWire.CreateSignedCommandLine("STATUS", cmdKey, i + 1, clock);
            Assert.True(
                SecureCommandWire.TryVerifyAndUnwrap(
                    line,
                    cmdKey,
                    clock,
                    SecureCommandWire.DefaultMaxClockSkew,
                    ref lastSeq,
                    out _,
                    out _),
                "warmup command verify");
        }

        lastSeq = 0;
        var swCmd = Stopwatch.StartNew();
        for (var i = 0; i < CommandIterations; i++)
        {
            var seq = i + 1;
            var line = SecureCommandWire.CreateSignedCommandLine("STATUS", cmdKey, seq, clock);
            Assert.True(
                SecureCommandWire.TryVerifyAndUnwrap(
                    line,
                    cmdKey,
                    clock,
                    SecureCommandWire.DefaultMaxClockSkew,
                    ref lastSeq,
                    out _,
                    out _),
                "command verify");
        }

        swCmd.Stop();
        var commandMs = swCmd.Elapsed.TotalMilliseconds / CommandIterations;

        var fwDir = Path.GetFullPath(RepoFirmwareDir);
        Assert.True(Directory.Exists(fwDir), $"Expected firmware directory at {fwDir}");
        var manifestPath = Path.Combine(fwDir, "manifest.json");
        Assert.True(
            SecureBootVerifier.TryLoadManifest(manifestPath, out var manifest, out var mErr) && manifest is not null,
            mErr ?? "manifest load");
        var imagePath = Path.Combine(fwDir, manifest!.FirmwareFile);
        var imageBytes = File.ReadAllBytes(imagePath);
        var pubPem = File.ReadAllText(Path.Combine(fwDir, "trusted_pubkey.pem"));

        for (var i = 0; i < SecureBootWarmup; i++)
        {
            var r = SecureBootVerifier.Verify(imageBytes, manifest, pubPem.AsSpan());
            Assert.True(r.Allowed, r.Detail);
        }

        var swBoot = Stopwatch.StartNew();
        for (var i = 0; i < SecureBootIterations; i++)
        {
            var r = SecureBootVerifier.Verify(imageBytes, manifest, pubPem.AsSpan());
            Assert.True(r.Allowed, r.Detail);
        }

        swBoot.Stop();
        var secureBootMs = swBoot.Elapsed.TotalMilliseconds / SecureBootIterations;

        _output.WriteLine("");
        _output.WriteLine("--- Security performance (mean per call, wall-clock) ---");
        _output.WriteLine($"Telemetry validation time: {telemetryMs:F3} ms");
        _output.WriteLine($"Command validation time: {commandMs:F3} ms");
        _output.WriteLine($"Secure boot verification time: {secureBootMs:F3} ms");
        _output.WriteLine(
            enforcePerf
                ? $"SEC-PERF-001: telemetry mean {telemetryMs:F3} ms shall be < 5 ms (assert enabled)."
                : "SEC-PERF-001 assert skipped (AERO_ENFORCE_SEC_PERF=0).");

        if (enforcePerf)
            Assert.True(telemetryMs < 5.0, $"SEC-PERF-001 failed: telemetry mean {telemetryMs:F3} ms >= 5 ms ceiling.");
    }
}
