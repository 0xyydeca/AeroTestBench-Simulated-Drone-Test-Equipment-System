#pragma once

#include <cstdint>
#include <mutex>
#include <string>
#include <unordered_map>

namespace aerosecure {

/**
 * ReplayProtectionService — **telemetry** replay guard using a per-device **high water mark**.
 *
 * **What is a replay attack? (simple)**  
 * Someone records a **valid** message from your drone (or copies it off the wire) and sends it **again**
 * later. If the receiver treated it like a fresh update, old data could confuse displays, or a dangerous
 * command could be triggered again. Replay protection means: we refuse to process a duplicate of a
 * message we already accepted.
 *
 * **How this class helps (simulation):** each telemetry packet carries a **sequence number** that should
 * **go up** over time for that sender. We remember the **largest** sequence we have accepted per
 * **`device_id`**. If a new packet’s number is not **strictly greater**, we treat it as a **replay** (or
 * out-of-order) and reject it. This does **not** replace cryptography (HMAC proves integrity); it only
 * adds a **logical ordering** check on top.
 *
 * **Rules (telemetry, `try_accept_telemetry`):**
 * 1. If the sequence number is **greater** than the last one we stored for this device → **accept** and
 *    update the stored high-water mark.
 * 2. If the sequence is **the same or lower** → **reject** (replay or stale ordering).
 * 3. Each **`device_id`** has its **own** high-water mark (separate maps entry).
 * 4. **`reset()`** clears all telemetry history (and the command counter); use in **tests** or when
 *    simulating a fresh bench session.
 *
 * **Commands:** `try_accept_command` uses one global monotonic counter (TCP-style portfolio rule), not
 * per device id.
 */
class ReplayProtectionService {
public:
    ReplayProtectionService() = default;

    /**
     * Try to accept a telemetry sequence for `device_id`.
     * @return true if accepted (sequence advanced), false if replay / non-increasing.
     */
    [[nodiscard]] bool try_accept_telemetry(const std::string& device_id, int64_t sequence);

    /** @return false if seq <= last accepted command sequence (matches portfolio C# semantics). */
    [[nodiscard]] bool try_accept_command(int64_t sequence);

    /** Clear telemetry per-device state and command counter (testing / simulated session reset). */
    void reset();

private:
    std::mutex mutex_;
    std::unordered_map<std::string, int64_t> telemetry_last_by_device_;
    int64_t command_last_{0};
};

} // namespace aerosecure
