#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

namespace aerosecure {

class SecureTelemetryPacket;
class SecureCommandPacket;

/**
 * CryptoService — simulated embedded crypto primitives (OpenSSL).
 *
 * **HMAC-SHA256 in this repo (learning notes):**
 *
 * 1. **Authenticity (who):** HMAC proves the message was produced by someone who knows the **shared
 *    secret key** (or by a party who compromised that key). It is **not** public-key cryptography: every
 *    verifier uses the same symmetric key in this educational simulation.
 *
 * 2. **Integrity (tampering):** If an attacker flips bits in the protected payload, the recomputed tag
 *    will (with overwhelming probability) **not** match the transmitted tag — so modification is detected.
 *
 * 3. **No confidentiality:** HMAC **does not encrypt** the payload. The telemetry/command fields stay
 *    readable on the wire; we only attach a short authentication tag so integrity can be checked.
 *
 * 4. **Simulation scope:** This is a **simplified teaching model** (single dev key from env/file, no
 *    provisioning, no key rotation, no side-channel hardening guarantees). Do not copy assumptions into
 *    production systems.
 */
class CryptoService {
public:
    CryptoService() = default;

    /** Construct with a **development** shared secret (≥16 bytes). No production keys in source code. */
    explicit CryptoService(std::vector<uint8_t> dev_hmac_key);

    /** Replace the key used by `Generate*` / `Validate*` helpers (same minimum length policy). */
    void set_dev_hmac_key(std::vector<uint8_t> key);

    [[nodiscard]] const std::vector<uint8_t>& dev_hmac_key() const { return dev_hmac_key_; }

    [[nodiscard]] bool has_dev_hmac_key() const { return dev_hmac_key_.size() >= 16; }

    /** Sets `packet.auth_tag` from current telemetry fields (JSON signing body + `TELMACv1|` prefix). */
    [[nodiscard]] bool GenerateTelemetryAuthTag(SecureTelemetryPacket& packet) const;

    /** Verifies `packet.auth_tag` against current fields using `dev_hmac_key_`. */
    [[nodiscard]] bool ValidateTelemetryAuthTag(const SecureTelemetryPacket& packet) const;

    /** Sets `command.auth_tag` from **`CMDMACv1|`** + stable signing JSON (fields except `auth_tag`). */
    [[nodiscard]] bool GenerateCommandAuthTag(SecureCommandPacket& command) const;

    /** Verifies `command.auth_tag` using `dev_hmac_key_`. */
    [[nodiscard]] bool ValidateCommandAuthTag(const SecureCommandPacket& command) const;

    [[nodiscard]] bool hmac_sha256(
        const uint8_t* key,
        size_t key_len,
        const uint8_t* data,
        size_t data_len,
        unsigned char out_mac[32]) const;

    /** Constant-time compare of 32-byte MACs (mitigates trivial timing side channels in simulation). */
    [[nodiscard]] bool mac_equal_32(const unsigned char* a, const unsigned char* b) const;

    [[nodiscard]] bool sha256(const uint8_t* data, size_t len, unsigned char out_digest[32]) const;

    [[nodiscard]] bool base64_decode(const std::string& in, std::vector<unsigned char>& out) const;

    /** Encode raw bytes to Base64 (no newlines), for placing an HMAC into JSON `auth_tag`. */
    [[nodiscard]] bool base64_encode(const unsigned char* data, size_t len, std::string& out_b64) const;

    /** RSA PKCS#1 v1.5 + SHA-256 over UTF-8 message bytes (manifest canonical string). */
    [[nodiscard]] bool rsa_pkcs1_sha256_verify(
        const uint8_t* message,
        size_t message_len,
        const std::vector<unsigned char>& signature,
        const std::string& rsa_public_key_pem) const;

    /** Decode 64 hex chars → 32 bytes (SHA-256 digest length). */
    [[nodiscard]] bool hex_to_digest32(const std::string& hex_lower_or_upper, std::vector<unsigned char>& out32) const;

private:
    std::vector<uint8_t> dev_hmac_key_;
};

} // namespace aerosecure
