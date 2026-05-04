#include <aerosecure/dev_hmac_key_config.hpp>

#include <cctype>
#include <cstdlib>
#include <fstream>

#include <openssl/crypto.h>

namespace aerosecure {
namespace {

std::string strip_hex_whitespace(const std::string& in)
{
    std::string o;
    o.reserve(in.size());
    for (const unsigned char c : in)
    {
        if (!std::isspace(c))
            o.push_back(static_cast<char>(c));
    }
    return o;
}

bool decode_hex_key(const std::string& hex_raw, std::vector<uint8_t>& out, std::string* err)
{
    const std::string hex = strip_hex_whitespace(hex_raw);
    if (hex.size() < 32)
    {
        if (err)
            *err = "HMAC key hex too short (need at least 32 hex chars = 16 bytes)";
        return false;
    }
    if (hex.size() % 2 != 0)
    {
        if (err)
            *err = "HMAC key hex must have an even number of characters";
        return false;
    }

    long lenl = 0;
    unsigned char* buf = OPENSSL_hexstr2buf(hex.c_str(), &lenl);
    if (!buf || lenl <= 0)
    {
        OPENSSL_free(buf);
        if (err)
            *err = "invalid HMAC key hex";
        return false;
    }
    if (static_cast<size_t>(lenl) < 16)
    {
        OPENSSL_free(buf);
        if (err)
            *err = "decoded HMAC key shorter than 16 bytes (demo policy)";
        return false;
    }
    out.assign(buf, buf + static_cast<size_t>(lenl));
    OPENSSL_free(buf);
    return true;
}

} // namespace

bool load_dev_hmac_key_from_environment(std::vector<uint8_t>& out, std::string* err)
{
    const char* v = std::getenv("AEROTESTBENCH_DEV_HMAC_KEY_HEX");
    if (!v || !*v)
    {
        if (err)
            *err = "environment variable AEROTESTBENCH_DEV_HMAC_KEY_HEX is not set or empty";
        return false;
    }
    return decode_hex_key(v, out, err);
}

bool load_dev_hmac_key_from_hex_file_line(const std::string& path, std::vector<uint8_t>& out, std::string* err)
{
    std::ifstream f(path);
    if (!f)
    {
        if (err)
            *err = "cannot open HMAC key file: " + path;
        return false;
    }
    std::string line;
    while (std::getline(f, line))
    {
        std::string t = line;
        while (!t.empty() && std::isspace(static_cast<unsigned char>(t.front())))
            t.erase(t.begin());
        if (t.empty() || t.front() == '#')
            continue;
        return decode_hex_key(t, out, err);
    }
    if (err)
        *err = "HMAC key file has no non-comment lines: " + path;
    return false;
}

} // namespace aerosecure
