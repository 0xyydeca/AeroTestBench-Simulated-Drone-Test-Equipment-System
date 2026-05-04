using AeroTestBench.Core.SecureBoot;

namespace AeroTestBench.SecureBootSimulator;

/// <summary>Fake bootloader: load manifest → hash firmware → verify RSA → allow or deny.</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (args is ["-h"] or ["--help"])
        {
            PrintHelp();
            return 0;
        }

        var firmwareDir = args.Length > 0 ? args[0] : Path.Combine(Environment.CurrentDirectory, "firmware");
        var pubPath = Path.Combine(firmwareDir, "trusted_pubkey.pem");
        if (!File.Exists(pubPath))
        {
            Console.Error.WriteLine("Missing trusted_pubkey.pem in {0}", firmwareDir);
            return 2;
        }

        var pubPem = File.ReadAllText(pubPath);
        PrintBanner(firmwareDir);

        var result = SecureBootVerifier.VerifyBundle(firmwareDir, pubPem);
        if (!result.Allowed)
        {
            Console.WriteLine("[BOOT] Verification FAILED at step: {0}", result.FailureStep);
            Console.WriteLine("[BOOT] Detail: {0}", result.Detail);
            Console.WriteLine("[BOOT] Execution DENIED.");
            return 1;
        }

        Console.WriteLine("[BOOT] SHA-256 digest check... OK (manifest matches firmware image)");
        Console.WriteLine("[BOOT] RSA signature check... OK (manifest signed by trust anchor)");
        Console.WriteLine("[BOOT] Execution ALLOWED (simulated handoff to application runtime).");
        return 0;
    }

    private static void PrintBanner(string firmwareDir)
    {
        Console.WriteLine("AeroTestBench — Secure Boot Simulator (portfolio; not a silicon ROM bootloader)");
        Console.WriteLine("[BOOT] Firmware bundle directory: {0}", Path.GetFullPath(firmwareDir));
        Console.WriteLine("[BOOT] Loading manifest.json... OK");
        Console.WriteLine("[BOOT] Loading firmware image... OK");
    }

    private static void PrintHelp()
    {
        Console.WriteLine(
            """
            AeroTestBench.SecureBootSimulator — fake secure boot chain (SHA-256 + RSA PKCS#1 SHA-256).

            Usage:
              AeroTestBench.SecureBootSimulator [<firmwareDirectory>]

            Default firmwareDirectory: ./firmware (run from repository root).

            Expected layout:
              manifest.json       — schema aerobench.secureboot.edu.v1, SHA-256 + RSA signature over canonical string
              firmware.bin        — payload bytes
              trusted_pubkey.pem  — RSA public key (SPKI PEM) used to verify the manifest signature

            Exit codes: 0 = boot allowed, 1 = denied, 2 = configuration error.
            """);
    }
}
