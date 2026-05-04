#include <aerosecure/crypto_service.hpp>
#include <aerosecure/replay_protection_service.hpp>
#include <aerosecure/secure_command_packet.hpp>
#include <aerosecure/secure_command_validator.hpp>

#include <cstdlib>
#include <iostream>
#include <vector>

namespace {

void fail(const char* msg)
{
    std::cerr << "FAIL: " << msg << '\n';
    std::exit(1);
}

void check(bool ok, const char* msg)
{
    if (!ok)
        fail(msg);
}

std::vector<uint8_t> demo_key(const unsigned char b = 0x2Au)
{
    return std::vector<uint8_t>(32, b);
}

void fill_valid_command(aerosecure::SecureCommandPacket& p, const int64_t seq, const int64_t ts_ms)
{
    p.command_name = "STATUS";
    p.timestamp_unix_ms = ts_ms;
    p.sequence_number = seq;
    p.operator_id = "operator-1";
    p.auth_tag.clear();
}

std::string sign_json(
    aerosecure::SecureCommandPacket& p,
    const std::vector<uint8_t>& key)
{
    aerosecure::CryptoService crypto;
    p.compute_auth_tag(crypto, key);
    return p.to_json();
}

} // namespace

int main()
{
    constexpr int64_t kClock = 1778000000000LL;
    constexpr int64_t kStale = 60'000;
    constexpr int64_t kFuture = 5'000;
    const std::vector<uint8_t> key = demo_key();

    // --- Valid signed command ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        aerosecure::SecureCommandPacket p;
        fill_valid_command(p, 1, kClock);
        const std::string wire = sign_json(p, key);
        const auto r = v.validate_packet_json(wire, key, kClock, kStale, kFuture);
        check(r.is_ok(), "valid command should pass");
    }

    // --- Unknown command ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        aerosecure::SecureCommandPacket p;
        fill_valid_command(p, 10, kClock);
        p.command_name = "EVIL";
        const std::string wire = sign_json(p, key);
        const auto r = v.validate_packet_json(wire, key, kClock, kStale, kFuture);
        check(!r.is_ok(), "unknown command should fail");
        check(r.code == aerosecure::ValidationResultCode::CommandNotAllowed, "expect CommandNotAllowed");
    }

    // --- Missing required field (no operator_id) ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        const std::string bad = R"({"command_name":"STATUS","timestamp_unix_ms":1778000000000,"sequence_number":2,"auth_tag":""})";
        const auto r = v.validate_packet_json(bad, key, kClock, kStale, kFuture);
        check(!r.is_ok(), "missing operator_id should fail");
        check(r.detail.find("missing") != std::string::npos, "detail should mention missing/invalid field");
    }

    // --- Invalid HMAC (tampered body) ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        aerosecure::SecureCommandPacket p;
        fill_valid_command(p, 3, kClock);
        std::string wire = sign_json(p, key);
        const auto pos = wire.find("1778000000000");
        check(pos != std::string::npos, "expected timestamp in JSON");
        wire[pos + 12] = '1'; // last digit 0→1 breaks HMAC; command_name unchanged
        const auto r = v.validate_packet_json(wire, key, kClock, kStale, kFuture);
        check(!r.is_ok(), "tampered command should fail HMAC");
        check(r.code == aerosecure::ValidationResultCode::HmacMismatch, "expect HmacMismatch");
    }

    // --- Invalid HMAC (wrong verifier key) ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        aerosecure::SecureCommandPacket p;
        fill_valid_command(p, 11, kClock);
        const std::string wire = sign_json(p, key);
        const auto r = v.validate_packet_json(wire, demo_key(0x99u), kClock, kStale, kFuture);
        check(!r.is_ok(), "wrong HMAC key should fail");
        check(r.code == aerosecure::ValidationResultCode::HmacMismatch, "expect HmacMismatch for wrong key");
    }

    // --- Missing auth_tag (unsigned wire) ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        const std::string wire =
            R"({"auth_tag":"","command_name":"STATUS","operator_id":"x","sequence_number":20,"timestamp_unix_ms":1778000000000})";
        const auto r = v.validate_packet_json(wire, key, kClock, kStale, kFuture);
        check(!r.is_ok(), "empty auth_tag should fail HMAC");
        check(r.code == aerosecure::ValidationResultCode::HmacMismatch, "expect HmacMismatch");
    }

    // --- Old timestamp ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        aerosecure::SecureCommandPacket p;
        fill_valid_command(p, 4, kClock - kStale - 10'000);
        const std::string wire = sign_json(p, key);
        const auto r = v.validate_packet_json(wire, key, kClock, kStale, kFuture);
        check(!r.is_ok(), "stale timestamp should fail");
        check(r.code == aerosecure::ValidationResultCode::TimestampOutOfRange, "expect TimestampOutOfRange");
    }

    // --- Replayed sequence ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        aerosecure::SecureCommandPacket p;
        fill_valid_command(p, 100, kClock);
        const std::string wire = sign_json(p, key);
        check(v.validate_packet_json(wire, key, kClock, kStale, kFuture).is_ok(), "first seq 100 should pass");
        const auto r2 = v.validate_packet_json(wire, key, kClock, kStale, kFuture);
        check(!r2.is_ok(), "duplicate sequence should fail");
        check(r2.code == aerosecure::ValidationResultCode::ReplayRejected, "expect ReplayRejected");
    }

    // --- Malformed JSON ---
    {
        aerosecure::ReplayProtectionService replay;
        aerosecure::SecureCommandValidator v(&replay);
        const auto r = v.validate_packet_json("{not json", key, kClock, kStale, kFuture);
        check(!r.is_ok(), "malformed JSON should fail");
        check(r.detail.find("malformed") != std::string::npos, "detail should mention malformed");
    }

    // --- is_allowlisted_command_name spot check ---
    check(aerosecure::SecureCommandValidator::is_allowlisted_command_name("  status  "), "status allowlisted");
    check(!aerosecure::SecureCommandValidator::is_allowlisted_command_name("SET_RATE"), "SET_RATE not in C++ list");

    std::cout << "OK: secure_command_validator_tests\n";
    return 0;
}
