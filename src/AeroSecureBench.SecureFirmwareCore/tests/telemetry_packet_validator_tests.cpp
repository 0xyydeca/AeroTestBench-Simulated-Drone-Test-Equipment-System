#include <aerosecure/crypto_service.hpp>
#include <aerosecure/replay_protection_service.hpp>
#include <aerosecure/secure_telemetry_packet.hpp>
#include <aerosecure/secure_telemetry_validator.hpp>

#include <cstdlib>
#include <iostream>
#include <string>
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

std::vector<uint8_t> demo_hmac_key()
{
    return std::vector<uint8_t>(32, 0x5Au);
}

void fill_valid_packet(aerosecure::SecureTelemetryPacket& p, const int64_t seq, const int64_t ts_ms)
{
    p.device_id = "drone-sim-1";
    p.timestamp_unix_ms = ts_ms;
    p.sequence_number = seq;
    p.battery_percent = 72.5;
    p.temperature_c = 31.0;
    p.altitude_m = 120.0;
    p.speed_mps = 8.5;
    p.motor_rpm = 4100.0;
    p.fault_code = "NONE";
    p.auth_tag.clear();
}

std::string sign_packet(aerosecure::SecureTelemetryPacket& p)
{
    aerosecure::CryptoService crypto;
    p.compute_auth_tag(crypto, demo_hmac_key());
    return p.to_json();
}

} // namespace

int main()
{
    constexpr int64_t kClockMs = 1777000000000LL;
    constexpr int64_t kStaleMs = 60'000;
    constexpr int64_t kFutureSkewMs = 5'000;

    aerosecure::ReplayProtectionService replay;
    aerosecure::SecureTelemetryValidator tv(&replay);

    // --- Valid signed packet → ACCEPT
    {
        aerosecure::SecureTelemetryPacket p;
        fill_valid_packet(p, 1, kClockMs);
        const std::string wire = sign_packet(p);
        const auto v = tv.validate_packet_json(wire, demo_hmac_key(), kClockMs, kStaleMs, kFutureSkewMs);
        check(v.is_accept(), "valid packet should ACCEPT");
    }

    // --- Malformed JSON → REJECT
    {
        const auto v = tv.validate_packet_json("{not json", demo_hmac_key(), kClockMs, kStaleMs, kFutureSkewMs);
        check(!v.is_accept(), "bad JSON should REJECT");
        check(!v.reason.empty(), "reject should include reason");
    }

    // --- Numeric range → REJECT
    {
        aerosecure::SecureTelemetryPacket p;
        fill_valid_packet(p, 2, kClockMs);
        p.battery_percent = 2.0; // below demo minimum (5%)
        const std::string wire = sign_packet(p);
        const auto v = tv.validate_packet_json(wire, demo_hmac_key(), kClockMs, kStaleMs, kFutureSkewMs);
        check(!v.is_accept(), "out-of-range battery should REJECT");
    }

    // --- Stale timestamp → REJECT
    {
        aerosecure::SecureTelemetryPacket p;
        fill_valid_packet(p, 3, kClockMs - kStaleMs - 10'000);
        const std::string wire = sign_packet(p);
        const auto v = tv.validate_packet_json(wire, demo_hmac_key(), kClockMs, kStaleMs, kFutureSkewMs);
        check(!v.is_accept(), "stale timestamp should REJECT");
    }

    // --- Replay same sequence → REJECT on second call
    {
        replay.reset();
        aerosecure::SecureTelemetryPacket p;
        fill_valid_packet(p, 10, kClockMs);
        const std::string wire = sign_packet(p);
        check(tv.validate_packet_json(wire, demo_hmac_key(), kClockMs, kStaleMs, kFutureSkewMs).is_accept(),
            "first use of sequence should ACCEPT");
        const auto v2 = tv.validate_packet_json(wire, demo_hmac_key(), kClockMs, kStaleMs, kFutureSkewMs);
        check(!v2.is_accept(), "replay of same sequence should REJECT");
    }

    // --- Tampered body (HMAC) → REJECT
    {
        aerosecure::SecureTelemetryPacket p;
        fill_valid_packet(p, 20, kClockMs);
        std::string wire = sign_packet(p);
        const auto pos = wire.find("72.5");
        check(pos != std::string::npos, "expected battery value in JSON");
        wire[pos] = '7';
        wire[pos + 1] = '3';
        replay.reset();
        const auto v = tv.validate_packet_json(wire, demo_hmac_key(), kClockMs, kStaleMs, kFutureSkewMs);
        check(!v.is_accept(), "tampered JSON should REJECT (HMAC)");
    }

    // --- try_from_json round-trip
    {
        aerosecure::SecureTelemetryPacket p;
        fill_valid_packet(p, 30, kClockMs);
        const std::string wire = sign_packet(p);
        aerosecure::SecureTelemetryPacket out;
        std::string err;
        check(aerosecure::SecureTelemetryPacket::try_from_json(wire, out, &err), err.c_str());
        check(out.device_id == p.device_id, "round-trip device_id");
        check(out.sequence_number == p.sequence_number, "round-trip sequence");
    }

    std::cout << "OK: telemetry_packet_validator_tests\n";
    return 0;
}
