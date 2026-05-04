# AeroTestBench

**Simulated factory test equipment** for a **drone-like unit under test (UUT)** — built in **.NET 8** as a **portfolio and learning** project. It is **not** flight-control software; it demonstrates how **automated test benches**, **instrument-style I/O**, and **verification discipline** fit together. An optional **`AeroTestBench.RealDrone`** path adds **KY UFO / F2000–class** downlink **observation** (recorded or live on your LAN): **video-derived FPS, stability, dropouts, and quality**, plus **comparison to simulated telemetry** — see [Hybrid Real + Simulated Drone Validation](#hybrid-real-simulated-drone-validation).

---

## Table of contents

1. [Project overview](#project-overview)  
2. [Why I built it](#why-i-built-it)  
3. [Skills demonstrated](#skills-demonstrated)  
4. [Architecture](#architecture)  
5. [Hybrid Real + Simulated Drone Validation](#hybrid-real-simulated-drone-validation)  
6. [Repository layout](#repository-layout)  
7. [Prerequisites](#prerequisites)  
8. [Linux and Unix](#linux-and-unix)  
9. [How to build & test](#how-to-build--test)  
10. [How to run (full stack)](#how-to-run-full-stack)  
11. [Example commands](#example-commands)  
12. [Example telemetry (JSON)](#example-telemetry-json)  
13. [Telemetry authentication (UDP HMAC)](#telemetry-authentication-udp-hmac)  
14. [Screenshots](#screenshots)  
15. [Logging](#logging)  
16. [Documentation & traceability](#documentation--traceability)  
17. [Interview talking points](#interview-talking-points)  
18. [Secure boot simulator](#secure-boot-simulator)  
19. [Optional native C++ driver](#optional-native-c-driver)  
20. [SecureFirmwareCore (C++ security)](#securefirmwarecore-c-security)  
21. [Future improvements](#future-improvements)  
22. [License](#license)

---

## Project overview

AeroTestBench models a small **industrial ATE-style** stack:

| Process / app | Role |
|----------------|------|
| **Device simulator** | Pretend UUT: **fixed-period control loop** (default 1000 ms, min **20 ms** via `SET_RATE`), **split HAL** (accel / gyro / GPS / battery / motor), **finite state machine** (boot → idle → armed → flight …), **ring buffer** (last 100 frames), **software watchdog**, **moving-average thermal** policy; optional **C++** `AeroTestBench.NativeDriver`; UDP **HMAC** telemetry + TCP signed commands. |
| **Test station** | Pretend bench: **UDP ingest** with **MAC verification**, **limit checks**, **test result store**, **structured logs**, operator **TCP client** to the device. |
| **REST API** | Supervisor-style **HTTP/JSON**: status, latest telemetry, results, **`POST /commands`** (signs and forwards **HMAC-protected** TCP lines to the device). |
| **Dashboard** (Windows) | Optional **WPF** UI that only calls the **REST API**. |
| **Core** | Shared **models**, **telemetry codecs**, **validation**, **diagnostics** — one library for simulator, bench, API, and tests. |
| **Real drone (observation)** | **`AeroTestBench.RealDrone`**: **FFmpeg/OpenCV**-assisted **video analysis** → stream metrics and **`RealDroneTelemetry`**; **`compare-real-sim`** and API **`/real-drone/*`** for **sim vs measured** sessions. **No** flight commands to the toy drone. |

---

## Why I built it

I wanted a **credible, interview-ready** slice of **manufacturing / test software**: clear **protocol boundaries** (UDP vs TCP vs REST), **shared rules** so parsers and validators do not drift, **automated tests**, and **written requirements** with a **traceability matrix** — without claiming regulated avionics certification. It doubles as a **sandbox** for **fault injection**, **logging**, and **native interop** concepts.

---

## Skills demonstrated

- **C# / .NET 8** — class libraries, console apps, **ASP.NET Core Minimal API**, **WPF** (`net8.0-windows`).  
- **Networking** — **UDP** telemetry; **TCP** command/response; **HTTP** client and server.  
- **Embedded-style security (simulated)** — **pre-shared key**, **HMAC-SHA256** over a canonical binding string, **constant-time MAC compare**, **packet id** + **sequence** + **timestamp** metadata, ingest **policy** (auth-only vs mixed plaintext).  
- **Secure command path** — TCP lines default to **signed JSON** (`aerobench.cmd.v1`): **verb allowlist**, **± clock skew**, **strict outbound sequence** + **per-connection monotonic verify**, structured **ERROR …** responses for rejects.  
- **Secure boot (simulated)** — **firmware image → SHA-256 → RSA PKCS#1 signature** over a canonical manifest string; **bootloader console** refuses tampered images.  
- **OOP** — driver **interfaces**, **composition**, immutable **records** for telemetry/results.  
- **Interop** — optional **C++/CMake** DLL + **P/Invoke** with **managed fallback**; separate **`SecureFirmwareCore`** library mirrors **HMAC**, **replay**, and **secure-boot** checks in **native code** for tooling parity.  
- **Verification** — **xUnit**, manual scenarios in **TEST_PLAN**, **fault injection** cases.  
- **Engineering rigor** — **SRS**, **UML (Mermaid)**, **traceability matrix**, **SCM plan**, **changelog**, **debugging guide**.  
- **Observability** — **Microsoft.Extensions.Logging** + **Serilog** (console + rolling files under `logs/`).  
- **Hybrid validation** — **recorded or live** consumer-drone **WiFi video** → **FPS / gap / dropout / quality** heuristics; **`SimulationComparisonService`** and CLI **`compare-real-sim`** align **real sessions** with **simulated CSV** timelines (see [REAL_DRONE_MODULE.md](docs/REAL_DRONE_MODULE.md), [KY_UFO_F2000_SETUP_GUIDE.md](docs/KY_UFO_F2000_SETUP_GUIDE.md)).

---

## Architecture

High-level data and control flow (compare [docs/UML.md](docs/UML.md) for class and sequence diagrams).

```mermaid
flowchart LR
  subgraph Device["Device simulator"]
    SIM["Telemetry + drivers"]
    TCPD["TcpCommandServer"]
  end

  UDP((UDP JSON))
  subgraph Bench["Test station"]
    RX["UdpTelemetryReceiver"]
    CTRL["TestEquipmentController"]
    STORE[("TestResultStore")]
    CLI["TcpCommandClient"]
  end

  subgraph Api["REST API"]
    REST["Minimal API"]
  end

  subgraph Ui["Dashboard (optional)"]
    WPF["WPF over HTTP"]
  end

  SIM --> UDP --> RX --> CTRL --> STORE
  CLI --> TCPD
  REST --> TCPD
  WPF --> REST
```

**Note:** The API does **not** receive UDP directly. **`GET /telemetry/latest`** reflects in-memory API state (**demo seed** and/or **`POST /ingest/telemetry`**). Live UDP still flows **device → test station**.

---

## Hybrid Real + Simulated Drone Validation

This is an **observation and analysis** track layered on the simulated bench — **not** a replacement for the UDP `TelemetryFrame` loop, and **not** remote flight control.

- **Simulated drone** — The **device simulator** emits **controlled** JSON telemetry and **injected faults** on a schedule you choose; the bench runs the **same validators** every time. That is the **repeatable baseline** for “what we expect the numbers to look like.”
- **Real KY UFO / F2000-style drone** — A **consumer WiFi streaming** quad shows **real-world** behavior: **variable frame cadence**, stalls, compression artifacts, and RF/app effects you **cannot** fully script in sim.
- **AeroTestBench analysis** — **`AeroTestBench.RealDrone`** ingests **recorded** (or **bounded live**) video to estimate **FPS**, **stream stability** (inter-frame timing), **dropout-style gaps**, and a **quality score**, and surfaces results via **CSV**, **`GET /real-drone/*`**, and the **Dashboard → Real Drone** tab.
- **Compare to simulation** — **`compare-real-sim`** and **`SimulationComparisonService`** line up **real session metrics** with **simulated telemetry exports** so you can see **where the model is optimistic**, **where loss dominates**, and **where documentation should warn operators**.
- **Interview narrative** — Together this shows **hardware/software integration** (phone capture → PC toolchain), **test instrumentation**, **modeling validation**, **data analysis**, and **written engineering discipline** (requirements, setup guide, module doc, interview scripts in **[docs/INTERVIEW_NOTES.md](docs/INTERVIEW_NOTES.md)**).

Longer **30-second** and **2-minute** hybrid pitches live under **“Hybrid Real + Simulated Drone Validation”** in [docs/INTERVIEW_NOTES.md](docs/INTERVIEW_NOTES.md).

---

## Repository layout

| Path | Purpose |
|------|---------|
| `src/AeroTestBench.Core` | Shared **models**, **JSON + pipe codecs**, **TelemetryValidator**, diagnostics, driver **interfaces**. |
| `src/AeroTestBench.RealDrone` | **Optional** real-drone **observation** path: recorded video / frame folders, FFmpeg helpers, stream metrics → synthetic `TelemetryFrame` (no flight control). See [docs/REAL_DRONE_MODULE.md](docs/REAL_DRONE_MODULE.md). |
| `src/AeroTestBench.DeviceSimulator` | UUT process: **UDP** out, **TCP** commands, **fault injection**, optional **native driver**. |
| `src/AeroTestBench.TestStation` | Bench process: **UDP** in, validation, **TCP** operator client. |
| `src/AeroTestBench.Api` | REST surface + command **proxy** to device TCP. |
| `src/AeroTestBench.Dashboard` | **WPF** (Windows) dashboard → HTTP only. |
| `src/AeroTestBench.Logging` | Shared **Serilog** setup (console + `logs/*.log`). |
| `src/AeroTestBench.NativeDriver` | Optional **CMake C++** shim (see [below](#optional-native-c-driver)). |
| `src/SecureFirmwareCore` | **CMake C++** security core: **HMAC** telemetry/commands, **allowlist**, **replay store**, **secure-boot** verify (**OpenSSL**); see [below](#securefirmwarecore-c-security). |
| `src/AeroSecureBench.SecureFirmwareCore` | **AeroSecureBench** OOP **C++17** library + **`aerosecure_security_benchmark`** (SEC-PERF-style timings); [README](src/AeroSecureBench.SecureFirmwareCore/README.md), [SECURITY_REALTIME_AND_BENCH.md](docs/SECURITY_REALTIME_AND_BENCH.md). |
| `src/AeroTestBench.SecureBootSimulator` | Standalone **fake bootloader**: **SHA-256** image digest + **RSA** manifest signature ([details](#secure-boot-simulator)). |
| `firmware/` | Demo **`firmware.bin`**, **`manifest.json`**, **`trusted_pubkey.pem`** (+ **`demo_rsa_private.pem`**); regenerate with **`tools/generate_firmware_manifest.py`**. See **`docs/SECURE_BOOT_SIMPLE.md`**. |
| `tests/AeroTestBench.Tests` | **xUnit** unit tests. |
| `docs/` | Requirements, UML, test plan, traceability, debugging, SCM, **interview notes**. |
| `scripts/` | **Unix shell** helpers: `build-cpp.sh`, `build-dotnet-linux.sh`, `run-*.sh` (see [docs/LINUX.md](docs/LINUX.md)). |
| `Makefile` | Optional **`make native`**, **`make dotnet-build`**, **`make all`** (same intent as the scripts). |
| `CMakeLists.txt` (repo root) | **CMake superbuild** for **`NativeDriver`** + **`SecureFirmwareCore`** → `build/cmake-unix/`. |
| `AeroTestBench.Linux.slnf` | **dotnet** solution filter: **excludes WPF** so **`dotnet build`** succeeds on Linux. |

---

## Prerequisites

- **[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)**  
- **IDE**: Visual Studio 2022 (17.8+) or VS Code + C# Dev Kit  
- **Dashboard**: Windows (`net8.0-windows`)  
- **Optional native driver**: **CMake 3.15+** and a **C++** toolchain  
- **Optional SecureFirmwareCore**: **OpenSSL** development package (for **libcrypto**), **CMake** **FetchContent** needs network on first configure (downloads **nlohmann/json**)

---

## Linux and Unix

**Full stack on Linux** skips the **WPF** dashboard (`net8.0-windows`). Use the **`AeroTestBench.Linux.slnf`** filter, **`Makefile`**, and **`scripts/*.sh`** for a typical **embedded-style** workflow (**CMake** for native libs, **`dotnet`** for the rest).

See **[docs/LINUX.md](docs/LINUX.md)** (packages, **`make native`**, **`./scripts/run-device.sh`**, three-terminal run order, secure-boot CLI).

---

## How to build & test

From the repository root (**Windows** / full solution, includes **Dashboard**):

```bash
dotnet build AeroTestBench.sln -c Release
dotnet test AeroTestBench.sln -c Release
```

**Linux / macOS / WSL:** prefer **`AeroTestBench.Linux.slnf`** (or **`make dotnet-build`** / **`./scripts/build-dotnet-linux.sh`**) so **`dotnet`** does not load the WPF project. Native C++ aggregate build: **`make native`** or **`cmake -S . -B build/cmake-unix`** (see [docs/LINUX.md](docs/LINUX.md)).

Verbose test names:

```bash
dotnet test AeroTestBench.sln -c Release --logger "console;verbosity=normal"
```

**What tests cover (high level):** telemetry **codec** and **JSON** round-trips, **`SecurityTestSuiteTests`** (seven explicit security paths: valid / tampered / replay / stale command / unknown verb / bad firmware / good firmware), **signed UDP/TCP** crypto helpers, **secure boot digest + RSA** (`SecureBootVerifierTests`), **command processor** on the device, **validator** pass/fail (including fault states), **fault injection service**, **`TestResultStore`**, **diagnostics**, and related **Core** logic. Most tests **do not** require live UDP/TCP.

**Native security library (optional):** after building **`src/SecureFirmwareCore`** with CMake, run **`python3 tools/test_secure_firmware_core.py`** for a quick ctypes smoke test, or **`python3 tools/security_test_harness.py`** (also **`make security-harness`**) for a **PASS/FAIL** matrix over telemetry, commands, and secure boot (no .NET required).

---

## How to run (full stack)

Use **three terminals** (order matters: **device first**, then **bench**, then **API**).

### 1. Device simulator

UDP → `127.0.0.1:5005`, TCP commands → port **6000**.

```bash
dotnet run --project src/AeroTestBench.DeviceSimulator/AeroTestBench.DeviceSimulator.csproj
```

Common flags: `--host`, `--port`, `--tcp-command-port`, `--device-id`, `--fault-rate`, `--seed`, **`--no-native`** (skip optional C++ DLL), **`--telemetry-plain`** (unsigned legacy JSON), **`--hmac-key`**, **`--tcp-plain-commands`** (legacy plaintext TCP; requires matching bench/API), **`--command-hmac-key`** (TCP PSK; else **`AEROTESTBENCH_COMMAND_HMAC_KEY`**, then telemetry CLI/env, then demo key).

### 2. Test station

Listens **UDP 5005**; operator TCP → device `127.0.0.1:6000`.

```bash
dotnet run --project src/AeroTestBench.TestStation/AeroTestBench.TestStation.csproj
```

Flags: `--udp`, `--device-host`, `--device-tcp`, **`--telemetry-plain`**, **`--allow-plain-telemetry`**, **`--hmac-key`**, **`--tcp-plain-commands`** (send plaintext TCP like legacy scripts), **`--command-hmac-key`** / **`AEROTESTBENCH_COMMAND_HMAC_KEY`**. Default bench policy is **authenticated UDP** and **signed TCP commands** (keys must match the device). At **`device>`** type **`quit`** to exit.

### 3. REST API

Default base URL **`http://localhost:5080`** (see `src/AeroTestBench.Api/Properties/launchSettings.json`). **`DeviceSimulator`** in **`appsettings.json`** controls **`UseSecureTcpCommands`** (default **true**) and optional **`CommandHmacKey`**; the API signs **`POST /commands`** the same way as the test station.

```bash
dotnet run --project src/AeroTestBench.Api/AeroTestBench.Api.csproj
```

### 4. (Optional) WPF dashboard — Windows only

```bash
dotnet run --project src/AeroTestBench.Dashboard/AeroTestBench.Dashboard.csproj
```

Set the API URL in the UI if your port differs.

---

## Example commands

### Operator console (test station → device TCP)

After starting the device and test station, you still type **plain** lines (`START`, `STATUS`, …). The bench **wraps each line in a signed JSON command** over TCP (`schema` **`aerobench.cmd.v1`**) unless you started both sides with **`--tcp-plain-commands`**.

```
device> START
device> TAKEOFF
device> STATUS
device> LAND
device> RUN_DIAGNOSTIC
device> INJECT_FAULT LOW_BATTERY
device> CLEAR_FAULTS
device> SET_RATE 20
device> STOP
device> quit
```

### REST API (`curl`)

```bash
curl -s http://localhost:5080/health
curl -s http://localhost:5080/status
curl -s http://localhost:5080/telemetry/latest
curl -s http://localhost:5080/test-results
curl -s -X POST http://localhost:5080/commands \
  -H "Content-Type: application/json" \
  -d '{"command":"STATUS"}'
curl -s -X POST http://localhost:5080/commands \
  -H "Content-Type: application/json" \
  -d '{"command":"INJECT_FAULT","argument":"OVERHEAT"}'
```

**API telemetry note:** The repo’s **`appsettings.json`** sets **`Bench:SeedDemoDataOnStartup`** to **`true`**, so `/telemetry/latest` returns demo data even without the bench. Set to **`false`** for an empty API until **`POST /ingest/telemetry`** or a future bench-to-API bridge.

---

## Example telemetry (JSON)

By default each **UDP datagram** is a **signed envelope** (see [Telemetry authentication](#telemetry-authentication-udp-hmac)). The **inner telemetry** the bench ultimately validates is the same shape as before (one line of JSON; **camelCase**; `activeFault` as **`NONE`**, **`LOW_BATTERY`**, …).

```json
{
  "sequence": 42,
  "timestampUtc": "2026-04-30T18:22:10.1234567+00:00",
  "deviceId": "SIM-UUT-001",
  "batteryPercent": 78.5,
  "temperatureCelsius": 31.2,
  "altitudeMeters": 55.0,
  "speedMetersPerSecond": 4.2,
  "latitudeDegrees": 37.775,
  "longitudeDegrees": -122.419,
  "motorRpm": 2150,
  "activeFault": "NONE"
}
```

---

## Telemetry authentication (UDP HMAC)

**Goal (portfolio / interview):** show **message authentication** on a **lossy datagram channel** — detect **tampering** and **garbage**, and talk about **keys**, **canonicalization**, and **verification** without claiming a certified secure boot product.

**Wire format (`schema`: `aerobench.auth.v1`):** each datagram is one JSON object with **`packetId`** (`Guid`), **`sequence`** (must match inner telemetry), **`timestampUtc`**, **`algorithm`**: `HMAC-SHA256`, **`payloadJson`** (exact inner `TelemetryJsonSerializer` line), and **`mac`** (Base64 of HMAC over UTF-8 `AUTHv1|packetId|sequence|unixMs|payloadJson`). Verification uses **constant-time** MAC comparison.

**Defaults:** simulator and test station use the same **demo UTF-8 secret** (`TelemetrySecurityConstants.DemoSharedSecretUtf8` in Core). Override with **`--hmac-key`** or **`AEROTESTBENCH_TELEMETRY_HMAC_KEY`** (≥ **16** UTF-8 bytes). Use **`--telemetry-plain`** on the **device** and **`--telemetry-plain`** on the **bench** together if you need the old unsigned path (e.g. ad-hoc scripts).

**Logging:** failed MAC / schema issues increment **authentication rejected** logs; unsigned datagrams in auth-only mode are logged separately.

**Replay protection:** the test station keeps, per **`deviceId`**, the **last accepted telemetry `sequence`**. A datagram is dropped (with a **replay rejected** log) when `sequence ≤ lastAccepted` — so **1001 → 1002 → 1001** rejects the second **1001**. This is **strict monotonic** ordering (late/out-of-order UDP arrivals after a newer sequence are also dropped). If you **restart the device simulator** and sequences **reset**, restart the **test station** too so counters clear, or use a fresh **`deviceId`**.

**Performance (real-time):** **SEC-PERF-001** in [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) states that **telemetry authentication** (`TryVerifyDatagram`) shall average **under 5 ms** per call on a reference workstation. **`SecurityPerformanceBenchmarkTests`** (xUnit) prints mean times for telemetry, signed commands, and secure-boot verify; see [docs/TEST_PLAN.md](docs/TEST_PLAN.md) §6. Set **`AERO_ENFORCE_SEC_PERF=0`** to log metrics without asserting the ceiling on slow CI agents.

### Secure TCP commands (default)

Logical verbs (**`START`**, **`STOP`**, **`INJECT_FAULT …`**, …) are wrapped in **`aerobench.cmd.v1`** JSON on the wire: **`sequence`**, **`timestampUtc`**, **`commandLine`**, **`mac`** (HMAC-SHA256 over UTF-8 `CMDv1|sequence|unixMs|commandLine`). The device checks **MAC**, **±120s clock skew**, **strict monotonic sequence per TCP session**, and a **verb allowlist** before executing **`CommandProcessor`**. Failures return **`ERROR MALFORMED_COMMAND`**, **`ERROR BAD_MAC`**, **`ERROR STALE_TIMESTAMP`**, **`ERROR REPLAY_COMMAND`**, **`ERROR UNKNOWN_VERB`**, or **`ERROR SECURE_COMMAND_REQUIRED`** (plaintext while device expects signed). **Demo portfolio caveat:** replay protection is **per connection**; a captured signed line could still be replayed over a **new** TCP session until you add a **global** counter or nonce store.

---

## Screenshots

Add your own images under **`docs/images/`** and link them here for recruiters (optional but recommended).

| Placeholder | Suggested capture |
|-------------|-------------------|
| `docs/images/dashboard.png` | WPF dashboard showing telemetry + command buttons |
| `docs/images/test-station.png` | Test station console with `[TELEM]` / `[LIMIT]` log lines |
| `docs/images/api-status.png` | Browser or terminal showing `GET /status` JSON |

Example markdown once files exist:

```markdown
![Dashboard](docs/images/dashboard.png)
```

---

## Logging

Processes use **Microsoft.Extensions.Logging** with **Serilog** sinks: **console** plus rolling files under **`logs/`** (see [docs/DEBUGGING_GUIDE.md](docs/DEBUGGING_GUIDE.md)). Log files are **gitignored** except **`logs/.gitkeep`**.

---

## Documentation & traceability

| Document | Purpose |
|----------|---------|
| [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) | SRS-style requirements (SYS, NET, UDP, TCP, API, …). |
| [docs/MODELING_REQUIREMENTS.md](docs/MODELING_REQUIREMENTS.md) | **AeroSimBench** modeling SRS (**SIM-***, **PHYS-***, …): requirements for physics, PID, Monte Carlo, trades, analysis. **C++ core** lives in **`src/AeroSimBench.SimulationCore/`** (see [TECHNICAL_BRIEFING.md](docs/TECHNICAL_BRIEFING.md)). |
| [docs/SIMULATION_DESIGN.md](docs/SIMULATION_DESIGN.md) | **PID / altitude hold** in simple language (AeroSimBench.SimulationCore). |
| [docs/TRADE_STUDY_PLAN.md](docs/TRADE_STUDY_PLAN.md) | **Trade studies**: objectives, swept parameters, metrics, limitations; `analysis/run_trade_study.py`. |
| [docs/TECHNICAL_BRIEFING.md](docs/TECHNICAL_BRIEFING.md) | Short **interview-style** briefing: objectives, architecture, sim/control/sensors, Monte Carlo & trades, findings, limitations; **30s / 2min** pitches. |
| [docs/REAL_DRONE_MODULE.md](docs/REAL_DRONE_MODULE.md) | **KY UFO–class observation mode**: phases, FFmpeg notes, ethics/constraints, `AeroTestBench.RealDrone` API overview. |
| [docs/REAL_DRONE_INTEGRATION_REQUIREMENTS.md](docs/REAL_DRONE_INTEGRATION_REQUIREMENTS.md) | **SRS-style IDs** (**REAL-***, **REAL-VIDEO-***, …) for real-drone observation, safety, metrics, validation, CSV, documentation. |
| [docs/SECURITY_REQUIREMENTS.md](docs/SECURITY_REQUIREMENTS.md) | **AeroSecureBench** profile: **SEC-**\* security requirements (telemetry, commands, boot, replay, perf, tests). |
| [docs/TRACEABILITY_MATRIX.md](docs/TRACEABILITY_MATRIX.md) | **Requirements → code → tests → status**. |
| [docs/TEST_PLAN.md](docs/TEST_PLAN.md) | Unit + manual / fault-injection cases. |
| [docs/UML.md](docs/UML.md) | **Mermaid** architecture, class, sequence, **FSM**, and **control-loop** diagrams. |
| [docs/SDD_EMBEDDED_PROFILE.md](docs/SDD_EMBEDDED_PROFILE.md) | Embedded / soft real-time **design description** (dual C# + C++ track). |
| [docs/CODE_REVIEW_CHECKLIST.md](docs/CODE_REVIEW_CHECKLIST.md) | PR / self-review checklist (incl. secure allowlist parity). |
| [docs/LINUX.md](docs/LINUX.md) | **Linux / Unix**: packages, **Makefile**, **CMake** superbuild, **`scripts/*.sh`**, headless **`dotnet`** filter. |
| [docs/DEBUGGING_GUIDE.md](docs/DEBUGGING_GUIDE.md) | UDP/TCP/API troubleshooting. |
| [docs/SCM_PLAN.md](docs/SCM_PLAN.md) | Branches, commits, versioning, change control. |
| [docs/INTERVIEW_NOTES.md](docs/INTERVIEW_NOTES.md) | **ATE / bench–focused** **30s / 2min** pitches and Q&A; **hybrid real + simulated** validation (30s / 2min sub-pitches); **simulation track** pitches also in [TECHNICAL_BRIEFING.md](docs/TECHNICAL_BRIEFING.md). |
| [CHANGELOG.md](CHANGELOG.md) | Release-style history. |

---

## Interview talking points

Use these in **Software Engineer II** / **test equipment** conversations; full scripts live in **[docs/INTERVIEW_NOTES.md](docs/INTERVIEW_NOTES.md)**.

- **One-liner:** “Simulated **factory bench** and **fake UUT**: **UDP** high-rate telemetry, **TCP** reliable commands, **REST** for MES-style visibility, **shared Core** rules, **xUnit** + **written traceability** — scoped as **learning**, structured like real **ATE**.”  
- **UDP vs TCP:** telemetry = **loss-tolerant stream**; commands = **reliable session**.  
- **OOP:** **driver interfaces**, **composition**, immutable **records** for snapshots.  
- **Embedded patterns:** **FSM** (`START` / `TAKEOFF` / `LAND` / `STOP`), **20 ms class** soft real-time loop, **software watchdog**, **ring buffer** history, **moving-average + sustained threshold** thermal policy, optional **C++** `AeroTestBench.EmbeddedCore` tests.  
- **Honest gaps:** no production **auth** yet; API ↔ bench **live UDP bridge** is a deliberate next step; not **DO-178C** artifacts.  
- **Hybrid real + simulated:** *“The **sim** gives **controlled telemetry and faults**; a **KY UFO / F2000–class** toy drone gives **honest WiFi downlink**. I **analyze recorded or live video** for **FPS, stability, dropouts, and quality**, then **compare** to **simulation outputs** — that’s **integration + instrumentation + model validation + data analysis + docs**, still **observation-only**.”* (Full scripts: [docs/INTERVIEW_NOTES.md](docs/INTERVIEW_NOTES.md#hybrid-real-simulated-drone-validation).)  
- **Secure boot (simulated):** *“I modeled **measure-then-trust**: SHA-256 over the firmware image, RSA signature over the manifest binding version + filename + digest, OEM public key in **PEM**, deny if either check fails — same story as **chain of trust**, without claiming silicon **ROM** work.”*

---

## Secure boot simulator

Portfolio **chain-of-trust** exercise (not a ROM bootloader): **`firmware/firmware.bin`** is measured with **SHA-256**; **`firmware/manifest.json`** (schema **`aerobench.secureboot.edu.v1`**) records the hex digest and carries an **RSA-2048 / PKCS#1 / SHA-256** signature over **`{version}|{firmware_file}|{sha256_hash}|{build_timestamp}`**. The verifier loads **`trusted_pubkey.pem`**. Any change to the image or signed manifest fields breaks **digest** or **signature** verification, and the tool exits **denied**. See **`docs/SECURE_BOOT_SIMPLE.md`** and **`tools/generate_firmware_manifest.py`**.

```bash
dotnet run --project src/AeroTestBench.SecureBootSimulator/AeroTestBench.SecureBootSimulator.csproj
```

Run from the **repository root** so the default `./firmware` path resolves, or pass an explicit directory. See **`firmware/README.md`** for regenerating signatures (**`demo_rsa_private.pem` is demonstration-only**).

Core API: **`AeroTestBench.Core.SecureBoot.SecureBootVerifier`**.

---

## Optional native C++ driver

Small **CMake** project **`src/AeroTestBench.NativeDriver`** exports **`GetSimulatedTemperature`**, **`GetSimulatedMotorRpm`**, **`GetSimulatedBatteryVoltage`**. The simulator loads it via **P/Invoke** if the shared library sits **next to the executable**; use **`--no-native`** for pure C# drivers.

```bash
cd src/AeroTestBench.NativeDriver
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build
```

Copy the built **`.dll` / `.so` / `.dylib`** into the simulator output folder (e.g. `bin/Debug/net8.0/`). Details: [src/AeroTestBench.NativeDriver/README.md](src/AeroTestBench.NativeDriver/README.md).

---

## AeroTestBench.EmbeddedCore (C++ teaching)

Small **C++17** library under **`src/AeroTestBench.EmbeddedCore/`** with **FSM**, **command verb parser**, **ring buffer**, **moving-average thermal filter**, **watchdog**, and **HAL-style interfaces** — built by the **root CMake** superbuild. Run **`embedded_core_tests`** after `make native`:

```bash
./build/cmake-unix/AeroTestBench.EmbeddedCore/embedded_core_tests
```

See [src/AeroTestBench.EmbeddedCore/README.md](src/AeroTestBench.EmbeddedCore/README.md). The **.NET simulator** remains the primary runnable stack; this module is a **compact native counterpart** for résumés that emphasize **firmware-style C++**.

---

## AeroSimBench.SimulationCore (C++ physics teaching)

**C++17** library **`src/AeroSimBench.SimulationCore/`** — fixed-step **gravity / drag / wind / thrust**, **battery** bucket, **noisy sensors**, **PID altitude hold**, and **CSV** export (`CsvResultWriter`). Built by the root **CMake** superbuild. Quick run:

```bash
make aerosim-sim-demo
make aerosim-fd-test       # FlightDynamicsModel unit harness
make aerosim-altitude-test # PID + AltitudeHoldController tests
make aerosim-sensor-test   # SensorModel + filter unit tests
# Monte Carlo (build native first): python3 analysis/run_monte_carlo.py
#   then: python3 analysis/analyze_monte_carlo.py   # optional: venv + pip install -r analysis/requirements-monte-carlo.txt for plots
# Trade studies: python3 analysis/run_trade_study.py --study mass_vs_time   # see docs/TRADE_STUDY_PLAN.md
# or: ./build/cmake-unix/AeroSimBench.SimulationCore/aerosimbench_sim_demo /tmp/out.csv
```

Civilian / educational scope only (see [docs/MODELING_REQUIREMENTS.md](docs/MODELING_REQUIREMENTS.md)). Module README: [src/AeroSimBench.SimulationCore/README.md](src/AeroSimBench.SimulationCore/README.md).

---

## SecureFirmwareCore (C++ security)

Portfolio **C++17 / CMake** library **`src/SecureFirmwareCore`** that re-implements the **same wire contracts** as **`AuthenticatedTelemetryWire`**, **`SecureCommandWire`**, and **`SecureBootVerifier`**: strict JSON parsing, **HMAC-SHA256** over canonical **`AUTHv1` / `CMDv1`** strings, **verb allowlist**, optional **replay** state, and **SHA-256 + RSA-SHA256** manifest verification (**OpenSSL** + **nlohmann/json**).

```bash
cd src/SecureFirmwareCore
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build
cd ../..
python3 tools/test_secure_firmware_core.py
```

API surface: **`include/secure_firmware_core.h`**. Build and design notes: [src/SecureFirmwareCore/README.md](src/SecureFirmwareCore/README.md).

**AeroSecureBench (OOP C++):** **`src/AeroSecureBench.SecureFirmwareCore/`** provides **`aerosecure::`** classes (`SecureTelemetryValidator`, `SecureCommandValidator`, `SecureBootVerifier`, …) with **readable JSON + HMAC** teaching models (concepts align with Core; wire shapes may differ from **`aerobench.cmd.v1`** TCP) — [README](src/AeroSecureBench.SecureFirmwareCore/README.md). Built with the root **CMake** superbuild alongside **`SecureFirmwareCore`**.

---

## Future improvements

Suggested next steps (also reflected in project review):

1. **Integration tests** — loopback UDP/TCP with ephemeral ports in CI.  
2. **Bench → API bridge** — push validated telemetry/results so REST matches live bench without manual ingest.  
3. **OpenAPI** document for integrators.  
4. **Persistence** for results and configuration revision history.  
5. **Auth** for REST in shared environments.  
6. **Measured boot / attestation** — tie verified firmware identity into runtime (e.g. extend device simulator startup with `SecureBootVerifier`).

---

## License

Use and modify for **learning and portfolio** purposes unless otherwise specified.
