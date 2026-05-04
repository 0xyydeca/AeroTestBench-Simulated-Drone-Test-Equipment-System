/**
 * SecureFirmwareCore — HMAC envelopes (AUTHv1 / CMDv1), replay policy, secure-boot RSA-SHA256.
 * Canonical formats match AeroTestBench.Core (C# reference implementation).
 */
#include <secure_firmware_core.h>

#include <nlohmann/json.hpp>

#include <openssl/bio.h>
#include <openssl/crypto.h>
#include <openssl/evp.h>
#include <openssl/hmac.h>
#include <openssl/pem.h>
#include <openssl/sha.h>

#include <algorithm>
#include <cctype>
#include <cstdio>
#include <cstring>
#include <mutex>
#include <string>
#include <unordered_map>
#include <vector>

#if defined(_WIN32)
#include <time.h>
#define SFC_STRICMP _stricmp
#else
#include <strings.h>
#include <time.h>
#define SFC_STRICMP strcasecmp
#endif

namespace {

constexpr const char* kAuthSchema = "aerobench.auth.v1";
constexpr const char* kCmdSchema = "aerobench.cmd.v1";
constexpr const char* kBootSchema = "aerobench.secureboot.edu.v1";
constexpr const char* kHmacSha256 = "HMAC-SHA256";
constexpr const char* kRsaPkcs1Sha256 = "RSA-PKCS1-SHA256";

const char* kAllowedVerbs[] = {
    "START",
    "STOP",
    "TAKEOFF",
    "LAND",
    "STATUS",
    "RESET_FAULTS",
    "CLEAR_FAULTS",
    "RUN_DIAGNOSTIC",
    "INJECT_FAULT",
    "SET_RATE",
};

struct SfcReplayStoreImpl {
    std::mutex mu;
    std::unordered_map<std::string, int64_t> telemetry_last_seq;
    /** Matches C# SecureCommandWire: first accepted must have sequence > 0 when ref last starts at 0. */
    int64_t cmd_last_seq{0};
};

static SfcReplayStoreImpl* as_impl(SfcReplayStore* p)
{
    return reinterpret_cast<SfcReplayStoreImpl*>(p);
}

void set_err(char* error_buf, size_t error_buf_len, const char* msg)
{
    if (error_buf && error_buf_len > 0)
        std::snprintf(error_buf, error_buf_len, "%s", msg ? msg : "");
}

bool base64_decode(const std::string& in, std::vector<unsigned char>& out)
{
    out.clear();
    if (in.empty())
        return false;

    BIO* b64 = BIO_new(BIO_f_base64());
    BIO_set_flags(b64, BIO_FLAGS_BASE64_NO_NL);
    BIO* mem = BIO_new_mem_buf(in.data(), static_cast<int>(in.size()));
    if (!b64 || !mem)
    {
        BIO_free_all(mem);
        BIO_free(b64);
        return false;
    }
    mem = BIO_push(b64, mem);

    out.resize(in.size());
    const int n = BIO_read(mem, out.data(), static_cast<int>(out.size()));
    BIO_free_all(mem);
    if (n <= 0)
    {
        out.clear();
        return false;
    }
    out.resize(static_cast<size_t>(n));
    return true;
}

bool hmac_sha256(const uint8_t* key, size_t key_len, const uint8_t* data, size_t data_len, unsigned char mac[32])
{
    unsigned int mac_len = 0;
    const unsigned char* p = HMAC(
        EVP_sha256(),
        key,
        static_cast<int>(key_len),
        data,
        data_len,
        mac,
        &mac_len);
    return p != nullptr && mac_len == 32;
}

/** Normalize packetId wire form to 32 lowercase hex (C# Guid "N"). */
std::string guid_to_n(const std::string& in)
{
    std::string o;
    o.reserve(32);
    for (char c : in)
    {
        if (c == '-' || c == '{' || c == '}' || c == '"')
            continue;
        if (!std::isxdigit(static_cast<unsigned char>(c)))
            return {};
        o.push_back(static_cast<char>(std::tolower(static_cast<unsigned char>(c))));
    }
    if (o.size() != 32)
        return {};
    return o;
}

/**
 * Parses a subset of RFC 3339 used by System.Text.Json DateTimeOffset wire values:
 * YYYY-MM-DDTHH:MM:SS[.fff...][Z|±hh:mm]. Civil fields before 'Z' or offset are combined with the offset
 * to produce UTC epoch milliseconds.
 */
bool parse_rfc3339_utc_ms(const std::string& s, int64_t* out_ms)
{
    if (!out_ms || s.size() < 19)
        return false;

    int y = 0, mo = 0, d = 0, h = 0, mi = 0, se = 0;
    if (std::sscanf(s.c_str(), "%d-%d-%dT%d:%d:%d", &y, &mo, &d, &h, &mi, &se) != 6)
        return false;

    int frac_ms = 0;
    size_t pos = 19;
    if (pos < s.size() && s[pos] == '.')
    {
        ++pos;
        int digits = 0;
        while (pos < s.size() && std::isdigit(static_cast<unsigned char>(s[pos])) && digits < 9)
        {
            frac_ms = frac_ms * 10 + (s[pos] - '0');
            ++pos;
            ++digits;
        }
        if (digits == 0)
            return false;
        while (digits < 3)
        {
            frac_ms *= 10;
            ++digits;
        }
        while (digits > 3)
        {
            frac_ms /= 10;
            --digits;
        }
    }

    std::tm tm{};
    tm.tm_year = y - 1900;
    tm.tm_mon = mo - 1;
    tm.tm_mday = d;
    tm.tm_hour = h;
    tm.tm_min = mi;
    tm.tm_sec = se;
    tm.tm_isdst = -1;

#if defined(_WIN32)
    time_t tt = _mkgmtime(&tm);
#else
    time_t tt = timegm(&tm);
#endif
    if (tt == static_cast<time_t>(-1))
        return false;

    /** Milliseconds for the civil date-time interpreted as UTC (correct when suffix is Z). */
    int64_t civil_as_utc_ms = static_cast<int64_t>(tt) * 1000LL + frac_ms;

    if (pos >= s.size())
    {
        *out_ms = civil_as_utc_ms;
        return true;
    }

    if (s[pos] == 'Z')
    {
        *out_ms = civil_as_utc_ms;
        return true;
    }

    if (s[pos] == '+' || s[pos] == '-')
    {
        int oh = 0, om = 0;
        if (std::sscanf(s.c_str() + pos + 1, "%d:%d", &oh, &om) != 2)
        {
            *out_ms = civil_as_utc_ms;
            return true;
        }
        const int64_t off_ms = (static_cast<int64_t>(oh) * 3600LL + static_cast<int64_t>(om) * 60LL) * 1000LL;
        if (s[pos] == '+')
            *out_ms = civil_as_utc_ms - off_ms;
        else
            *out_ms = civil_as_utc_ms + off_ms;
        return true;
    }

    *out_ms = civil_as_utc_ms;
    return true;
}

void trim_inplace(std::string& s)
{
    while (!s.empty() && std::isspace(static_cast<unsigned char>(s.front())))
        s.erase(s.begin());
    while (!s.empty() && std::isspace(static_cast<unsigned char>(s.back())))
        s.pop_back();
}

bool allowlist_command(const std::string& cmd_line)
{
    std::string t = cmd_line;
    trim_inplace(t);
    if (t.empty())
        return false;
    const size_t sp = t.find(' ');
    const std::string verb = (sp == std::string::npos) ? t : t.substr(0, sp);
    for (const char* v : kAllowedVerbs)
    {
        if (SFC_STRICMP(verb.c_str(), v) == 0)
            return true;
    }
    return false;
}

bool json_get_string_ci(const nlohmann::json& j, const char* key, std::string& out)
{
    for (auto it = j.begin(); it != j.end(); ++it)
    {
        if (SFC_STRICMP(it.key().c_str(), key) == 0)
        {
            if (!it->is_string())
                return false;
            out = it->get<std::string>();
            return true;
        }
    }
    return false;
}

bool json_get_int64_ci(const nlohmann::json& j, const char* key, int64_t& out)
{
    for (auto it = j.begin(); it != j.end(); ++it)
    {
        if (SFC_STRICMP(it.key().c_str(), key) == 0)
        {
            if (it->is_number_integer())
            {
                out = it->get<int64_t>();
                return true;
            }
            if (it->is_number_float())
            {
                out = static_cast<int64_t>(it->get<double>());
                return true;
            }
            return false;
        }
    }
    return false;
}

bool hex_to_bytes(const std::string& hex, std::vector<unsigned char>& out)
{
    long lenl = 0;
    unsigned char* buf = OPENSSL_hexstr2buf(hex.c_str(), &lenl);
    if (!buf || lenl != 32)
    {
        OPENSSL_free(buf);
        return false;
    }
    out.assign(buf, buf + static_cast<size_t>(lenl));
    OPENSSL_free(buf);
    return true;
}

} // namespace

