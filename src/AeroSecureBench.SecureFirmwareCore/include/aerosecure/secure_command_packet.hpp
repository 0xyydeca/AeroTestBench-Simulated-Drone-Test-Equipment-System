#pragma once

#include <aerosecure/crypto_service.hpp>

#include <cstdint>
#include <string>
#include <vector>

namespace aerosecure {

/**
 * SecureCommandPacket — **educational JSON** command record + **HMAC-SHA256** `auth_tag`.
 *
 * Signing input is **`CMDMACv1|`** plus stable alphabetical JSON of all fields **except** `auth_tag`
 * (same idea as telemetry `TELMACv1|`). Wire JSON includes `auth_tag` (Base64) for readability.
 */
class SecureCommandPacket {
public:
    std::string command_name;
    int64_t timestamp_unix_ms{0};
    int64_t sequence_number{0};
    std::string operator_id;
    /** Base64-encoded HMAC-SHA256 over `signing_bytes_utf8()`. */
    std::string auth_tag;

    [[nodiscard]] std::string signing_bytes_utf8() const;
    [[nodiscard]] std::string to_json() const;

    /** @param err optional error text when returning false. */
    [[nodiscard]] static bool try_from_json(const std::string& json_utf8, SecureCommandPacket& out, std::string* err);

    void compute_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key);
    [[nodiscard]] bool verify_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key) const;
};

} // namespace aerosecure
