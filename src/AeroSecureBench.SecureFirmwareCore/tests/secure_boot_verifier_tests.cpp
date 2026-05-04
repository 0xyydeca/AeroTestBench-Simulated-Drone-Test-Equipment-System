#include <aerosecure/secure_boot_verifier.hpp>

#include <cstdlib>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <sstream>
#include <string>

#ifndef FIRMWARE_TEST_DIR
#define FIRMWARE_TEST_DIR "."
#endif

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

std::string read_all(const std::string& path)
{
    std::ifstream f(path, std::ios::binary);
    if (!f)
        return {};
    std::ostringstream ss;
    ss << f.rdbuf();
    return ss.str();
}

} // namespace

int main()
{
    const std::string fw_dir = FIRMWARE_TEST_DIR;
    const std::string pub_path = fw_dir + "/trusted_pubkey.pem";
    const std::string manifest_path = fw_dir + "/manifest.json";
    const std::string bin_path = fw_dir + "/firmware.bin";

    const std::string pub = read_all(pub_path);
    check(!pub.empty(), "read trusted_pubkey.pem (set FIRMWARE_TEST_DIR to repo firmware/)");

    aerosecure::SecureBootVerifier verifier;

    // --- Valid bundle ---
    {
        const auto r = verifier.verify_bundle(fw_dir, pub);
        check(r.is_ok(), r.detail.c_str());
    }

    // --- Modified firmware (digest mismatch) ---
    {
        const std::string manifest_json = read_all(manifest_path);
        check(!manifest_json.empty(), "read manifest");
        std::vector<uint8_t> bad_image = {0x00, 0x01, 0x02};
        const auto r = verifier.verify(bad_image, manifest_json, pub);
        check(!r.is_ok(), "modified firmware should fail");
        check(r.code == aerosecure::ValidationResultCode::BootDigestMismatch, "expect BootDigestMismatch");
    }

    // --- Modified manifest (signature invalid) ---
    {
        std::string manifest_json = read_all(manifest_path);
        const auto pos = manifest_json.find("\"version\"");
        check(pos != std::string::npos, "expected version key in manifest");
        // Break JSON value without touching signature field (version is in signed canonical string).
        const auto colon = manifest_json.find(':', pos);
        check(colon != std::string::npos, "expected colon after version");
        const auto q1 = manifest_json.find('"', colon);
        check(q1 != std::string::npos, "expected opening quote");
        const auto q2 = manifest_json.find('"', q1 + 1);
        check(q2 != std::string::npos, "expected closing quote");
        if (manifest_json[q1 + 1] == '1')
            manifest_json[q1 + 1] = '2';
        else
            manifest_json[q1 + 1] = '1';

        const std::vector<uint8_t> image = [&]() {
            std::vector<uint8_t> v;
            std::ifstream f(bin_path, std::ios::binary);
            check(!!f, "open firmware.bin");
            f.seekg(0, std::ios::end);
            const auto sz = f.tellg();
            v.resize(static_cast<size_t>(sz));
            f.seekg(0, std::ios::beg);
            static_cast<void>(f.read(reinterpret_cast<char*>(v.data()), sz));
            return v;
        }();

        const auto r = verifier.verify(image, manifest_json, pub);
        check(!r.is_ok(), "modified manifest should fail");
        check(r.code == aerosecure::ValidationResultCode::BootSignatureInvalid, "expect BootSignatureInvalid");
    }

    // --- Missing firmware file ---
    {
        const std::string tmp = fw_dir + "/.secure_boot_test_missing_dir";
        std::error_code ec;
        std::filesystem::create_directories(tmp, ec);
        check(!ec, "create temp dir");
        const std::string mf = tmp + "/manifest.json";
        {
            std::ofstream out(mf);
            out << read_all(manifest_path);
        }
        const auto r = verifier.verify_bundle(tmp, pub);
        check(!r.is_ok(), "missing firmware file should fail");
        check(r.code == aerosecure::ValidationResultCode::BootFirmwareMissing, "expect BootFirmwareMissing");
        std::filesystem::remove_all(tmp, ec);
    }

    std::cout << "OK: secure_boot_verifier_tests\n";
    return 0;
}
