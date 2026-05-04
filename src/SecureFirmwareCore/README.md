# SecureFirmwareCore

**CMake** shared library that implements **embedded-style security checks** in **C++17** so the same rules can live outside the .NET stack (tooling, future native device code, or cross-language tests).

## What it does

| Concern | Behavior |
|--------|----------|
| **Secure packet parsing** | Strict JSON envelope parsing for UDP telemetry (`aerobench.auth.v1`) and TCP commands (`aerobench.cmd.v1`) via **nlohmann/json**; inner telemetry must contain `sequence` and `deviceId` aligned with the envelope. |
| **HMAC validation** | **HMAC-SHA256** over the same canonical UTF-8 strings as **`AuthenticatedTelemetryWire`** (`AUTHv1|…`) and **`SecureCommandWire`** (`CMDv1|…`). |
| **Command validation** | Same **verb allowlist** as **`SecureCommandAllowlist`** (case-insensitive first token). |
| **Replay protection** | Optional **`SfcReplayStore`**: per-`deviceId` **strictly increasing** telemetry `sequence` (matches bench policy); TCP commands use **strictly increasing** `sequence` with initial high-water **0** (matches **`SecureCommandWire.TryVerifyAndUnwrap`**). |
| **Secure boot verification** | **SHA-256** image digest + **RSA PKCS#1 v1.5 + SHA-256** over **`{version}\|{firmware_file}\|{sha256_hash}\|{build_timestamp}`** (schema **`aerobench.secureboot.edu.v1`**). |

Public API: **`include/secure_firmware_core.h`** (stable **C** symbols for **ctypes** / **P/Invoke**).

## Build

**Dependencies:** **CMake 3.15+**, **C++17**, **OpenSSL 1.1.1+** (3.x tested) with development headers, network once for **FetchContent** (pulls **nlohmann/json**).

```bash
cd src/SecureFirmwareCore
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build
```

Artifacts (no `lib` prefix on Unix, same style as `AeroTestBench.NativeDriver`):

- macOS: `build/SecureFirmwareCore.dylib`
- Linux: `build/SecureFirmwareCore.so`
- Windows: `build/SecureFirmwareCore.dll`

## Smoke test (Python)

From the **repository root** (after building the library):

```bash
python3 tools/test_secure_firmware_core.py
```

The script locates `SecureFirmwareCore` under `src/SecureFirmwareCore/build/` and exercises secure boot plus HMAC/replay paths using vectors aligned with the C# wire formats.
