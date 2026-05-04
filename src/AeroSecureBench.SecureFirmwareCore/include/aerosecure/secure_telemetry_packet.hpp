#pragma once

#include <aerosecure/crypto_service.hpp>

#include <cstdint>
#include <string>
#include <vector>

namespace aerosecure {

/**
 * SecureTelemetryPacket — **simulated** secure telemetry record + **authentication tag**.
 *
 * **What packet authentication means (short):** we serialize the measurement fields to JSON (without the tag),
 * compute **HMAC-SHA256** with a shared demo key, and store the result as **auth_tag** (Base64).
 * Anyone changing a field breaks the tag — the receiver can **reject** tampered data before trusting it.
 *
 * This class does **not** touch hardware; it is for teaching **embedded-style** checks in user space.
 */
class SecureTelemetryPacket {
public:
    std::string device_id;
    int64_t timestamp_unix_ms{0};
    int64_t sequence_number{0};
    double battery_percent{0};
    double temperature_c{0};
    double altitude_m{0};
    double speed_mps{0};
    double motor_rpm{0};
    /** Wire string such as `NONE`, `LOW_BATTERY`, … (educational vocabulary aligned with the C# simulator). */
    std::string fault_code;
    /** Base64-encoded HMAC-SHA256 over `signing_bytes_utf8()`. */
    std::string auth_tag;

    /** UTF-8 JSON used as HMAC input (all fields **except** `auth_tag`), stable key order for reproducible tags. */
    [[nodiscard]] std::string signing_bytes_utf8() const;

    /** Full wire JSON including `auth_tag` (readable for demos). */
    [[nodiscard]] std::string to_json() const;

    /**
     * Deserialize from JSON. `auth_tag` may be empty for unsigned packets (validator will reject).
     * @param err optional error text when returning false.
     */
    [[nodiscard]] static bool try_from_json(const std::string& json_utf8, SecureTelemetryPacket& out, std::string* err);

    /** Compute `auth_tag` from current fields using `TELMACv1|` + signing JSON (prefix separates domains). */
    void compute_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key);

    [[nodiscard]] bool verify_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key) const;
};

} // namespace aerosecure
