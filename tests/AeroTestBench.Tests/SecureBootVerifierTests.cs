using System.Text;
using AeroTestBench.Core.SecureBoot;

namespace AeroTestBench.Tests;

public sealed class SecureBootVerifierTests
{
    private static string RepoFirmwareDir =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "firmware");

    [Fact]
    public void Committed_firmware_bundle_verifies()
    {
        var dir = Path.GetFullPath(RepoFirmwareDir);
        Assert.True(Directory.Exists(dir), "Expected firmware/ under repository root (adjust path if test output layout changes).");

        var pub = File.ReadAllText(Path.Combine(dir, "trusted_pubkey.pem"));
        var r = SecureBootVerifier.VerifyBundle(dir, pub);
        Assert.True(r.Allowed, r.Detail);
    }

    [Fact]
    public void Tampered_firmware_fails_digest_check()
    {
        var dir = Path.GetFullPath(RepoFirmwareDir);
        Assert.True(File.Exists(Path.Combine(dir, "manifest.json")));

        var pub = File.ReadAllText(Path.Combine(dir, "trusted_pubkey.pem"));
        Assert.True(SecureBootVerifier.TryLoadManifest(Path.Combine(dir, "manifest.json"), out var manifest, out _)
                    && manifest is not null);

        var tampered = Encoding.UTF8.GetBytes("AeroTestBench secure-boot demo firmware payload v1-tampered\n");
        var r = SecureBootVerifier.Verify(tampered, manifest!, pub);
        Assert.False(r.Allowed);
        Assert.Equal(SecureBootFailureStep.DigestMismatch, r.FailureStep);
    }

    [Fact]
    public void Roundtrip_sign_and_verify_with_ephemeral_rsa_key()
    {
        var firmware = Encoding.UTF8.GetBytes("tiny image\n");
        var digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(firmware)).ToLowerInvariant();

        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var pubPem = rsa.ExportRSAPublicKeyPem();
        var manifest = new FirmwareSecureBootManifest
        {
            Schema = FirmwareSecureBootManifest.SchemaValue,
            Version = "unit-test",
            FirmwareFile = "unit.bin",
            Sha256Hash = digest,
            BuildTimestamp = "2026-05-01T00:00:00Z",
            SignatureAlgorithm = "RSA-PKCS1-SHA256",
            Signature = ""
        };
        var canonical = Encoding.UTF8.GetBytes(manifest.BuildCanonicalSigningString());
        manifest.Signature = Convert.ToBase64String(
            rsa.SignData(canonical, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1));

        var ok = SecureBootVerifier.Verify(firmware, manifest, pubPem);
        Assert.True(ok.Allowed, ok.Detail);
    }
}
