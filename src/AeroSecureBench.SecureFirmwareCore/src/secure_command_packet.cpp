#include <aerosecure/secure_command_packet.hpp>

#include <nlohmann/json.hpp>

namespace aerosecure {

static constexpr const char* kMacPrefix = "CMDMACv1|";

static nlohmann::json to_ordered_signing_json(const SecureCommandPacket& p)
{
    nlohmann::json j;
    j["command_name"] = p.command_name;
    j["operator_id"] = p.operator_id;
    j["sequence_number"] = p.sequence_number;
    j["timestamp_unix_ms"] = p.timestamp_unix_ms;
    return j;
}

std::string SecureCommandPacket::signing_bytes_utf8() const
{
    return to_ordered_signing_json(*this).dump();
}

std::string SecureCommandPacket::to_json() const
{
    nlohmann::json j = to_ordered_signing_json(*this);
    j["auth_tag"] = auth_tag;
    return j.dump();
}

bool SecureCommandPacket::try_from_json(const std::string& json_utf8, SecureCommandPacket& out, std::string* err)
{
    nlohmann::json j;
    try
    {
        j = nlohmann::json::parse(json_utf8);
    }
    catch (const std::exception& ex)
    {
        if (err)
            *err = std::string("malformed JSON: ") + ex.what();
        return false;
    }
    catch (...)
    {
        if (err)
            *err = "malformed JSON";
        return false;
    }

    try
    {
        SecureCommandPacket p;
        p.command_name = j.at("command_name").get<std::string>();
        p.timestamp_unix_ms = j.at("timestamp_unix_ms").get<int64_t>();
        p.sequence_number = j.at("sequence_number").get<int64_t>();
        p.operator_id = j.at("operator_id").get<std::string>();
        if (j.contains("auth_tag") && j["auth_tag"].is_string())
            p.auth_tag = j["auth_tag"].get<std::string>();
        out = std::move(p);
        return true;
    }
    catch (const std::exception& ex)
    {
        if (err)
            *err = std::string("missing or invalid field: ") + ex.what();
        return false;
    }
}

void SecureCommandPacket::compute_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key)
{
    const std::string body = signing_bytes_utf8();
    const std::string mac_input = std::string(kMacPrefix) + body;
    unsigned char mac[32];
    if (!crypto.hmac_sha256(
            hmac_key.data(),
            hmac_key.size(),
            reinterpret_cast<const unsigned char*>(mac_input.data()),
            mac_input.size(),
            mac))
    {
        auth_tag.clear();
        return;
    }
    if (!crypto.base64_encode(mac, sizeof(mac), auth_tag))
        auth_tag.clear();
}

bool SecureCommandPacket::verify_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key) const
{
    if (auth_tag.empty())
        return false;
    const std::string body = signing_bytes_utf8();
    const std::string mac_input = std::string(kMacPrefix) + body;
    unsigned char mac[32];
    if (!crypto.hmac_sha256(
            hmac_key.data(),
            hmac_key.size(),
            reinterpret_cast<const unsigned char*>(mac_input.data()),
            mac_input.size(),
            mac))
        return false;

    std::vector<unsigned char> decoded;
    if (!crypto.base64_decode(auth_tag, decoded) || decoded.size() != 32)
        return false;

    return crypto.mac_equal_32(mac, decoded.data());
}

} // namespace aerosecure