extern "C" {

SfcReplayStore* sfc_replay_create(void)
{
    return reinterpret_cast<SfcReplayStore*>(new (std::nothrow) SfcReplayStoreImpl());
}

void sfc_replay_destroy(SfcReplayStore* store)
{
    delete as_impl(store);
}

void sfc_replay_reset(SfcReplayStore* store)
{
    SfcReplayStoreImpl* st = as_impl(store);
    if (!st)
        return;
    std::lock_guard<std::mutex> lock(st->mu);
    st->telemetry_last_seq.clear();
    st->cmd_last_seq = 0;
}

SfcResult sfc_verify_telemetry_datagram(
    const char* datagram_json_utf8,
    const uint8_t* hmac_key,
    size_t hmac_key_len,
    int64_t clock_unix_ms,
    int64_t max_skew_ms,
    SfcReplayStore* replay_store,
    char* error_buf,
    size_t error_buf_len)
{
    if (!datagram_json_utf8 || !hmac_key || hmac_key_len < 16)
    {
        set_err(error_buf, error_buf_len, "invalid arguments or HMAC key shorter than 16 bytes");
        return SFC_ERR_PARSE;
    }

    nlohmann::json j;
    try
    {
        j = nlohmann::json::parse(datagram_json_utf8);
    }
    catch (...)
    {
        set_err(error_buf, error_buf_len, "envelope JSON parse error");
        return SFC_ERR_PARSE;
    }

    std::string schema, algorithm, payload_json, mac_b64, packet_raw, ts_str;
    int64_t envelope_seq = 0;
    if (!json_get_string_ci(j, "schema", schema) || !json_get_string_ci(j, "algorithm", algorithm)
        || !json_get_string_ci(j, "payloadJson", payload_json) || !json_get_string_ci(j, "mac", mac_b64)
        || !json_get_string_ci(j, "packetId", packet_raw) || !json_get_string_ci(j, "timestampUtc", ts_str)
        || !json_get_int64_ci(j, "sequence", envelope_seq))
    {
        set_err(error_buf, error_buf_len, "envelope missing required fields");
        return SFC_ERR_PARSE;
    }

    if (schema != kAuthSchema)
    {
        set_err(error_buf, error_buf_len, "unknown telemetry schema");
        return SFC_ERR_SCHEMA;
    }
    if (algorithm != kHmacSha256)
    {
        set_err(error_buf, error_buf_len, "unsupported HMAC algorithm");
        return SFC_ERR_SCHEMA;
    }

    nlohmann::json inner;
    try
    {
        inner = nlohmann::json::parse(payload_json);
    }
    catch (...)
    {
        set_err(error_buf, error_buf_len, "inner telemetry JSON parse error");
        return SFC_ERR_PARSE;
    }

    int64_t inner_seq = 0;
    std::string device_id;
    if (!json_get_int64_ci(inner, "sequence", inner_seq) || !json_get_string_ci(inner, "deviceId", device_id))
    {
        set_err(error_buf, error_buf_len, "inner telemetry missing sequence or deviceId");
        return SFC_ERR_PARSE;
    }

    if (inner_seq != envelope_seq)
    {
        set_err(error_buf, error_buf_len, "inner sequence does not match envelope sequence");
        return SFC_ERR_SEQUENCE_MISMATCH;
    }

    const std::string packet_n = guid_to_n(packet_raw);
    if (packet_n.empty())
    {
        set_err(error_buf, error_buf_len, "packetId is not a valid GUID");
        return SFC_ERR_PARSE;
    }

    int64_t ts_ms = 0;
    if (!parse_rfc3339_utc_ms(ts_str, &ts_ms))
    {
        set_err(error_buf, error_buf_len, "timestampUtc parse failed");
        return SFC_ERR_PARSE;
    }

    char prefix[96];
    const int pn = std::snprintf(
        prefix,
        sizeof(prefix),
        "AUTHv1|%s|%lld|%lld|",
        packet_n.c_str(),
        static_cast<long long>(envelope_seq),
        static_cast<long long>(ts_ms));
    if (pn <= 0 || static_cast<size_t>(pn) >= sizeof(prefix))
    {
        set_err(error_buf, error_buf_len, "canonical prefix overflow");
        return SFC_ERR_INTERNAL;
    }

    std::vector<unsigned char> canonical;
    canonical.reserve(static_cast<size_t>(pn) + payload_json.size());
    canonical.insert(canonical.end(), prefix, prefix + pn);
    canonical.insert(canonical.end(), payload_json.begin(), payload_json.end());

    std::vector<unsigned char> mac_bytes;
    if (!base64_decode(mac_b64, mac_bytes) || mac_bytes.size() != 32)
    {
        set_err(error_buf, error_buf_len, "mac is not valid Base64 or wrong length");
        return SFC_ERR_PARSE;
    }

    unsigned char computed[32];
    if (!hmac_sha256(hmac_key, hmac_key_len, canonical.data(), canonical.size(), computed))
    {
        set_err(error_buf, error_buf_len, "HMAC computation failed");
        return SFC_ERR_INTERNAL;
    }

    if (CRYPTO_memcmp(computed, mac_bytes.data(), 32) != 0)
    {
        set_err(error_buf, error_buf_len, "HMAC mismatch");
        return SFC_ERR_HMAC;
    }

    const int64_t skew = ts_ms - clock_unix_ms;
    if (skew < -max_skew_ms || skew > max_skew_ms)
    {
        set_err(error_buf, error_buf_len, "timestamp outside allowed skew");
        return SFC_ERR_TIMESTAMP;
    }

    if (replay_store)
    {
        SfcReplayStoreImpl* rs = as_impl(replay_store);
        std::lock_guard<std::mutex> lock(rs->mu);
        const auto it = rs->telemetry_last_seq.find(device_id);
        if (it != rs->telemetry_last_seq.end())
        {
            if (inner_seq <= it->second)
            {
                set_err(error_buf, error_buf_len, "telemetry replay or non-advancing sequence");
                return SFC_ERR_REPLAY;
            }
        }
        rs->telemetry_last_seq[device_id] = inner_seq;
    }

    return SFC_OK;
}

SfcResult sfc_verify_command_line(
    const char* command_json_utf8,
    const uint8_t* hmac_key,
    size_t hmac_key_len,
    int64_t clock_unix_ms,
    int64_t max_skew_ms,
    SfcReplayStore* replay_store,
    char* error_buf,
    size_t error_buf_len)
{
    if (!command_json_utf8 || !hmac_key || hmac_key_len < 16)
    {
        set_err(error_buf, error_buf_len, "invalid arguments or HMAC key shorter than 16 bytes");
        return SFC_ERR_PARSE;
    }

    nlohmann::json j;
    try
    {
        j = nlohmann::json::parse(command_json_utf8);
    }
    catch (...)
    {
        set_err(error_buf, error_buf_len, "command JSON parse error");
        return SFC_ERR_PARSE;
    }

    std::string schema, algorithm, cmd_line, mac_b64, ts_str;
    int64_t seq = 0;
    if (!json_get_string_ci(j, "schema", schema) || !json_get_string_ci(j, "algorithm", algorithm)
        || !json_get_string_ci(j, "commandLine", cmd_line) || !json_get_string_ci(j, "mac", mac_b64)
        || !json_get_string_ci(j, "timestampUtc", ts_str) || !json_get_int64_ci(j, "sequence", seq))
    {
        set_err(error_buf, error_buf_len, "command envelope missing required fields");
        return SFC_ERR_PARSE;
    }

    if (schema != kCmdSchema || algorithm != kHmacSha256)
    {
        set_err(error_buf, error_buf_len, "unknown command schema or algorithm");
        return SFC_ERR_SCHEMA;
    }

    trim_inplace(cmd_line);
    if (!allowlist_command(cmd_line))
    {
        set_err(error_buf, error_buf_len, "command verb not on allowlist");
        return SFC_ERR_COMMAND_ALLOWLIST;
    }

    int64_t ts_ms = 0;
    if (!parse_rfc3339_utc_ms(ts_str, &ts_ms))
    {
        set_err(error_buf, error_buf_len, "timestampUtc parse failed");
        return SFC_ERR_PARSE;
    }

    char prefix[64];
    const int pn = std::snprintf(
        prefix,
        sizeof(prefix),
        "CMDv1|%lld|%lld|",
        static_cast<long long>(seq),
        static_cast<long long>(ts_ms));
    if (pn <= 0 || static_cast<size_t>(pn) >= sizeof(prefix))
    {
        set_err(error_buf, error_buf_len, "canonical prefix overflow");
        return SFC_ERR_INTERNAL;
    }

    std::vector<unsigned char> canonical;
    canonical.reserve(static_cast<size_t>(pn) + cmd_line.size());
    canonical.insert(canonical.end(), prefix, prefix + pn);
    canonical.insert(canonical.end(), cmd_line.begin(), cmd_line.end());

    std::vector<unsigned char> mac_bytes;
    if (!base64_decode(mac_b64, mac_bytes) || mac_bytes.size() != 32)
    {
        set_err(error_buf, error_buf_len, "mac is not valid Base64 or wrong length");
        return SFC_ERR_PARSE;
    }

    unsigned char computed[32];
    if (!hmac_sha256(hmac_key, hmac_key_len, canonical.data(), canonical.size(), computed))
    {
        set_err(error_buf, error_buf_len, "HMAC computation failed");
        return SFC_ERR_INTERNAL;
    }

    if (CRYPTO_memcmp(computed, mac_bytes.data(), 32) != 0)
    {
        set_err(error_buf, error_buf_len, "HMAC mismatch");
        return SFC_ERR_HMAC;
    }

    const int64_t skew = ts_ms - clock_unix_ms;
    if (skew < -max_skew_ms || skew > max_skew_ms)
    {
        set_err(error_buf, error_buf_len, "timestamp outside allowed skew");
        return SFC_ERR_TIMESTAMP;
    }

    if (replay_store)
    {
        SfcReplayStoreImpl* rs = as_impl(replay_store);
        std::lock_guard<std::mutex> lock(rs->mu);
        if (seq <= rs->cmd_last_seq)
        {
            set_err(error_buf, error_buf_len, "command replay or non-monotonic sequence");
            return SFC_ERR_REPLAY;
        }
        rs->cmd_last_seq = seq;
    }

    return SFC_OK;
}

SfcResult sfc_verify_secure_boot(
    const char* manifest_json_utf8,
    const uint8_t* firmware,
    size_t firmware_len,
    const char* rsa_pubkey_pem_utf8,
    char* error_buf,
    size_t error_buf_len)
{
    if (!manifest_json_utf8 || !firmware || !rsa_pubkey_pem_utf8)
    {
        set_err(error_buf, error_buf_len, "invalid arguments");
        return SFC_ERR_BOOT_PARSE;
    }

    nlohmann::json j;
    try
    {
        j = nlohmann::json::parse(manifest_json_utf8);
    }
    catch (...)
    {
        set_err(error_buf, error_buf_len, "manifest JSON parse error");
        return SFC_ERR_BOOT_PARSE;
    }

    std::string schema, version, firmware_file, sha256_hex, build_ts, sig_alg, sig_b64;
    if (!json_get_string_ci(j, "schema", schema) || !json_get_string_ci(j, "version", version)
        || !json_get_string_ci(j, "firmware_file", firmware_file) || !json_get_string_ci(j, "sha256_hash", sha256_hex)
        || !json_get_string_ci(j, "build_timestamp", build_ts)
        || !json_get_string_ci(j, "signature_algorithm", sig_alg) || !json_get_string_ci(j, "signature", sig_b64))
    {
        set_err(error_buf, error_buf_len, "manifest missing required fields");
        return SFC_ERR_BOOT_PARSE;
    }

    if (schema != kBootSchema)
    {
        set_err(error_buf, error_buf_len, "unknown secure-boot manifest schema");
        return SFC_ERR_BOOT_SCHEMA;
    }

    if (sig_alg != kRsaPkcs1Sha256)
    {
        set_err(error_buf, error_buf_len, "unsupported signature algorithm");
        return SFC_ERR_BOOT_SCHEMA;
    }

    std::vector<unsigned char> expected_digest;
    if (!hex_to_bytes(sha256_hex, expected_digest))
    {
        set_err(error_buf, error_buf_len, "sha256_hash is not 32 bytes of hex");
        return SFC_ERR_BOOT_PARSE;
    }

    unsigned char actual_digest[SHA256_DIGEST_LENGTH];
    SHA256(firmware, firmware_len, actual_digest);
    if (CRYPTO_memcmp(actual_digest, expected_digest.data(), SHA256_DIGEST_LENGTH) != 0)
    {
        set_err(error_buf, error_buf_len, "SHA-256 digest mismatch");
        return SFC_ERR_BOOT_DIGEST;
    }

    const std::string canonical = version + "|" + firmware_file + "|" + sha256_hex + "|" + build_ts;
    std::vector<unsigned char> signature;
    if (!base64_decode(sig_b64, signature) || signature.empty())
    {
        set_err(error_buf, error_buf_len, "signature decode failed");
        return SFC_ERR_BOOT_PARSE;
    }

    BIO* bio = BIO_new_mem_buf(rsa_pubkey_pem_utf8, -1);
    if (!bio)
    {
        set_err(error_buf, error_buf_len, "out of memory (BIO)");
        return SFC_ERR_INTERNAL;
    }

    EVP_PKEY* pkey = PEM_read_bio_PUBKEY(bio, nullptr, nullptr, nullptr);
    BIO_free(bio);
    if (!pkey)
    {
        set_err(error_buf, error_buf_len, "could not parse RSA public key PEM");
        return SFC_ERR_BOOT_SIGNATURE;
    }

    EVP_MD_CTX* ctx = EVP_MD_CTX_new();
    if (!ctx)
    {
        EVP_PKEY_free(pkey);
        set_err(error_buf, error_buf_len, "out of memory (EVP_MD_CTX)");
        return SFC_ERR_INTERNAL;
    }

    const unsigned char* msg = reinterpret_cast<const unsigned char*>(canonical.data());
    const size_t msg_len = canonical.size();

    int ok = EVP_DigestVerifyInit(ctx, nullptr, EVP_sha256(), nullptr, pkey)
        && EVP_DigestVerifyUpdate(ctx, msg, msg_len)
        && EVP_DigestVerifyFinal(ctx, signature.data(), signature.size());

    EVP_MD_CTX_free(ctx);
    EVP_PKEY_free(pkey);

    if (!ok)
    {
        set_err(error_buf, error_buf_len, "RSA signature verification failed");
        return SFC_ERR_BOOT_SIGNATURE;
    }

    return SFC_OK;
}

} // extern "C"
