using System.Text.Json.Serialization;

namespace AeroTestBench.Core.SecureBoot;

/// <summary>Trust manifest shipped alongside a firmware image (portfolio secure-boot simulation).</summary>
public sealed class FirmwareSecureBootManifest
{
    public const string SchemaValue = "aerobench.secureboot.edu.v1";

    [JsonPropertyName("schema")]
    public string Schema { get; set; } = "";

    [JsonPropertyName("firmware_file")]
    public string FirmwareFile { get; set; } = "";

    [JsonPropertyName("sha256_hash")]
    public string Sha256Hash { get; set; } = "";

    [JsonPropertyName("version")]
    public string Version { get; set; } = "";

    [JsonPropertyName("build_timestamp")]
    public string BuildTimestamp { get; set; } = "";

    [JsonPropertyName("signature_algorithm")]
    public string SignatureAlgorithm { get; set; } = "";

    [JsonPropertyName("signature")]
    public string Signature { get; set; } = "";

    /// <summary>Exact UTF-8 string covered by the RSA signature (must stay stable across tooling).</summary>
    public string BuildCanonicalSigningString() => $"{Version}|{FirmwareFile}|{Sha256Hash}|{BuildTimestamp}";
}
