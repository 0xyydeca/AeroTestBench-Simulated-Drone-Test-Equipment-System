# Linux and Unix development

This repository is primarily **.NET 8** plus optional **C++/CMake** libraries. On **Linux** (and other Unix-like systems), use the **solution filter** and scripts here so you do not try to build the **WPF** dashboard (`net8.0-windows`), which requires Windows.

---

## 1. Prerequisites

| Need | Debian / Ubuntu | Fedora / RHEL-style |
|--------|-----------------|---------------------|
| .NET 8 SDK | [Microsoft package feed](https://learn.microsoft.com/dotnet/core/install/linux) or distro `dotnet-sdk-8.0` where available | `dotnet-sdk` |
| CMake + toolchain | `cmake`, `build-essential` | `cmake`, `gcc-c++`, `make` |
| OpenSSL dev (for **SecureFirmwareCore**) | `libssl-dev` | `openssl-devel` |
| Optional | `python3` (ctypes smoke test) | same |

Sanity script (from repo root):

```bash
chmod +x scripts/*.sh
./scripts/check-env-linux.sh
```

---

## 2. Build (Makefile or shell)

From the **repository root**:

### CMake — native libraries only

Builds **`AeroTestBench.NativeDriver`**, **`SecureFirmwareCore`**, and **`AeroSecureBench.SecureFirmwareCore`** (OOP C++ security simulation) into `build/cmake-unix/` (OpenSSL required for the security libraries; first configure may download **nlohmann/json** — network required once).

```bash
make native
# or:
./scripts/build-cpp.sh
```

Equivalent manual commands:

```bash
cmake -S . -B build/cmake-unix -DCMAKE_BUILD_TYPE=Release
cmake --build build/cmake-unix -j"$(nproc)"
```

### .NET — Linux-runnable projects only

Uses **`AeroTestBench.Linux.slnf`**, which **omits** `AeroTestBench.Dashboard` (WPF).

```bash
make dotnet-build
make dotnet-test
# or:
./scripts/build-dotnet-linux.sh
./scripts/test-dotnet-linux.sh
```

### Everything native + managed

```bash
make all
```

### SecureFirmwareCore Python smoke (after `make native`)

```bash
make native-test
# or: python3 tools/test_secure_firmware_core.py
```

### EmbeddedCore C++ unit harness (after `make native`)

```bash
make embedded-core-test
# or: ./build/cmake-unix/AeroTestBench.EmbeddedCore/embedded_core_tests
```

### AeroSimBench physics demo CSV (after `make native`)

```bash
make aerosim-sim-demo
# writes /tmp/aerosimbench_demo.csv
```

### AeroSimBench flight dynamics tests (after `make native`)

```bash
make aerosim-fd-test
# or: ./build/cmake-unix/AeroSimBench.SimulationCore/aerosim_flight_dynamics_tests
```

### AeroSimBench PID / altitude-hold tests (after `make native`)

```bash
make aerosim-altitude-test
# or: ./build/cmake-unix/AeroSimBench.SimulationCore/aerosim_altitude_hold_tests
```

### AeroSimBench sensor + filter tests (after `make native`)

```bash
make aerosim-sensor-test
# or: ./build/cmake-unix/AeroSimBench.SimulationCore/aerosim_sensor_filter_tests
```

### AeroSimBench Monte Carlo (after `make native`)

```bash
cmake --build build/cmake-unix -j --target aerosim_parametric_run
python3 analysis/run_monte_carlo.py --runs 50
python3 analysis/analyze_monte_carlo.py --no-plots
# Optional PNG plots (venv recommended on PEP 668 systems):
#   python3 -m venv .venv && source .venv/bin/activate && pip install -r analysis/requirements-monte-carlo.txt
#   python3 analysis/analyze_monte_carlo.py
```

### AeroSimBench trade studies (after `make native`)

```bash
cmake --build build/cmake-unix -j --target aerosim_parametric_run
python3 analysis/run_trade_study.py --study wind_vs_position --points 16
# Plan / metrics / limitations: docs/TRADE_STUDY_PLAN.md
```

PID / altitude hold (plain language): [docs/SIMULATION_DESIGN.md](SIMULATION_DESIGN.md)

---

## 3. Run the simulated stack (three terminals)

Order: **device → test station → API**. All commands assume the **repository root** as current directory (the helper scripts `cd` there for you).

**Terminal A — device**

```bash
./scripts/run-device.sh
# or: dotnet run --project src/AeroTestBench.DeviceSimulator/AeroTestBench.DeviceSimulator.csproj
```

**Terminal B — test station**

```bash
./scripts/run-station.sh
```

**Terminal C — API**

```bash
./scripts/run-api.sh
```

Defaults match the main **README** (`UDP` → `127.0.0.1:5005`, device **TCP** `6000`, API **http://localhost:5080`). Use **`--help`** or project `Program.cs` / README for flags (**HMAC** keys, **`--no-native`**, plain telemetry escape hatches, etc.).

**Secure boot simulator** (from repo root so `./firmware` resolves):

```bash
./scripts/run-secure-boot-simulator.sh
```

---

## 4. Optional: native driver next to the simulator

If you built **`AeroTestBench.NativeDriver`**, copy the shared library next to the published simulator binary (same folder as `AeroTestBench.DeviceSimulator.dll` after `dotnet publish`), or run from **Development** output under `bin/`. Exact output name may be `AeroTestBench.NativeDriver.so` or `libAeroTestBench.NativeDriver.so` depending on CMake — see **`src/AeroTestBench.NativeDriver/README.md`** and **`NativeDriverInterop.cs`** if you rename artifacts.

Use **`--no-native`** on the device if you skip the C++ build.

---

## 5. Dashboard (Windows only)

The **WPF** project is not in **`AeroTestBench.Linux.slnf`**. On Windows you can still use **`AeroTestBench.sln`** and run **`AeroTestBench.Dashboard`**.

---

## 6. Clean

```bash
make clean
```

Removes **`build/cmake-unix/`** and runs **`dotnet clean`** on the Linux filter.
