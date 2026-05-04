# AeroTestBench.EmbeddedCore

**C++17** reference types for **embedded-style interviews**: finite state machine, fixed-size ring buffer, software watchdog, moving-average temperature filter with sustained threshold, minimal command verb parser, HAL-style interfaces, and a tiny telemetry record struct.

## Build

Built by the **repository root** `CMakeLists.txt`:

```bash
cmake -S . -B build/cmake-unix -DCMAKE_BUILD_TYPE=Release
cmake --build build/cmake-unix --target embedded_core_tests -j
./build/cmake-unix/AeroTestBench.EmbeddedCore/embedded_core_tests
```

Or **`make embedded-core-test`** from the repo root after **`make native`**.

## Namespace

Headers live under **`include/aerotb/embedded/`** (`aerotb::embedded`).

## Relationship to .NET

The **device simulator** (`AeroTestBench.DeviceSimulator`) implements the **operational** behavior (UDP/TCP, JSON, faults). This library mirrors **concepts** for native-focused discussions and is verified by **`embedded_core_tests`** only.
