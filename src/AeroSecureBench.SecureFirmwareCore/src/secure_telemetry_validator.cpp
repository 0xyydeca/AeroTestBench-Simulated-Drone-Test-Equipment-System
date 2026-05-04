#include <aerosecure/secure_telemetry_validator.hpp>

#include <aerosecure/secure_telemetry_packet.hpp>

#include <algorithm>
#include <cctype>

namespace aerosecure {

namespace {

/** Defaults aligned with `TelemetryValidationThresholds.Default` in C# Core (educational simulator). */
constexpr double kMinBattery = 5.0;
constexpr double kMaxBattery = 100.0;
constexpr double kMinTempC = -20.0;
constexpr double kMaxTempC = 85.0;
constexpr double kMinMotorRpm = 0.0;
constexpr double kMaxMotorRpm = 12000.0;
constexpr double kMinAltM = -500.0;
constexpr double kMaxAltM = 15000.0;
constexpr double kMinSpeed = 0.0;
constexpr double kMaxSpeed = 200.0;

bool in_range(const char* label, double v, double lo, double hi, std::string& reason)
{
    if (v < lo || v > hi)
    {
        reason = std::string("REJECT: ") + label + " out of range";
        return false;
    }
    return true;
}

} // namespace

SecureTelemetryValidator::SecureTelemetryValidator(ReplayProtectionService* replay)
    : replay_(replay)
{
}

TelemetryVerdict SecureTelemetryValidator::validate_packet_json(
    const std::string& json_utf8,
    const std::vector<uint8_t>& hmac_key,
    const int64_t verifier_clock_unix_ms,
    const int64_t max_timestamp_stale_ms,
    const int64_t max_timestamp_future_skew_ms)
{
    if (hmac_key.size() < 16)
        return TelemetryVerdict::reject("REJECT: HMAC key shorter than 16 bytes (demo policy)");

    SecureTelemetryPacket p;
    std::string parse_err;
    if (!SecureTelemetryPacket::try_from_json(json_utf8, p, &parse_err))
        return TelemetryVerdict::reject(std::string("REJECT: ") + parse_err);

    // 1) Required fields: try_from_json already enforced presence; enforce non-empty device id.
    std::string id = p.device_id;
    while (!id.empty() && std::isspace(static_cast<unsigned char>(id.front())))
        id.erase(id.begin());
    while (!id.empty() && std::isspace(static_cast<unsigned char>(id.back())))
        id.pop_back();
    if (id.empty())
        return TelemetryVerdict::reject("REJECT: device_id empty");

    std::string fc = p.fault_code;
    while (!fc.empty() && std::isspace(static_cast<unsigned char>(fc.front())))
        fc.erase(fc.begin());
    while (!fc.empty() && std::isspace(static_cast<unsigned char>(fc.back())))
        fc.pop_back();
    if (fc.empty())
        return TelemetryVerdict::reject("REJECT: fault_code empty");

    // 2) Numeric ranges
    std::string r;
    if (p.sequence_number < 0)
        return TelemetryVerdict::reject("REJECT: sequence_number must be >= 0");
    if (!in_range("battery_percent", p.battery_percent, kMinBattery, kMaxBattery, r))
        return TelemetryVerdict::reject(r);
    if (!in_range("temperature_c", p.temperature_c, kMinTempC, kMaxTempC, r))
        return TelemetryVerdict::reject(r);
    if (!in_range("motor_rpm", p.motor_rpm, kMinMotorRpm, kMaxMotorRpm, r))
        return TelemetryVerdict::reject(r);
    if (!in_range("altitude_m", p.altitude_m, kMinAltM, kMaxAltM, r))
        return TelemetryVerdict::reject(r);
    if (!in_range("speed_mps", p.speed_mps, kMinSpeed, kMaxSpeed, r))
        return TelemetryVerdict::reject(r);

    // 3) Timestamp not too old / not crazily in the future
    const int64_t age_ms = verifier_clock_unix_ms - p.timestamp_unix_ms;
    if (age_ms > max_timestamp_stale_ms)
        return TelemetryVerdict::reject("REJECT: timestamp too old (stale packet)");
    const int64_t ahead_ms = p.timestamp_unix_ms - verifier_clock_unix_ms;
    if (ahead_ms > max_timestamp_future_skew_ms)
        return TelemetryVerdict::reject("REJECT: timestamp too far in future");

    // 4) HMAC authentication tag (before replay so a bad tag does not consume sequence state)
    if (!p.verify_auth_tag(crypto_, hmac_key))
        return TelemetryVerdict::reject("REJECT: invalid authentication tag (HMAC)");

    // 5) Replay / monotonic sequence (per device_id)
    if (replay_)
    {
        if (!replay_->try_accept_telemetry(id, p.sequence_number))
            return TelemetryVerdict::reject("REJECT: replay or non-advancing sequence");
    }

    return TelemetryVerdict::accept();
}

} // namespace aerosecure
