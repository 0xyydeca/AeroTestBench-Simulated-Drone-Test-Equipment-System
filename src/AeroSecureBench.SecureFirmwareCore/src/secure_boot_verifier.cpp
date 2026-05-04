#include <aerosecure/secure_boot_verifier.hpp>

#include <aerosecure/detail/wire_util.hpp>

#include <filesystem>
#include <fstream>
#include <nlohmann/json.hpp>
#include <openssl/sha.h>
#include <sstream>

namespace aerosecure {

namespace fs = std::filesystem;

static constexpr const char* kBootSchemaEdu = "aerobench.secureboot.edu.v1";
static constexpr const char* kRsaPkcs1Sha256 = "RSA-PKCS1-SHA256";

ValidationResult SecureBootVerifier::verify(
    const std::vector<uint8_t>& firmware_image,
    const std::string& manifest_json_utf8,
    const std::string& rsa_public_key_pem_utf8) const
{
    nlohmann::json j;
    try
    {
        j = nlohmann::json::parse(manifest_json_utf8);
    }
    catch (...)
    {
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "manifest JSON parse error");
    }

    std::string schema, version, firmware_file, sha256_hex, build_ts, sig_alg, sig_b64;
    if (!detail::json_get_string_ci(j, "schema", schema) || !detail::json_get_string_ci(j, "version", version)
        || !detail::json_get_string_ci(j, "firmware_file", firmware_file)
        || !detail::json_get_string_ci(j, "sha256_hash", sha256_hex)
        || !detail::json_get_string_ci(j, "build_timestamp", build_ts)
        || !detail::json_get_string_ci(j, "signature_algorithm", sig_alg)
        || !detail::json_get_string_ci(j, "signature", sig_b64))
    {
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "manifest missing required fields");
    }

    if (schema != kBootSchemaEdu)
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "unknown secure-boot manifest schema");

    if (sig_alg != kRsaPkcs1Sha256)
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "unsupported signature algorithm");

    std::vector<unsigned char> expected_digest;
    if (!crypto_.hex_to_digest32(sha256_hex, expected_digest))
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "sha256_hash invalid (expect 64 hex chars)");

    unsigned char actual_digest[SHA256_DIGEST_LENGTH];
    static_cast<void>(crypto_.sha256(firmware_image.data(), firmware_image.size(), actual_digest));
    if (!crypto_.mac_equal_32(actual_digest, expected_digest.data()))
        return ValidationResult::fail(ValidationResultCode::BootDigestMismatch, "SHA-256 digest mismatch (firmware was modified)");

    const std::string canonical = version + "|" + firmware_file + "|" + sha256_hex + "|" + build_ts;
    std::vector<unsigned char> signature;
    if (!crypto_.base64_decode(sig_b64, signature) || signature.empty())
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "signature Base64 decode failed");

    const auto* msg = reinterpret_cast<const unsigned char*>(canonical.data());
    if (!crypto_.rsa_pkcs1_sha256_verify(msg, canonical.size(), signature, rsa_public_key_pem_utf8))
        return ValidationResult::fail(
            ValidationResultCode::BootSignatureInvalid,
            "RSA signature verification failed (manifest altered or wrong key)");

    return ValidationResult::ok();
}

ValidationResult SecureBootVerifier::verify_bundle(
    const std::string& firmware_directory,
    const std::string& rsa_public_key_pem_utf8) const
{
    if (firmware_directory.empty())
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "firmware directory path empty");

    const fs::path dir = fs::path(firmware_directory);
    const fs::path manifest_path = dir / "manifest.json";
    std::error_code ec;
    if (!fs::exists(manifest_path, ec))
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "manifest.json not found");

    std::string manifest_json;
    {
        std::ifstream f(manifest_path, std::ios::binary);
        if (!f)
            return ValidationResult::fail(ValidationResultCode::BootManifestError, "cannot open manifest.json");
        manifest_json.assign(std::istreambuf_iterator<char>(f), std::istreambuf_iterator<char>());
    }

    nlohmann::json j;
    try
    {
        j = nlohmann::json::parse(manifest_json);
    }
    catch (...)
    {
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "manifest JSON parse error");
    }

    std::string firmware_file;
    if (!detail::json_get_string_ci(j, "firmware_file", firmware_file) || firmware_file.empty())
        return ValidationResult::fail(ValidationResultCode::BootManifestError, "manifest missing firmware_file");

    const fs::path image_path = dir / firmware_file;
    if (!fs::exists(image_path, ec))
        return ValidationResult::fail(ValidationResultCode::BootFirmwareMissing, "firmware image file not found: " + image_path.string());

    std::vector<uint8_t> image;
    {
        std::ifstream f(image_path, std::ios::binary);
        if (!f)
            return ValidationResult::fail(ValidationResultCode::BootFirmwareMissing, "cannot open firmware image");
        f.seekg(0, std::ios::end);
        const auto sz = f.tellg();
        if (sz < 0)
            return ValidationResult::fail(ValidationResultCode::BootManifestError, "firmware image size error");
        f.seekg(0, std::ios::beg);
        image.resize(static_cast<size_t>(sz));
        if (sz > 0 && !f.read(reinterpret_cast<char*>(image.data()), sz))
            return ValidationResult::fail(ValidationResultCode::BootManifestError, "firmware image read failed");
    }

    return verify(image, manifest_json, rsa_public_key_pem_utf8);
}

} // namespace aerosecure
