# AeroSecureBench.SecureFirmwareCore

**C++17** shared library that models **embedded-style security checks** using clean **object-oriented** types. It **does not** control real hardware, MMIO, or a real bootloader ROM; it is a **simulation** you can link from tests, desktop demos, or teaching harnesses.

## Classes (overview)

| Class | Role |
|--------|------|
| **`CryptoService`** | Primitives plus **`GenerateTelemetryAuthTag` / `ValidateTelemetryAuthTag`** and command equivalents; optional **dev HMAC key** in memory (load via `dev_hmac_key_config.hpp`, not from source). |
| **`SecureTelemetryPacket`** | Educational **JSON** telemetry record + **HMAC-SHA256** `auth_tag` (stable key order for signing). |
| **`SecureCommandPacket`** | Educational **JSON** command (`command_name`, timestamps, `operator_id`, `auth_tag`); HMAC domain **`CMDMACv1|`**. |
| **`ReplayProtectionService`** | Strict monotonic **sequence** for telemetry per `deviceId`, and for commands (portfolio policy). |
| **`SecureTelemetryValidator`** | Parse JSON telemetry, range checks, clock skew, optional replay, HMAC verify → `TelemetryVerdict`. |
| **`SecureCommandValidator`** | **`validate_packet_json`**: allowlist, HMAC, stale/future time, optional replay. |
| **`SecureBootVerifier`** | SHA-256 of `firmware.bin` + RSA over `version\|firmware_file\|sha256_hash\|build_timestamp` (`verify` / `verify_bundle`). |

Beginner-oriented **comments** in headers explain: **packet authentication**, **replay vs sequence**, **allowlisting**, and **why secure boot measures before execute**.

Telemetry and **commands** here use **flat JSON** teaching models with HMAC `auth_tag`. The C ABI library **`SecureFirmwareCore`** still implements **`AUTHv1` / `CMDv1`** envelopes aligned with **Core** TCP/UDP.

## Build (CMake)

**Dependencies:** **CMake 3.15+**, **OpenSSL** (libcrypto + headers), **C++17** compiler. First configure downloads **nlohmann/json** via **FetchContent** (needs network once).

### Standalone (this folder)

```bash
cd src/AeroSecureBench.SecureFirmwareCore
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build -j
```

Artifact (no `lib` prefix on Unix, same style as other native libs in this repo):

- `build/AeroSecureBench.SecureFirmwareCore.dylib` (macOS)  
- `build/AeroSecureBench.SecureFirmwareCore.so` (Linux)  
- `build/AeroSecureBench.SecureFirmwareCore.dll` (Windows, with export defs if you add them)

### Repository superbuild (from repo root)

```bash
cmake -S . -B build/cmake-unix -DCMAKE_BUILD_TYPE=Release
cmake --build build/cmake-unix --target aerosecure_firmware_cxx -j
```

(Targets are listed in the root `CMakeLists.txt`.)

### Tests (CTest)

From the same build directory:

```bash
ctest --test-dir build/cmake-unix/AeroSecureBench.SecureFirmwareCore \
  -R 'aerosecure_(telemetry|crypto_hmac|replay|command_validator|secure_boot|security_benchmark)' --output-on-failure
```

### Security micro-benchmark (`aerosecure_security_benchmark`)

After `cmake --build … --target aerosecure_security_benchmark`, run the executable to print mean times for
telemetry/command validation, secure-boot verify, and HMAC. **SEC-PERF-001 spirit:** a **stderr WARNING**
(and exit code **2** if **`AERO_ENFORCE_SEC_PERF=1`**) when mean **telemetry** validation exceeds **5 ms**.
Rationale: [docs/SECURITY_REALTIME_AND_BENCH.md](../../docs/SECURITY_REALTIME_AND_BENCH.md).

### Development HMAC key (not in source)

- **Environment:** set **`AEROTESTBENCH_DEV_HMAC_KEY_HEX`** to an even-length hex string (≥32 hex chars = 16 bytes).
- **File:** copy **`config/dev-hmac-key.hex.example`** to **`config/dev-hmac-key.hex`** (gitignored) or any path; load with **`load_dev_hmac_key_from_hex_file_line`**.

Then construct **`CryptoService(std::move(key_bytes))`** or call **`set_dev_hmac_key`**.

## Use from C++

```cpp
#include <aerosecure/secure_telemetry_validator.hpp>
#include <aerosecure/replay_protection_service.hpp>

aerosecure::ReplayProtectionService replay;
aerosecure::SecureTelemetryValidator tv(&replay);
// UTF-8 JSON from `SecureTelemetryPacket::to_json()` + HMAC key (≥16 bytes demo policy) …
auto r = tv.validate_packet_json(
    telemetryJsonUtf8,
    hmacKey,
    verifierClockUnixMs,
    maxStaleMs,
    maxFutureSkewMs);
// r.kind == Accept / Reject; r.reason when rejected
```

```cpp
#include <aerosecure/crypto_service.hpp>
#include <aerosecure/secure_telemetry_packet.hpp>

std::vector<uint8_t> key = /* from env/file loader; never hardcode production secrets */;
aerosecure::CryptoService crypto(std::move(key));
aerosecure::SecureTelemetryPacket p;
// … fill p …
crypto.GenerateTelemetryAuthTag(p);
const bool ok = crypto.ValidateTelemetryAuthTag(p);
```

Include paths: **`include/`** plus link **`AeroSecureBench.SecureFirmwareCore`** and **OpenSSL::Crypto**.

## Related

- C ABI sibling (ctypes / older interop): **`src/SecureFirmwareCore/`**  
- Requirements narrative: **`docs/SECURITY_REQUIREMENTS.md`** (AeroSecureBench profile)
