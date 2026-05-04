#include <aerosecure/replay_protection_service.hpp>

#include <cstdlib>
#include <iostream>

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

} // namespace

int main()
{
    constexpr const char* dev = "drone-alpha";

    aerosecure::ReplayProtectionService r;

    // Sequence 1 accepted (first for this device).
    check(r.try_accept_telemetry(dev, 1), "sequence 1 should be accepted");

    // Sequence 2 accepted (strictly greater than 1).
    check(r.try_accept_telemetry(dev, 2), "sequence 2 should be accepted");

    // Sequence 1 rejected after sequence 2 (replay / stale).
    check(!r.try_accept_telemetry(dev, 1), "sequence 1 should be rejected after 2");

    // Same sequence number repeated is rejected.
    check(!r.try_accept_telemetry(dev, 2), "duplicate sequence 2 should be rejected");

    // Different device IDs have separate sequence tracking.
    check(r.try_accept_telemetry("drone-beta", 1), "device beta seq 1 should be accepted");
    check(r.try_accept_telemetry("drone-beta", 2), "device beta seq 2 should be accepted");
    check(!r.try_accept_telemetry("drone-alpha", 2), "alpha still at high water 2; duplicate 2 rejected");
    check(r.try_accept_telemetry("drone-alpha", 3), "alpha seq 3 should advance");

    // reset() clears history — sequence 1 accepted again for alpha.
    r.reset();
    check(r.try_accept_telemetry(dev, 1), "after reset, sequence 1 should be accepted again");

    std::cout << "OK: replay_protection_service_tests\n";
    return 0;
}
