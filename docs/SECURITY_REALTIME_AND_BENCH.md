# Security checks and real-time performance

## Why real-time matters for embedded security

On a drone or bench controller, **telemetry and commands arrive continuously**. Every frame may need
**authentication** (HMAC), **freshness** checks, **replay** guards, and sometimes **parsing** before the
application uses the data. If those steps are **too slow**, you get **jitter**, **missed deadlines**,
or **dropped packets** — which can be as bad as a wrong decision because the system is **blind** for a
window of time. Security is not “free”: crypto and JSON cost **CPU cycles** that compete with control
loops, logging, and networking.

Good practice is to **budget** the hot path (mean and tail latency), **measure** on representative
hardware, and keep expensive work (for example **RSA secure-boot verify**) **off** the per-packet path
unless you truly need it there. This repository states **SEC-PERF-001**: mean **telemetry authentication**
verify should stay **under 5 ms** on a reference developer machine for the normative C# benchmark; the
native **`aerosecure_security_benchmark`** tool applies the **same 5 ms ceiling** to the **educational C++
JSON telemetry validator** so you can compare orders of magnitude and discuss **trade-offs** in interviews.

## Native benchmark tool

Build the CMake target **`aerosecure_security_benchmark`** (see `src/AeroSecureBench.SecureFirmwareCore/README.md`),
then run:

```bash
./build/cmake-unix/AeroSecureBench.SecureFirmwareCore/aerosecure_security_benchmark
```

It prints mean times for:

- Telemetry validation (`SecureTelemetryValidator`)
- Command validation (`SecureCommandValidator`)
- Secure boot verify (`SecureBootVerifier`, when `firmware/` is present)
- Raw HMAC-SHA256 generation and verification on a representative payload

If mean telemetry validation exceeds **5 ms**, the tool prints a **WARNING** to stderr. Set
**`AERO_ENFORCE_SEC_PERF=1`** to make the process exit with code **2** (for strict CI on fast hosts).
The default **`ctest`** invocation sets **`AERO_ENFORCE_SEC_PERF=0`** so slower shared runners still pass
while still **printing** the warning when over budget.

See also **§13** in `REQUIREMENTS.md`, **§6** in `TEST_PLAN.md`, and **`SecurityPerformanceBenchmarkTests`**
(xUnit) for the C# side.
