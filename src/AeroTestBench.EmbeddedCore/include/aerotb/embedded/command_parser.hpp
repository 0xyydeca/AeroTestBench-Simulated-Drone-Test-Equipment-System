#pragma once

#include <cctype>
#include <optional>
#include <string>
#include <string_view>

namespace aerotb::embedded {

enum class ParsedVerb {
    Start,
    Stop,
    Takeoff,
    Land,
    Status,
};

inline std::string to_upper_token(std::string_view line)
{
    while (!line.empty() && (line.front() == ' ' || line.front() == '\t'))
        line.remove_prefix(1);
    auto sp = line.find(' ');
    auto verb = sp == std::string_view::npos ? line : line.substr(0, sp);
    std::string up(verb.begin(), verb.end());
    for (auto& c : up)
        c = static_cast<char>(std::toupper(static_cast<unsigned char>(c)));
    return up;
}

/// Minimal line parser (first token only).
inline std::optional<ParsedVerb> parse_command_verb(std::string_view line)
{
    const auto up = to_upper_token(line);
    if (up == "START")
        return ParsedVerb::Start;
    if (up == "STOP")
        return ParsedVerb::Stop;
    if (up == "TAKEOFF")
        return ParsedVerb::Takeoff;
    if (up == "LAND")
        return ParsedVerb::Land;
    if (up == "STATUS")
        return ParsedVerb::Status;
    return std::nullopt;
}

} // namespace aerotb::embedded
