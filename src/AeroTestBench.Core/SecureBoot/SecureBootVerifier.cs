using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AeroTestBench.Core.SecureBoot;

/// <summary>
/// Simulated bootloader policy: <b>SHA-256 digest</b> of the firmware image must match the manifest, then the
/// manifest fields must verify under the <b>RSA</b> trust anchor (PKCS#1 v1.5 + SHA-256).
/// </summary>
public static class SecureBootVerifier
{
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Loads <c>manifest.json</c> from a directory.</summary>
    public static bool TryLoadManifest(string manifestPath, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out FirmwareSecureBootManifest? manifest, out string? error)
    {
        manifest = null;
        error = null;
        try
        {
            var json = File.ReadAllText(manifestPath);
            manifest = JsonSerializer.Deserialize<FirmwareSecureBootManifest>(json, ManifestJsonOptions);
            if (manifest is null)
            {
                error = "Manifest JSON deserialized to null.";
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Verifies firmware bytes against manifest and RSA public key PEM.</summary>
    public static SecureBootVerifyResult Verify(
        ReadOnlySpan<byte> firmwareImage,
        FirmwareSecureBootManifest manifest,
        ReadOnlySpan<char> rsaPublicKeyPem)
    {
        if (!string.Equals(manifest.Schema, FirmwareSecureBootManifest.SchemaValue, StringComparison.Ordinal))
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.ManifestSchema, "Unknown or missing manifest schema.");

        if (string.IsNullOrWhiteSpace(manifest.Version)
            || string.IsNullOrWhiteSpace(manifest.FirmwareFile)
            || string.IsNullOrWhiteSpace(manifest.Sha256Hash)
            || string.IsNullOrWhiteSpace(manifest.BuildTimestamp)
            || string.IsNullOrWhiteSpace(manifest.Signature))
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.ManifestParse, "Manifest is missing required fields.");

        if (!string.Equals(manifest.SignatureAlgorithm, "RSA-PKCS1-SHA256", StringComparison.Ordinal))
            return SecureBootVerifyResult.Fail(
                SecureBootFailureStep.SignatureAlgorithm,
                string.Format(CultureInfo.InvariantCulture, "Unsupported signature algorithm '{0}'.", manifest.SignatureAlgorithm));

        byte[] expectedDigest;
        try
        {
            expectedDigest = Convert.FromHexString(manifest.Sha256Hash);
        }
        catch (FormatException)
        {
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.ManifestParse, "sha256_hash is not valid hexadecimal.");
        }

        if (expectedDigest.Length != 32)
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.ManifestParse, "sha256_hash must decode to 32 bytes (SHA-256).");

        var actualDigest = SHA256.HashData(firmwareImage);
        if (!CryptographicOperations.FixedTimeEquals(actualDigest, expectedDigest))
        {
            var actualHex = Convert.ToHexString(actualDigest).ToLowerInvariant();
            return SecureBootVerifyResult.Fail(
                SecureBootFailureStep.DigestMismatch,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "SHA-256 mismatch. Manifest expects {0}; computed {1}.",
                    manifest.Sha256Hash,
                    actualHex));
        }

        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(manifest.Signature);
        }
        catch (FormatException)
        {
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.SignatureFormat, "signature is not valid Base64.");
        }

        using var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(rsaPublicKeyPem);
        }
        catch (CryptographicException ex)
        {
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.TrustAnchor, "Could not import RSA public key PEM: " + ex.Message);
        }

        var signedBytes = Encoding.UTF8.GetBytes(manifest.BuildCanonicalSigningString());
        var ok = rsa.VerifyData(signedBytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (!ok)
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.SignatureMismatch, "RSA signature verification failed (image or manifest was altered).");

        return SecureBootVerifyResult.Ok();
    }

    /// <summary>Loads image file next to manifest and runs <see cref="Verify"/>.</summary>
    public static SecureBootVerifyResult VerifyBundle(string firmwareDirectory, ReadOnlySpan<char> rsaPublicKeyPem)
    {
        var manifestPath = Path.Combine(firmwareDirectory, "manifest.json");
        if (!File.Exists(manifestPath))
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.ManifestIo, "manifest.json not found.");

        if (!TryLoadManifest(manifestPath, out var manifest, out var err) || manifest is null)
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.ManifestIo, err ?? "Could not read manifest.");

        var imagePath = Path.Combine(firmwareDirectory, manifest.FirmwareFile);
        if (!File.Exists(imagePath))
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.FirmwareIo, $"Firmware image '{manifest.FirmwareFile}' not found.");

        byte[] imageBytes;
        try
        {
            imageBytes = File.ReadAllBytes(imagePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SecureBootVerifyResult.Fail(SecureBootFailureStep.FirmwareIo, ex.Message);
        }

        return Verify(imageBytes, manifest, rsaPublicKeyPem);
    }
}

/// <summary>Outcome of the simulated chain-of-trust checks.</summary>
public readonly record struct SecureBootVerifyResult(bool Allowed, SecureBootFailureStep FailureStep, string? Detail)
{
    public static SecureBootVerifyResult Ok() => new(true, SecureBootFailureStep.None, null);

    public static SecureBootVerifyResult Fail(SecureBootFailureStep step, string detail) => new(false, step, detail);
}

public enum SecureBootFailureStep
{
    None = 0,
    ManifestIo,
    ManifestParse,
    ManifestSchema,
    FirmwareIo,
    DigestMismatch,
    SignatureAlgorithm,
    SignatureFormat,
    TrustAnchor,
    SignatureMismatch
}
