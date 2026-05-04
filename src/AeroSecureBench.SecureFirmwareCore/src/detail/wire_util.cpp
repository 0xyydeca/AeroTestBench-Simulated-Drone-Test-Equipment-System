#include <aerosecure/detail/wire_util.hpp>

#include <cctype>
#include <cstdio>
#include <ctime>

#if defined(_WIN32)
#include <time.h>
#define ASB_STRICMP _stricmp
#else
#include <strings.h>
#include <time.h>
#define ASB_STRICMP strcasecmp
#endif

namespace aerosecure::detail {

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

bool json_get_string_ci(const nlohmann::json& j, const char* key, std::string& out)
{
    for (auto it = j.begin(); it != j.end(); ++it)
    {
        if (ASB_STRICMP(it.key().c_str(), key) == 0)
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
        if (ASB_STRICMP(it.key().c_str(), key) == 0)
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

} // namespace aerosecure::detail
