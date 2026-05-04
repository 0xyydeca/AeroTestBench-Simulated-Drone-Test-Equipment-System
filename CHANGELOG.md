# Changelog

All notable changes to **AeroTestBench** are documented in this file.

The format is inspired by [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versioning follows the plan in [docs/SCM_PLAN.md](docs/SCM_PLAN.md).

## [Unreleased]

### Added

- **Real drone integration SRS** — [docs/REAL_DRONE_INTEGRATION_REQUIREMENTS.md](docs/REAL_DRONE_INTEGRATION_REQUIREMENTS.md): **REAL-001** … **REAL-DOC-001** requirements for KY UFO–class **observation-only** workflows (recorded video, optional live probe, metrics, `RealDroneTelemetry` definition, validation, CSV, safety, beginner docs).
- **`AeroTestBench.RealDrone`** — optional **real-drone observation** library: **recorded** video via FFmpeg frame extract, **image-sequence** ingestion, **stream quality** analysis (inter-frame gaps / dropout heuristics), **synthetic `TelemetryFrame`** mapping (rolling FPS in `Speed` field per docs), **live URL metadata** via `ffprobe`, and **sim vs real** timestamp alignment helper. **No** flight control / firmware reverse-engineering. See [docs/REAL_DRONE_MODULE.md](docs/REAL_DRONE_MODULE.md).
- **Technical briefing** — [docs/TECHNICAL_BRIEFING.md](docs/TECHNICAL_BRIEFING.md): interview-oriented summary of objectives, architecture, AeroSimBench model/control/sensors, Monte Carlo & trade workflows, example qualitative results, limitations, and **30s / ~2min** spoken pitches; linked from [README.md](README.md).
- **Trade studies** — **`analysis/run_trade_study.py`**: 1-D sweeps (mass vs endurance time with SOC early stop, wind vs horizontal drift, battery vs mission altitude gate, drag vs energy proxy, **kp** vs average altitude error); CSV + matplotlib per study under **`data/trade_studies/`**; plan in [docs/TRADE_STUDY_PLAN.md](docs/TRADE_STUDY_PLAN.md). `SimulationRunner::run` supports optional **early SOC stop** for endurance.
- **Monte Carlo batch** — CMake target **`aerosim_parametric_run`** (JSON metrics per trial); **`analysis/run_monte_carlo.py`** samples mass, wind, drag, battery energy, sensor noise scale, PID gains and writes **`data/monte_carlo/monte_carlo_results.csv`**; **`analysis/analyze_monte_carlo.py`** + **`analysis/requirements-monte-carlo.txt`** for summaries and matplotlib plots. See [docs/SIMULATION_DESIGN.md](docs/SIMULATION_DESIGN.md) and [src/AeroSimBench.SimulationCore/README.md](src/AeroSimBench.SimulationCore/README.md).
- **AeroSimBench.SimulationCore (C++17 / CMake)** — `src/AeroSimBench.SimulationCore/`: civilian **point-mass** toy model (`VehicleState`, `FlightDynamicsModel`, `EnvironmentModel`, `MotorModel`, **`SensorModel`** altimeter / GPS / IMU / temperature + Gaussian noise, **`MovingAverageFilter`** + **`LowPassFilter`**, **`PidController`** with **setpoint + `update`**, **`AltitudeHoldController`** → thrust, `SimulationRunner`, `CsvResultWriter`); demos/tests **`aerosimbench_sim_demo`**, **`aerosim_flight_dynamics_tests`**, **`aerosim_altitude_hold_tests`**, **`aerosim_sensor_filter_tests`**; **`make aerosim-sim-demo`**, **`make aerosim-altitude-test`**, **`make aerosim-sensor-test`**. PID / sensors / filters: [docs/SIMULATION_DESIGN.md](docs/SIMULATION_DESIGN.md). See [src/AeroSimBench.SimulationCore/README.md](src/AeroSimBench.SimulationCore/README.md).
- **AeroSimBench modeling SRS (documentation)** — [docs/MODELING_REQUIREMENTS.md](docs/MODELING_REQUIREMENTS.md): engineering requirements **SIM-001…SIM-003**, **PHYS-001**, **CTRL-001**, **SENSOR-001**, **MC-001**, **TRADE-001**, **ANALYSIS-001**, **VALIDATION-001**, **REPORT-001** for a planned **civilian** physics-based simulation, PID altitude control, Monte Carlo / trade studies, CSV export, Python plots, validation tests, and briefing/UML expectations; linked from [README.md](README.md).
- **Embedded / real-time profile** — **FSM** (`DeviceFlightState` / `DeviceFlightStateMachine`), **20 ms–60 s** control period, **HAL split** (`IAccelerometerDriver`, `IGyroscopeDriver`, `IGpsDriver`, `IBatteryDriver` + `SimulatedHalState`), **100-frame** `TelemetryRingBuffer`, **software watchdog** (>100 ms without a completed tick → `SAFE_MODE` when armed/flying), **moving-average + sustained thermal** policy; commands **`TAKEOFF`** / **`LAND`**; C++ **`AeroTestBench.EmbeddedCore`** (`embedded_core_tests`). Docs: [docs/SDD_EMBEDDED_PROFILE.md](docs/SDD_EMBEDDED_PROFILE.md), [docs/CODE_REVIEW_CHECKLIST.md](docs/CODE_REVIEW_CHECKLIST.md), [docs/UML.md](docs/UML.md) §5–6; matrix **EMB-***.
- **Python security harness** — **`tools/security_test_harness.py`**: ctypes-driven **PASS/FAIL** matrix against **`SecureFirmwareCore`** (telemetry `aerobench.auth.v1`, commands `aerobench.cmd.v1`, secure boot); **`make security-harness`** after **`make native`**.
- **Native security micro-benchmark** — CMake target **`aerosecure_security_benchmark`**: mean times for **`SecureTelemetryValidator`**, **`SecureCommandValidator`**, **`SecureBootVerifier`**, and HMAC gen/val; **5 ms** telemetry mean **WARNING** (and optional exit via **`AERO_ENFORCE_SEC_PERF=1`**); **`ctest`** integration with enforce off by default. Doc: [docs/SECURITY_REALTIME_AND_BENCH.md](docs/SECURITY_REALTIME_AND_BENCH.md); **`make aerosecure-bench`**.
- **AeroSecureBench.SecureFirmwareCore (C++17 / CMake)** — OOP library under **`src/AeroSecureBench.SecureFirmwareCore/`**: **`CryptoService`**, **`SecureTelemetryPacket`**, **`SecureCommandPacket`**, **`ReplayProtectionService`**, **`SecureTelemetryValidator`**, **`SecureCommandValidator`**, **`SecureBootVerifier`** (simulated security only; wire formats aligned with Core). Root **`CMakeLists.txt`** builds it with the other native targets; beginner comments in headers; [README](src/AeroSecureBench.SecureFirmwareCore/README.md).
- **AeroSecureBench security SRS** — [docs/SECURITY_REQUIREMENTS.md](docs/SECURITY_REQUIREMENTS.md): portfolio **embedded / A&D–oriented** security requirements (**SEC-001** … **SEC-TEST-001**) mapping HMAC telemetry, fields, rejections, replay, TCP policy, simulated secure boot, **SEC-PERF-001**, and **SEC-TEST-001** automated suite; engineering mapping table.
- **Security validation suite** — **`SecurityTestSuiteTests`**: valid signed telemetry accepted; tampered MAC rejected; replayed sequence rejected (`TestEquipmentController` policy); stale signed command rejected; **unknown verb** with valid HMAC rejected; corrupted firmware rejected; valid **`firmware/`** bundle accepted. Documented in [docs/TEST_PLAN.md](docs/TEST_PLAN.md) §7 and [docs/TRACEABILITY_MATRIX.md](docs/TRACEABILITY_MATRIX.md) (**SEC-V-SUITE**).
- **Security performance benchmark + SEC-PERF-001** — **`SecurityPerformanceBenchmarkTests`** prints mean **telemetry** / **signed command** / **secure-boot** verify latency; SRS **SEC-PERF-001** caps mean **telemetry authentication** at **&lt; 5 ms** (assert optional via **`AERO_ENFORCE_SEC_PERF=0`**). Documented in [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) §13, [docs/TEST_PLAN.md](docs/TEST_PLAN.md) §6, [docs/TRACEABILITY_MATRIX.md](docs/TRACEABILITY_MATRIX.md).
- **Linux / Unix workflow** — root **`CMakeLists.txt`** (superbuild for **`NativeDriver`** + **`SecureFirmwareCore`**), **`Makefile`** (`native`, `dotnet-build`, `dotnet-test`, `all`, `clean`, `check-env`), **`AeroTestBench.Linux.slnf`** (dotnet build without WPF), **`docs/LINUX.md`**, and **`scripts/`** (`build-cpp.sh`, `build-dotnet-linux.sh`, `test-dotnet-linux.sh`, `run-device.sh`, `run-station.sh`, `run-api.sh`, `run-secure-boot-simulator.sh`, `check-env-linux.sh`); **`build/cmake-unix/`** gitignored.
- **`SecureFirmwareCore` (C++17)** — CMake shared library under **`src/SecureFirmwareCore`**: JSON envelope parsing for **`aerobench.auth.v1`** / **`aerobench.cmd.v1`**, **HMAC-SHA256** (canonical **`AUTHv1` / `CMDv1`** strings aligned with Core), **TCP verb allowlist**, optional **replay** store (per-`deviceId` telemetry sequence + monotonic command sequence), and **secure-boot** verification (**SHA-256** image + **RSA-PKCS1-SHA256** over **`aerobench.secureboot.edu.v1`** canonical string). Stable **C ABI** in **`include/secure_firmware_core.h`**; smoke test: **`python3 tools/test_secure_firmware_core.py`** after CMake build.
- **Secure boot simulator** — `firmware/` demo bundle (`firmware.bin`, **`manifest.json`** schema **`aerobench.secureboot.edu.v1`**, `trusted_pubkey.pem`); **`tools/generate_firmware_manifest.py`** regenerates hash + RSA signature; **`SecureBootVerifier`** (C# / C++ **`verify`/`verify_bundle`**) enforces **SHA-256** then **RSA PKCS#1 SHA-256** over `version|firmware_file|sha256_hash|build_timestamp`; **`AeroTestBench.SecureBootSimulator`** prints a fake bootloader trace. **`demo_rsa_private.pem`** is **demo-only** (`firmware/README.md`, **`docs/SECURE_BOOT_SIMPLE.md`**).
- **Secure TCP command channel (portfolio)** — default **HMAC-SHA256** signed JSON per line (`aerobench.cmd.v1`): **verb allowlist**, **±120s timestamp skew**, **strict monotonic sequence** per TCP session, **malformed / bad MAC / replay** mapped to `ERROR …` responses; **`--tcp-plain-commands`** on device + bench (and **`DeviceSimulator:UseSecureTcpCommands`** in API) restores legacy plaintext.
- **UDP telemetry replay rejection** — per-`deviceId` **strict monotonic `sequence`**: duplicate or older sequences are dropped before limit checks (`TryAcceptTelemetryForReplayPolicy`, `NotifyReplayRejected`, status `replayRejected=…`).
- **UDP telemetry authentication (portfolio / simulated)** — `AuthenticatedTelemetryWire` + `TelemetryUdpIngressOptions`: **HMAC-SHA256** over a canonical v1 string, per-datagram **packet id** (`Guid`), **sequence**, **timestamp**, inner JSON payload; test station **authenticated-only** default with **`--telemetry-plain`** / **`--allow-plain-telemetry`** escape hatches. Demo key in `TelemetrySecurityConstants`; override via **`--hmac-key`** or **`AEROTESTBENCH_TELEMETRY_HMAC_KEY`** (≥16 UTF-8 bytes).
- Software configuration management documentation ([docs/SCM_PLAN.md](docs/SCM_PLAN.md)): Git branch strategy, Conventional Commit examples, semantic versioning milestones, and change-control steps.
- This changelog for release and history tracking.

---

## [1.0.0] — 2026-04-30

**Milestone: complete portfolio test bench** (documentation, validation, operator surfaces, optional native shim).

### Added

- **Core** — `TelemetryFrame`, codecs (`TelemetryFrameCodec`, `TelemetryJsonSerializer`, `TelemetryTransport`), `TelemetryValidator`, command parsing, diagnostics (`DiagnosticEvaluator`, `BuiltinDiagnosticService`), driver interfaces.
- **Device simulator** — `TelemetryGenerator`, `Simulated*Driver` implementations, UDP sender, TCP command server, `FaultInjector` / `FaultInjectionService`, optional **C++** `AeroTestBench.NativeDriver` with P/Invoke and `--no-native` fallback.
- **Test station** — UDP receiver, `TestEquipmentController`, `TestResultStore`, structured logging, TCP client / operator console.
- **REST API** — health, status, telemetry, test results, diagnostics, `POST /commands` to device TCP, optional ingest endpoints.
- **WPF dashboard** (`AeroTestBench.Dashboard`) — HTTP client to API for telemetry, status, commands, fault inject buttons (Windows).
- **Shared logging** (`AeroTestBench.Logging`) — Serilog console + rolling files under `logs/`.
- **Documentation** — `REQUIREMENTS.md`, `UML.md`, `TEST_PLAN.md`, `TRACEABILITY_MATRIX.md`, `DEBUGGING_GUIDE.md`, `INTERVIEW_NOTES.md`, SCM plan.
- **Tests** — xUnit coverage for validator, JSON, codec, transport, command processor, fault injection service, diagnostics, `TestResultStore`, etc.

### Changed

- N/A (initial tagged baseline for v1.0 scope).

### Fixed

- N/A (initial tagged baseline).

---

## [0.4.0] — (historical milestone)

Fault injection, transport simulation (invalid UDP, loss, TCP delay), validator FAIL behavior, troubleshooting logs, expanded test plan.

---

## [0.3.0] — (historical milestone)

REST API, bench state service, command proxy, ingest hooks, configuration via `appsettings.json`.

---

## [0.2.0] — (historical milestone)

TCP command channel (device listener, station/API clients), line-based `START` / `STOP` / `STATUS` / diagnostics / fault clear / inject verbs.

---

## [0.1.0] — (historical milestone)

UDP JSON telemetry, shared domain models, simulator → test station receive path, basic validation concepts.

---

When you publish to GitHub or another host, add compare/release links here for convenience.
