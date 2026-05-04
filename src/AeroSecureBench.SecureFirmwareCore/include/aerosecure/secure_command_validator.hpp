#pragma once

#include <aerosecure/crypto_service.hpp>
#include <aerosecure/replay_protection_service.hpp>
#include <aerosecure/validation_result.hpp>

#include <cstdint>
#include <string>
#include <vector>

namespace aerosecure {

/**
 * SecureCommandValidator — **JSON** signed commands: allowlist, HMAC, freshness, optional replay.
 *
 * **Why embedded systems reject unexpected commands (simple):**  
 * Firmware has **limited code space and testing**. Every verb you accept is code you must **get right**
 * under faults, timing, and abuse. A **tight allowlist** means: *“I only do what I explicitly designed for.”*
 * Unknown names are rejected **before** deeper parsing so bugs and attacks have **less attack surface**.
 * Cryptography (HMAC) proves **who touched the bytes** and that they were **not altered**; the allowlist
 * proves the **intent** is one you implemented — **defense in depth** for teaching and for real devices.
 */
class SecureCommandValidator {
public:
    explicit SecureCommandValidator(ReplayProtectionService* replay = nullptr);

    /**
     * Accept path: parse JSON → required strings → allowlisted `command_name` → HMAC → timestamp window
     * → optional monotonic `sequence_number` (global command counter when `replay` is set).
     */
    [[nodiscard]] ValidationResult validate_packet_json(
        const std::string& json_utf8,
        const std::vector<uint8_t>& hmac_key,
        int64_t verifier_clock_unix_ms,
        int64_t max_timestamp_stale_ms,
        int64_t max_timestamp_future_skew_ms);

    /** True if `name` (after trim) is one of the simulator allowlisted verbs (case-insensitive). */
    [[nodiscard]] static bool is_allowlisted_command_name(const std::string& name);

private:
    CryptoService crypto_;
    ReplayProtectionService* replay_{nullptr};
};

} // namespace aerosecure
