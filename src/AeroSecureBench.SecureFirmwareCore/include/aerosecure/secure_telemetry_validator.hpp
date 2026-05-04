#pragma once

#include <aerosecure/crypto_service.hpp>
#include <aerosecure/replay_protection_service.hpp>
#include <aerosecure/telemetry_verdict.hpp>

#include <cstdint>
#include <string>
#include <vector>

namespace aerosecure {

/**
 * SecureTelemetryValidator — simulated bench-side gate for **JSON telemetry packets**.
 *
 * Checks:
 * 1. Required JSON fields exist (`SecureTelemetryPacket::try_from_json`).
 * 2. Numeric fields within limits (subset of C# `TelemetryValidationThresholds.Default`).
 * 3. Timestamp freshness (not too old, not too far ahead of verifier clock).
 * 4. HMAC `auth_tag` valid for the signed JSON body (before replay so bad MAC does not advance sequence state).
 * 5. Sequence not replayed / must advance (`ReplayProtectionService` when provided).
 * 6. Result is **ACCEPT** or **REJECT** with a short reason (`TelemetryVerdict`).
 */
class SecureTelemetryValidator {
public:
    explicit SecureTelemetryValidator(ReplayProtectionService* replay = nullptr);

    /**
     * @param max_timestamp_stale_ms reject if `verifier_clock - packet.timestamp` exceeds this.
     * @param max_timestamp_future_skew_ms reject if `packet.timestamp - verifier_clock` exceeds this.
     */
    [[nodiscard]] TelemetryVerdict validate_packet_json(
        const std::string& json_utf8,
        const std::vector<uint8_t>& hmac_key,
        int64_t verifier_clock_unix_ms,
        int64_t max_timestamp_stale_ms,
        int64_t max_timestamp_future_skew_ms);

private:
    CryptoService crypto_;
    ReplayProtectionService* replay_{nullptr};
};

} // namespace aerosecure
