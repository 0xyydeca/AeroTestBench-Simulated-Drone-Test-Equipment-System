#include <aerosecure/crypto_service.hpp>
#include <aerosecure/dev_hmac_key_config.hpp>
#include <aerosecure/secure_command_packet.hpp>
#include <aerosecure/secure_telemetry_packet.hpp>

#include <cstdlib>
#include <fstream>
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

std::vector<uint8_t> key32(const unsigned char fill)
{
    return std::vector<uint8_t>(32, fill);
}

void fill_telemetry(aerosecure::SecureTelemetryPacket& p)
{
    p.device_id = "test-drone";
    p.timestamp_unix_ms = 1777000000000LL;
    p.sequence_number = 1;
    p.battery_percent = 80.0;
    p.temperature_c = 22.0;
    p.altitude_m = 50.0;
    p.speed_mps = 5.0;
    p.motor_rpm = 3000.0;
    p.fault_code = "NONE";
    p.auth_tag.clear();
}

} // namespace

int main()
{
    // --- No dev key configured → helpers refuse to sign/verify ---
    {
        aerosecure::SecureTelemetryPacket p;
        fill_telemetry(p);
        aerosecure::CryptoService crypto;
        check(!crypto.GenerateTelemetryAuthTag(p), "GenerateTelemetryAuthTag without key should fail");
        check(!crypto.ValidateTelemetryAuthTag(p), "ValidateTelemetryAuthTag without key should fail");
    }

    // --- Valid packet + correct HMAC ---
    {
        aerosecure::SecureTelemetryPacket p;
        fill_telemetry(p);
        aerosecure::CryptoService crypto(key32(0x3Cu));
        check(crypto.GenerateTelemetryAuthTag(p), "GenerateTelemetryAuthTag");
        check(crypto.ValidateTelemetryAuthTag(p), "valid packet should pass ValidateTelemetryAuthTag");
    }

    // --- Modified packet fails ---
    {
        aerosecure::SecureTelemetryPacket p;
        fill_telemetry(p);
        aerosecure::CryptoService crypto(key32(0x3Cu));
        check(crypto.GenerateTelemetryAuthTag(p), "GenerateTelemetryAuthTag");
        p.speed_mps += 0.1;
        check(!crypto.ValidateTelemetryAuthTag(p), "modified packet should fail validation");
    }

    // --- Wrong key fails ---
    {
        aerosecure::SecureTelemetryPacket p;
        fill_telemetry(p);
        aerosecure::CryptoService signer(key32(0x3Cu));
        check(signer.GenerateTelemetryAuthTag(p), "sign");
        aerosecure::CryptoService wrong(key32(0x7Du));
        check(!wrong.ValidateTelemetryAuthTag(p), "wrong key should fail validation");
    }

    // --- Missing auth tag fails ---
    {
        aerosecure::SecureTelemetryPacket p;
        fill_telemetry(p);
        p.auth_tag.clear();
        aerosecure::CryptoService crypto(key32(0x3Cu));
        check(!crypto.ValidateTelemetryAuthTag(p), "missing auth_tag should fail");
    }

    // --- Dev key file loader (uses example pattern bytes, written to a temp path) ---
    {
        const char* tmp = std::getenv("TMPDIR");
        const std::string dir = (tmp && tmp[0]) ? tmp : "/tmp";
        const std::string path = dir + "/aerotestbench_hmac_key_test.hex";
        {
            std::ofstream out(path);
            check(!!out, "open temp key file for write");
            out << "# comment\n";
            out << "0102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f20\n";
        }
        std::vector<uint8_t> loaded;
        std::string err;
        check(aerosecure::load_dev_hmac_key_from_hex_file_line(path, loaded, &err), err.c_str());
        check(loaded.size() == 32, "loaded key length");
        aerosecure::CryptoService crypto(std::move(loaded));
        aerosecure::SecureTelemetryPacket p;
        fill_telemetry(p);
        check(crypto.GenerateTelemetryAuthTag(p), "sign with file-loaded key");
        check(crypto.ValidateTelemetryAuthTag(p), "validate with same key");
    }

    // --- Command JSON round-trip via CryptoService helpers ---
    {
        aerosecure::SecureCommandPacket cmd;
        cmd.command_name = "STATUS";
        cmd.timestamp_unix_ms = 1778000000000LL;
        cmd.sequence_number = 1;
        cmd.operator_id = "op-a";
        cmd.auth_tag.clear();
        aerosecure::CryptoService crypto(key32(0x11u));
        check(crypto.GenerateCommandAuthTag(cmd), "GenerateCommandAuthTag");
        check(crypto.ValidateCommandAuthTag(cmd), "ValidateCommandAuthTag");
        check(!cmd.to_json().empty(), "to_json");
    }

    std::cout << "OK: crypto_service_telemetry_hmac_tests\n";
    return 0;
}
