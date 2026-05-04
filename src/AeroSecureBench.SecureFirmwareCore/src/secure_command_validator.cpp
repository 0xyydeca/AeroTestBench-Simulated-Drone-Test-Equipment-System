#include <aerosecure/secure_command_validator.hpp>

#include <aerosecure/secure_command_packet.hpp>

#include <cctype>

#if defined(_WIN32)
#define ASB_STRICMP _stricmp
#else
#include <strings.h>
#define ASB_STRICMP strcasecmp
#endif

namespace aerosecure {

namespace {

static const char* kAllowedNames[] = {
    "START",
    "STOP",
    "TAKEOFF",
    "LAND",
    "STATUS",
    "RUN_DIAGNOSTIC",
    "RESET_FAULTS",
    "INJECT_FAULT",
    "CLEAR_FAULTS",
};

void trim_inplace(std::string& s)
{
    while (!s.empty() && std::isspace(static_cast<unsigned char>(s.front())))
        s.erase(s.begin());
    while (!s.empty() && std::isspace(static_cast<unsigned char>(s.back())))
        s.pop_back();
}

} // namespace

SecureCommandValidator::SecureCommandValidator(ReplayProtectionService* replay)
    : replay_(replay)
{
}

bool SecureCommandValidator::is_allowlisted_command_name(const std::string& name)
{
    std::string t = name;
    trim_inplace(t);
    if (t.empty())
        return false;
    for (const char* v : kAllowedNames)
    {
        if (ASB_STRICMP(t.c_str(), v) == 0)
            return true;
    }
    return false;
}

ValidationResult SecureCommandValidator::validate_packet_json(
    const std::string& json_utf8,
    const std::vector<uint8_t>& hmac_key,
    const int64_t verifier_clock_unix_ms,
    const int64_t max_timestamp_stale_ms,
    const int64_t max_timestamp_future_skew_ms)
{
    if (hmac_key.size() < 16)
        return ValidationResult::fail(ValidationResultCode::ParseError, "HMAC key shorter than 16 bytes (demo policy)");

    SecureCommandPacket p;
    std::string err;
    if (!SecureCommandPacket::try_from_json(json_utf8, p, &err))
        return ValidationResult::fail(ValidationResultCode::ParseError, err);

    trim_inplace(p.command_name);
    trim_inplace(p.operator_id);
    if (p.command_name.empty())
        return ValidationResult::fail(ValidationResultCode::ParseError, "command_name empty");
    if (p.operator_id.empty())
        return ValidationResult::fail(ValidationResultCode::ParseError, "operator_id empty");

    if (p.sequence_number < 0)
        return ValidationResult::fail(ValidationResultCode::ParseError, "sequence_number must be >= 0");

    if (!is_allowlisted_command_name(p.command_name))
        return ValidationResult::fail(ValidationResultCode::CommandNotAllowed, "unknown command_name (not on allowlist)");

    if (!p.verify_auth_tag(crypto_, hmac_key))
        return ValidationResult::fail(ValidationResultCode::HmacMismatch, "invalid authentication tag (HMAC)");

    const int64_t age_ms = verifier_clock_unix_ms - p.timestamp_unix_ms;
    if (age_ms > max_timestamp_stale_ms)
        return ValidationResult::fail(ValidationResultCode::TimestampOutOfRange, "timestamp too old (stale command)");
    const int64_t ahead_ms = p.timestamp_unix_ms - verifier_clock_unix_ms;
    if (ahead_ms > max_timestamp_future_skew_ms)
        return ValidationResult::fail(ValidationResultCode::TimestampOutOfRange, "timestamp too far in future");

    if (replay_)
    {
        if (!replay_->try_accept_command(p.sequence_number))
            return ValidationResult::fail(ValidationResultCode::ReplayRejected, "command replay or non-advancing sequence");
    }

    return ValidationResult::ok();
}

} // namespace aerosecure
