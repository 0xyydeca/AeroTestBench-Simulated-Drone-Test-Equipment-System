#include <aerosecure/replay_protection_service.hpp>

namespace aerosecure {

bool ReplayProtectionService::try_accept_telemetry(const std::string& device_id, const int64_t sequence)
{
    std::lock_guard<std::mutex> lock(mutex_);
    const auto it = telemetry_last_by_device_.find(device_id);
    if (it != telemetry_last_by_device_.end())
    {
        if (sequence <= it->second)
            return false;
    }
    telemetry_last_by_device_[device_id] = sequence;
    return true;
}

bool ReplayProtectionService::try_accept_command(const int64_t sequence)
{
    std::lock_guard<std::mutex> lock(mutex_);
    if (sequence <= command_last_)
        return false;
    command_last_ = sequence;
    return true;
}

void ReplayProtectionService::reset()
{
    std::lock_guard<std::mutex> lock(mutex_);
    telemetry_last_by_device_.clear();
    command_last_ = 0;
}

} // namespace aerosecure
