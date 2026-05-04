/**
 * AeroSecureBench — native security micro-benchmark (portfolio / teaching).
 *
 * Measures mean wall-clock time for JSON+HMAC telemetry/command validation, secure-boot verify,
 * and raw HMAC-SHA256 over representative payloads. Compare with **SEC-PERF-001** (telemetry mean
 * verify under 5 ms) in docs/REQUIREMENTS.md — this C++ path uses **`aerosecure::SecureTelemetryValidator`**
 * (educational JSON model), not the C# `AuthenticatedTelemetryWire` envelope, but the **budget idea**
 * is the same: security on the **hot path** must stay predictable.
 */

#include <aerosecure/crypto_service.hpp>
#include <aerosecure/replay_protection_service.hpp>
#include <aerosecure/secure_boot_verifier.hpp>
#include <aerosecure/secure_command_packet.hpp>
#include <aerosecure/secure_command_validator.hpp>
#include <aerosecure/secure_telemetry_packet.hpp>
#include <aerosecure/secure_telemetry_validator.hpp>

#include <chrono>
#include <cstring>
#include <cstdlib>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <sstream>
#include <string>
#include <vector>

#ifndef FIRMWARE_TEST_DIR
#define FIRMWARE_TEST_DIR "."
#endif

namespace {

using clock = std::chrono::steady_clock;

double millis(const std::chrono::nanoseconds ns)
{
    return std::chrono::duration<double, std::milli>(ns).count();
}

std::string read_all(const std::string& path)
{
    std::ifstream f(path, std::ios::binary);
    if (!f)
        return {};
    std::ostringstream ss;
    ss << f.rdbuf();
    return ss.str();
}

std::vector<uint8_t> demo_key()
{
    return std::vector<uint8_t>(32, 0x5Au);
}

void fill_telemetry(aerosecure::SecureTelemetryPacket& p, const int64_t seq, const int64_t ts_ms)
{
    p.device_id = "bench-uut-1";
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

void fill_command(aerosecure::SecureCommandPacket& p, const int64_t seq, const int64_t ts_ms)
{
    p.command_name = "STATUS";
    p.timestamp_unix_ms = ts_ms;
    p.sequence_number = seq;
    p.operator_id = "operator-bench";
    p.auth_tag.clear();
}

constexpr int kTelemetryWarmup = 400;
constexpr int kTelemetryIters = 4'000;
constexpr int kCommandWarmup = 400;
constexpr int kCommandIters = 3'000;
constexpr int kSecureBootWarmup = 10;
constexpr int kSecureBootIters = 80;
constexpr int kHmacWarmup = 400;
constexpr int kHmacIters = 8'000;

/** Portfolio ceiling aligned with **SEC-PERF-001** (telemetry authentication mean &lt; 5 ms). */
constexpr double kTelemetryMeanCapMs = 5.0;

} // namespace

int main()
{
    const std::vector<uint8_t> key = demo_key();
    constexpr int64_t kClockTel = 1777000000000LL;
    constexpr int64_t kClockCmd = 1778000000000LL;
    constexpr int64_t kStale = 60'000;
    constexpr int64_t kFuture = 5'000;

    aerosecure::CryptoService crypto;
    std::vector<std::string> telemetry_json;
    telemetry_json.reserve(static_cast<size_t>(kTelemetryWarmup + kTelemetryIters));
    for (int i = 0; i < kTelemetryWarmup + kTelemetryIters; ++i)
    {
        aerosecure::SecureTelemetryPacket p;
        fill_telemetry(p, i + 1, kClockTel);
        p.compute_auth_tag(crypto, key);
        telemetry_json.push_back(p.to_json());
    }

    std::vector<std::string> command_json;
    command_json.reserve(static_cast<size_t>(kCommandWarmup + kCommandIters));
    for (int i = 0; i < kCommandWarmup + kCommandIters; ++i)
    {
        aerosecure::SecureCommandPacket c;
        fill_command(c, i + 1, kClockCmd);
        c.compute_auth_tag(crypto, key);
        command_json.push_back(c.to_json());
    }

    aerosecure::ReplayProtectionService replay_tel;
    aerosecure::SecureTelemetryValidator tv(&replay_tel);
    for (int i = 0; i < kTelemetryWarmup; ++i)
    {
        const auto r = tv.validate_packet_json(telemetry_json[static_cast<size_t>(i)], key, kClockTel, kStale, kFuture);
        if (!r.is_accept())
            return 3;
    }
    const auto t_tel0 = clock::now();
    for (int i = 0; i < kTelemetryIters; ++i)
    {
        const auto r = tv.validate_packet_json(
            telemetry_json[static_cast<size_t>(kTelemetryWarmup + i)], key, kClockTel, kStale, kFuture);
        if (!r.is_accept())
            return 3;
    }
    const auto t_tel1 = clock::now();
    const double telemetry_avg_ms = millis(t_tel1 - t_tel0) / static_cast<double>(kTelemetryIters);

    aerosecure::ReplayProtectionService replay_cmd;
    aerosecure::SecureCommandValidator cv(&replay_cmd);
    for (int i = 0; i < kCommandWarmup; ++i)
    {
        const auto r = cv.validate_packet_json(command_json[static_cast<size_t>(i)], key, kClockCmd, kStale, kFuture);
        if (!r.is_ok())
            return 4;
    }
    const auto t_cmd0 = clock::now();
    for (int i = 0; i < kCommandIters; ++i)
    {
        const auto r = cv.validate_packet_json(
            command_json[static_cast<size_t>(kCommandWarmup + i)], key, kClockCmd, kStale, kFuture);
        if (!r.is_ok())
            return 4;
    }
    const auto t_cmd1 = clock::now();
    const double command_avg_ms = millis(t_cmd1 - t_cmd0) / static_cast<double>(kCommandIters);

    const std::string fw_dir = FIRMWARE_TEST_DIR;
    const std::string manifest_json = read_all(fw_dir + "/manifest.json");
    const std::string pub_pem = read_all(fw_dir + "/trusted_pubkey.pem");
    std::vector<uint8_t> fw_image;
    aerosecure::SecureBootVerifier boot;
    double secure_boot_ms = 0.0;
    if (!manifest_json.empty() && !pub_pem.empty())
    {
        std::ifstream img(fw_dir + "/firmware.bin", std::ios::binary);
        if (img)
        {
            img.seekg(0, std::ios::end);
            const auto sz = img.tellg();
            if (sz > 0)
            {
                img.seekg(0, std::ios::beg);
                fw_image.resize(static_cast<size_t>(sz));
                static_cast<void>(img.read(reinterpret_cast<char*>(fw_image.data()), sz));
            }
        }
        if (!fw_image.empty())
        {
            for (int i = 0; i < kSecureBootWarmup; ++i)
            {
                const auto r = boot.verify(fw_image, manifest_json, pub_pem);
                if (!r.is_ok())
                    return 5;
            }
            const auto t_sb0 = clock::now();
            for (int i = 0; i < kSecureBootIters; ++i)
            {
                const auto r = boot.verify(fw_image, manifest_json, pub_pem);
                if (!r.is_ok())
                    return 5;
            }
            const auto t_sb1 = clock::now();
            secure_boot_ms = millis(t_sb1 - t_sb0) / static_cast<double>(kSecureBootIters);
        }
    }

    aerosecure::SecureTelemetryPacket hmac_pkt;
    fill_telemetry(hmac_pkt, 1, kClockTel);
    unsigned char mac_out[32];
    const std::string mac_body = hmac_pkt.signing_bytes_utf8();
    const std::string mac_input = std::string("TELMACv1|") + mac_body;
    for (int i = 0; i < kHmacWarmup; ++i)
    {
        if (!crypto.hmac_sha256(
                key.data(),
                key.size(),
                reinterpret_cast<const uint8_t*>(mac_input.data()),
                mac_input.size(),
                mac_out))
            return 6;
    }
    const auto t_hg0 = clock::now();
    for (int i = 0; i < kHmacIters; ++i)
    {
        if (!crypto.hmac_sha256(
                key.data(),
                key.size(),
                reinterpret_cast<const uint8_t*>(mac_input.data()),
                mac_input.size(),
                mac_out))
            return 6;
    }
    const auto t_hg1 = clock::now();
    const double hmac_gen_avg_ms = millis(t_hg1 - t_hg0) / static_cast<double>(kHmacIters);

    hmac_pkt.compute_auth_tag(crypto, key);
    for (int i = 0; i < kHmacWarmup; ++i)
    {
        if (!hmac_pkt.verify_auth_tag(crypto, key))
            return 7;
    }
    const auto t_hv0 = clock::now();
    for (int i = 0; i < kHmacIters; ++i)
    {
        if (!hmac_pkt.verify_auth_tag(crypto, key))
            return 7;
    }
    const auto t_hv1 = clock::now();
    const double hmac_val_avg_ms = millis(t_hv1 - t_hv0) / static_cast<double>(kHmacIters);

    std::cout << std::fixed << std::setprecision(3);
    std::cout << "Telemetry validation average: " << telemetry_avg_ms << " ms\n";
    std::cout << "Command validation average: " << command_avg_ms << " ms\n";
    if (secure_boot_ms > 0.0)
        std::cout << "Secure boot verification: " << secure_boot_ms << " ms\n";
    else
        std::cout << "Secure boot verification: (skipped — missing firmware bundle under FIRMWARE_TEST_DIR)\n";
    std::cout << "HMAC generation average: " << hmac_gen_avg_ms << " ms\n";
    std::cout << "HMAC validation average: " << hmac_val_avg_ms << " ms\n";

    if (telemetry_avg_ms > kTelemetryMeanCapMs)
    {
        std::cerr << "WARNING: Telemetry validation mean " << telemetry_avg_ms << " ms exceeds SEC-PERF-001 ceiling ("
                  << kTelemetryMeanCapMs << " ms). See docs/SECURITY_REALTIME_AND_BENCH.md\n";
        const char* enforce = std::getenv("AERO_ENFORCE_SEC_PERF");
        if (enforce && std::strcmp(enforce, "1") == 0)
            return 2;
    }

    return 0;
}
