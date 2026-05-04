#pragma once

#include <aerosecure/crypto_service.hpp>
#include <aerosecure/validation_result.hpp>

#include <cstdint>
#include <string>
#include <vector>

namespace aerosecure {

/**
 * SecureBootVerifier — **simulated** bootloader trust decision (no flash programming, no MPU).
 *
 * **Why verify before boot? (simple)**  
 * If the CPU starts running **random or attacker-controlled** firmware, it is too late to undo damage
 * (data theft, lying about sensor values, bricking). **Secure boot** means: **measure** the firmware
 * (SHA-256), check it matches a **signed manifest** you trust (OEM public key), and only then hand off
 * to application code. Here we **simulate** that policy in user space for learning.
 *
 * **Manifest (`aerobench.secureboot.edu.v1`):** `firmware_file`, `sha256_hash`, `version`,
 * `build_timestamp`, `signature` (Base64 RSA). The RSA signature covers the UTF-8 canonical string
 * **`version|firmware_file|sha256_hash|build_timestamp`**. Changing the image **or** any signed
 * manifest field without re-signing causes **digest mismatch** or **signature failure**.
 */
class SecureBootVerifier {
public:
    SecureBootVerifier() = default;

    /**
     * Verify `firmware_image` bytes against `manifest_json_utf8` and RSA public key PEM (SPKI).
     * Caller supplies image bytes (e.g. read from `firmware_file` next to the manifest).
     */
    [[nodiscard]] ValidationResult verify(
        const std::vector<uint8_t>& firmware_image,
        const std::string& manifest_json_utf8,
        const std::string& rsa_public_key_pem_utf8) const;

    /**
     * Load `firmware_directory/manifest.json`, read the `firmware_file` path relative to that directory,
     * then run `verify`. Returns **BootFirmwareMissing** (or manifest I/O errors as **BootManifestError**)
     * when files are absent.
     */
    [[nodiscard]] ValidationResult verify_bundle(
        const std::string& firmware_directory,
        const std::string& rsa_public_key_pem_utf8) const;

private:
    CryptoService crypto_;
};

} // namespace aerosecure
