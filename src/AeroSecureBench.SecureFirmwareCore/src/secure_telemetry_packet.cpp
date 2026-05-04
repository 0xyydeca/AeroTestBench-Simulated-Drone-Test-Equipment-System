#include <aerosecure/secure_telemetry_packet.hpp>

#include <nlohmann/json.hpp>

namespace aerosecure {

static constexpr const char* kMacPrefix = "TELMACv1|";

static nlohmann::json to_ordered_signing_json(const SecureTelemetryPacket& p)
{
    nlohmann::json j;
    // Alphabetical keys → stable UTF-8 for HMAC across runs and platforms.
    j["altitude_m"] = p.altitude_m;
    j["battery_percent"] = p.battery_percent;
    j["device_id"] = p.device_id;
    j["fault_code"] = p.fault_code;
    j["motor_rpm"] = p.motor_rpm;
    j["sequence_number"] = p.sequence_number;
    j["speed_mps"] = p.speed_mps;
    j["temperature_c"] = p.temperature_c;
    j["timestamp_unix_ms"] = p.timestamp_unix_ms;
    return j;
}

std::string SecureTelemetryPacket::signing_bytes_utf8() const
{
    return to_ordered_signing_json(*this).dump();
}

std::string SecureTelemetryPacket::to_json() const
{
    nlohmann::json j = to_ordered_signing_json(*this);
    j["auth_tag"] = auth_tag;
    return j.dump();
}

bool SecureTelemetryPacket::try_from_json(const std::string& json_utf8, SecureTelemetryPacket& out, std::string* err)
{
    nlohmann::json j;
    try
    {
        j = nlohmann::json::parse(json_utf8);
    }
    catch (const std::exception& ex)
    {
        if (err)
            *err = std::string("JSON parse error: ") + ex.what();
        return false;
    }
    catch (...)
    {
        if (err)
            *err = "JSON parse error";
        return false;
    }

    try
    {
        SecureTelemetryPacket p;
        p.device_id = j.at("device_id").get<std::string>();
        p.timestamp_unix_ms = j.at("timestamp_unix_ms").get<int64_t>();
        p.sequence_number = j.at("sequence_number").get<int64_t>();
        p.battery_percent = j.at("battery_percent").get<double>();
        p.temperature_c = j.at("temperature_c").get<double>();
        p.altitude_m = j.at("altitude_m").get<double>();
        p.speed_mps = j.at("speed_mps").get<double>();
        p.motor_rpm = j.at("motor_rpm").get<double>();
        p.fault_code = j.at("fault_code").get<std::string>();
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

void SecureTelemetryPacket::compute_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key)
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

bool SecureTelemetryPacket::verify_auth_tag(const CryptoService& crypto, const std::vector<uint8_t>& hmac_key) const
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
