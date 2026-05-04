#pragma once

#include <cstdint>
#include <string>

#include <nlohmann/json.hpp>

namespace aerosecure::detail {

/** Guid "N" form: 32 lowercase hex (matches C# Guid.ToString("N")). */
std::string guid_to_n(const std::string& wireGuid);

/** RFC3339 / ISO8601 subset for envelope timestamps → Unix ms (UTC). */
bool parse_rfc3339_utc_ms(const std::string& s, int64_t* out_ms);

bool json_get_string_ci(const nlohmann::json& j, const char* key, std::string& out);
bool json_get_int64_ci(const nlohmann::json& j, const char* key, int64_t& out);

} // namespace aerosecure::detail
