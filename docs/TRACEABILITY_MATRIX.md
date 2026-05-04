# AeroTestBench — Requirements traceability matrix

This document links **SRS requirement IDs** ([REQUIREMENTS.md](REQUIREMENTS.md) v1.0) to **implementation**, **verification** (tests and other methods), and **status**. It is the working artifact teams use to show *what* was asked for, *where* it lives in code, and *how* we know it works.

**Convention**

| Status | Meaning |
|--------|--------|
| **Implemented** | Behavior exists in code and is verified by the listed test(s) and/or agreed manual method. |
| **Partial** | Delivered with a documented gap vs SRS wording, missing automated proof, or pending test work. |
| **Planned** | Not yet delivered; reserved for roadmap items. |

**ICD note (TCP topology):** The SRS describes a TCP **listener on the test station**. The reference implementation hosts **`TcpCommandServer` on the `DeviceSimulator`** and uses **`TcpCommandClient`** from the test station and **`DeviceTcpCommandService`** from the API. Functionally this still provides a **line-oriented TCP command/response path**; the topology differs from §6 literal text and should be recorded in your interface control document (ICD) if this repo is treated as normative.

---

## System & documentation (SYS)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| SYS-001 | Simulated factory test station interacting with a simulated UUT without physical avionics | `AeroTestBench.DeviceSimulator`, `AeroTestBench.TestStation`, `AeroTestBench.Api`, `AeroTestBench.Core` | Manual smoke (README run order); `dotnet test` | Implemented |
| SYS-002 | Decomposable separate executables/services runnable concurrently on one host | `AeroTestBench.sln` project split (simulator / station / API) | Manual multi-process demo | Implemented |
| SYS-003 | Test station validates telemetry against thresholds; outcomes pass/fail/indeterminate per ruleset | `TelemetryValidator`, `TestEquipmentController`, `TestResultStore` | `TelemetryValidatorTests` | Implemented |
| SYS-004 | Shared types, codecs, validation, diagnostics in one class library | `AeroTestBench.Core` | Project references; `TelemetryFrameCodecTests`, `CommandParserTests`, `DiagnosticEvaluatorTests`, `TelemetryValidatorTests` | Implemented |
| SYS-005 | Target .NET 8; build with .NET 8 SDK | All `*.csproj` (`net8.0`) | `dotnet build AeroTestBench.sln` | Implemented |
| SYS-006 | UML / architecture diagrams maintained | [UML.md](UML.md) | Documentation inspection | Implemented |
| SYS-007 | Traceability matrix maintained | This file | Documentation inspection | Implemented |
| SYS-008 | Linux/Unix build and run documented; WPF excluded from headless builds | `docs/LINUX.md`, `AeroTestBench.Linux.slnf`, `Makefile`, `CMakeLists.txt`, `scripts/*.sh` | Manual `make check-env`, `make native`, `make dotnet-build` on Linux; review filter | Implemented |

---

## Secure boot simulation (SB)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| SB-001 | Firmware image integrity via SHA-256 before execution | `SecureBootVerifier.Verify` / `verify_bundle` (digest step), `firmware/manifest.json` (edu schema) | `SecureBootVerifierTests` (tampered image); `aerosecure_secure_boot_tests` (C++); `SecurityTestSuiteTests` (SEC-V-06); manual `dotnet run` SecureBootSimulator | Implemented |
| SB-002 | Authenticity of manifest via RSA PKCS#1 SHA-256 signature under trust anchor | `SecureBootVerifier.Verify`, `firmware/trusted_pubkey.pem`, `tools/generate_firmware_manifest.py` | `SecureBootVerifierTests` (RSA round-trip); `SecurityTestSuiteTests` (SEC-V-07); `aerosecure_secure_boot_tests` | Implemented |
| SB-003 | Standalone bootloader-style CLI with allow/deny exit codes | `AeroTestBench.SecureBootSimulator` (`BootProgram`) | Manual run from repo root | Implemented |

---

## Native security parity (SEC-N)

Cross-language **parity checks** for portfolio interviews (C# remains normative for the product; C++ mirrors wire rules).

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| SEC-N-001 | Native verifier for UDP auth envelope + inner telemetry fields + HMAC + optional replay | `src/SecureFirmwareCore` (`sfc_verify_telemetry_datagram`) | `python3 tools/test_secure_firmware_core.py` (after CMake build) | Implemented |
| SEC-N-002 | Native verifier for signed TCP command JSON + allowlist + HMAC + optional monotonic sequence | `src/SecureFirmwareCore` (`sfc_verify_command_line`) | `python3 tools/test_secure_firmware_core.py` | Implemented |
| SEC-N-003 | Native verifier for secure-boot manifest digest + RSA signature (same canonical string as Core) | `src/SecureFirmwareCore` (`sfc_verify_secure_boot`) | `python3 tools/test_secure_firmware_core.py` | Implemented |

---

## Security performance (SEC-PERF)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| SEC-PERF-001 | Telemetry authentication mean verify time &lt; 5 ms (portfolio real-time bound) | `AuthenticatedTelemetryWire.TryVerifyDatagram`; native check: `aerosecure_security_benchmark` (`SecureTelemetryValidator`) | `SecurityPerformanceBenchmarkTests`; **`aerosecure_security_benchmark`** / PERF-SEC-02 (see [TEST_PLAN.md](TEST_PLAN.md) §6, [SECURITY_REALTIME_AND_BENCH.md](SECURITY_REALTIME_AND_BENCH.md)) | Implemented |

---

## Security validation suite (SEC-V)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| SEC-V-SUITE | Security-oriented validation: accept good telemetry; reject tampered telemetry, replayed sequence, stale/future-skewed signed commands, unknown signed verbs; reject corrupted firmware; accept valid bundle | `AuthenticatedTelemetryWire`, `TestEquipmentController.TryAcceptTelemetryForReplayPolicy`, `SecureCommandWire`, `SecureBootVerifier` | `SecurityTestSuiteTests` ([TEST_PLAN.md](TEST_PLAN.md) §7); normative intent in [SECURITY_REQUIREMENTS.md](SECURITY_REQUIREMENTS.md) | Implemented |

---

## Network (NET)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| NET-001 | IPv4 UDP normative transport for device → station telemetry | `UdpTelemetrySender`, `UdpTelemetryReceiver` (`UdpClient`) | `TelemetryJsonSerializerTests` (wire format); manual loopback with simulator + station | Implemented |
| NET-002 | IPv4 TCP normative transport for command/response | `TcpCommandServer` (device), `TcpCommandClient` (station), `DeviceTcpCommandService` (API) | `CommandProcessorTests`; manual operator console; API `POST /commands` | Implemented (see ICD note above) |
| NET-003 | IP addresses and ports configurable (CLI, config, or env) | `SimulatorOptions` / `Program.cs` (device); `StationApplication` args; `appsettings.json` + `DeviceSimulatorOptions` / `BenchOptions` (API) | Manual non-default `--udp` / `--device-tcp`; config review | Implemented |
| NET-004 | Default loopback-friendly configuration | Defaults `127.0.0.1`, ports `5005` / `6000` in code + README | Manual smoke on localhost | Implemented |

---

## UDP telemetry (UDP)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| UDP-001 | Nominal ~1 Hz telemetry (period configurable via `SET_RATE`; default 1000 ms) | `DroneDeviceSimulator`, `DeviceRuntimeState`, `CommandProcessor` (`SET_RATE`) | Manual timing / log review; **FI-06** (loss) in [TEST_PLAN.md](TEST_PLAN.md); automated rate tolerance test | Partial |
| UDP-002 | Telemetry frame carries timestamp, device id, battery %, temperature, altitude, speed, lat/lon, motor RPM, fault status | `TelemetryFrame`, `TelemetryGenerator`, `TelemetryJsonSerializer` | `TelemetryJsonSerializerTests`; `TelemetryValidatorTests` (nominal fields) | Implemented |
| UDP-003 | Station receives UDP and keeps latest valid sample | `UdpTelemetryReceiver`, `TelemetryStore`, `TestEquipmentController` | Manual with simulator; `dotnet test` (indirect via validator/store tests) | Implemented |
| UDP-004 | Reject invalid frames without killing receive loop; count/log drops | `UdpTelemetryReceiver` + `TelemetryJsonSerializer.TryDeserialize`, `TestEquipmentController.NotifyMalformedDatagram`, `ConsoleStationLogger` / `ILogger` | `TelemetryJsonSerializerTests` (parse); malformed path manual / FI-05 | Implemented |
| UDP-005 | Explicit format/version for evolution | `TelemetryFrameCodec` + `TelemetryTransport` (V2 pipe); JSON wire uses schema + `FaultType` string enums | `TelemetryFrameCodecTests`, `TelemetryTransportTests` | Partial (dual paths: **pipe** versioned; **JSON** path relies on JSON contract) |
| UDP-006 | Optional message authentication on UDP telemetry (HMAC-SHA256, packet id, sequence, timestamp binding) | `AuthenticatedTelemetryWire`, `TelemetryUdpIngressOptions`, `UdpTelemetryReceiver`, `DroneDeviceSimulator` | `AuthenticatedTelemetryWireTests`, `SecurityTestSuiteTests` (SEC-V-01/02); manual simulator + station with default demo key | Implemented |
| UDP-007 | Reject replayed / non-advancing telemetry sequence per device | `TestEquipmentController.TryAcceptTelemetryForReplayPolicy`, `UdpTelemetryReceiver` | `TestEquipmentControllerReplayTests`, `SecurityTestSuiteTests` (SEC-V-03) | Implemented |

---

## TCP command interface (TCP)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| TCP-001 | Line-oriented TCP command/response (LF/CRLF) | `TcpCommandServer`, `TcpCommandClient`, `DeviceTcpCommandService` | `CommandProcessorTests` (via device server contract); manual TCP session | Implemented |
| TCP-002 | Command set includes `START`, `STOP`, `STATUS`, `RESET_FAULTS`, `RUN_DIAGNOSTIC` (case-insensitive verbs) | `CommandProcessor` | `CommandProcessorTests` (`START`/`STOP`/`STATUS`); manual `RUN_DIAGNOSTIC` / `RESET_FAULTS` | Implemented |
| TCP-002 (ext.) | Extended demo commands: `CLEAR_FAULTS`, `INJECT_FAULT`, `SET_RATE` | `CommandProcessor`, `FaultInjectionService` | `CommandProcessorTests`, `FaultInjectionServiceTests`; FI-* in [TEST_PLAN.md](TEST_PLAN.md) | Implemented |
| TCP-003 | `START` enables active streaming (device telemetry loop) | `DeviceRuntimeState.StartTelemetry`, `DroneDeviceSimulator` | `CommandProcessorTests` | Partial (SRS describes **station** state machine; implementation toggles **device** UDP loop) |
| TCP-004 | `STOP` stops new telemetry sends | `DeviceRuntimeState.StopTelemetry` | `CommandProcessorTests` | Partial (same station vs device semantics as TCP-003) |
| TCP-005 | `STATUS` returns human-readable summary | `CommandProcessor.ProcessStatus`; station `TestEquipmentController.BuildStatusLine` used elsewhere | Manual `STATUS` | Partial (device returns RUNNING/STOPPED only; SRS asks richer station summary) |
| TCP-006 | `RESET_FAULTS` / `CLEAR_FAULTS` clears UUT faults and station-side fault simulation flags | `FaultInjectionService.ClearAllFaultsAndSimulations`, `FaultInjector.ResetFaults` | `CommandProcessorTests`, `FaultInjectionServiceTests` | Implemented |
| TCP-007 | `RUN_DIAGNOSTIC` runs diagnostic and returns pass/fail | `CommandProcessor.ProcessRunDiagnostic` → `TelemetryValidator` on last transmitted frame; `BuiltinDiagnosticService` / `DiagnosticEvaluator` in Core for API-side diagnostics | `DiagnosticEvaluatorTests`; manual `RUN_DIAGNOSTIC` | Partial (device path uses **limits check**, not `RUN_DIAGNOSTIC <id>` from SRS §6.1) |
| TCP-008 | Unknown verb → documented error prefix | `CommandProcessor` → `ERROR UNKNOWN_COMMAND` / fault errors | `CommandProcessorTests` | Implemented |
| TCP-009 | Signed TCP command lines (HMAC-SHA256), allowlist, ±timestamp skew, per-connection monotonic sequence; plaintext escape hatch | `SecureCommandWire`, `SecureCommandAllowlist`, `TcpSecureCommandSession`, `TcpCommandServer`, `TcpCommandClient`, `DeviceTcpCommandService` | `SecureTcpCommandTests`, `SecurityTestSuiteTests` (SEC-V-04/05) | Implemented |

---

## REST API (API)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| API-001 | Latest telemetry resource (or documented empty payload) | `GET /telemetry/latest`, `BenchStateService` | Manual `curl`; seed path via `BenchOptions` | Implemented |
| API-002 | Test results resource | `GET /test-results`, `TestResultStore` via bench state | Manual `curl` | Implemented |
| API-003 | Device / system status aggregate | `GET /status`, `BenchStateService.GetSystemStatus` | Manual `curl` | Implemented |
| API-004 | Liveness / health for probes | `GET /health` | Manual `curl`; README smoke | Implemented |
| API-005 | Consistent JSON casing (camelCase) | Minimal API JSON options + serializers | Manual inspection | Implemented |
| API-006 | Optional non-normative ingest endpoints | `POST /ingest/telemetry`, `POST /ingest/test-result` | Manual `curl` | Implemented |

---

## Logging (LOG)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| LOG-001 | Log lifecycle: startup, bind addresses/ports, start/stop, diagnostics, fault inject/clear | `BenchLogging`, `Program.cs` (Api/DeviceSimulator), `StationApplication`, `TcpCommandServer`, `FaultInjectionService`, `CommandEndpoints` | Log file review under `logs/`; [DEBUGGING_GUIDE.md](DEBUGGING_GUIDE.md) | Implemented |
| LOG-002 | Errors logged with exception detail at appropriate verbosity | `ILogger` usage in `DeviceTcpCommandService`, `UdpTelemetryReceiver`, `TcpCommandClient`, `UdpTelemetrySender`, `TcpCommandServer` | Log review; targeted fault injection | Implemented |
| LOG-003 | Durable / structured sink (not console-only) | `Serilog.Sinks.File` via `AeroTestBench.Logging` | Inspect `logs/*.log` after run | Implemented |
| LOG-004 | UTC timestamps and severity on entries | Serilog output templates in `BenchLogging` | Log file inspection | Implemented |

---

## Simulated faults (FAULT)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| FAULT-001 | Runtime fault injection (over-temperature, low battery, motor anomaly, sensor dropout, transport faults) | `FaultInjector`, `FaultInjectionService`, `CommandProcessor` (`INJECT_FAULT`) | `FaultInjectionServiceTests`, `CommandProcessorTests`, **FI-01–FI-07** in [TEST_PLAN.md](TEST_PLAN.md) | Implemented |
| FAULT-002 | Fault status enumerated consistently on wire (`FaultType` + JSON names) | `FaultType`, `TelemetryJsonSerializer` | `TelemetryJsonSerializerTests` | Implemented |
| FAULT-003 | Clear faults returns telemetry to no-fault state | `FaultInjectionService.ClearAllFaultsAndSimulations`, `FaultInjector.ResetFaults` | `FaultInjectionServiceTests`, `CommandProcessorTests` | Implemented |
| FAULT-004 | Active fault causes validation fail per shared rules | `TelemetryValidator` | `TelemetryValidatorTests` (per-fault FAIL cases) | Implemented |

---

## Diagnostics (cross-cutting)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| DIAG-SRS | Diagnostic procedures yield pass/fail test results (aligns with SRS “Diagnostic” definition and TCP-007 intent) | `DiagnosticEvaluator`, `BuiltinDiagnosticService`, `CommandProcessor.ProcessRunDiagnostic`, API `RecordDiagnosticFromRun` | `DiagnosticEvaluatorTests`, `DiagnosticReportTests`; manual `RUN_DIAGNOSTIC` | Partial (multiple diagnostic entry points; device uses **validator** on last frame) |

---

## Verification & tests (TEST)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| TEST-001 | Automated unit tests (xUnit) for codec, parsing, validation, diagnostics | `tests/AeroTestBench.Tests` | `dotnet test AeroTestBench.sln` | Implemented |
| TEST-002 | SRS IDs traceable to verification methods | This matrix + [TEST_PLAN.md](TEST_PLAN.md) | Matrix review each release | Implemented |
| TEST-003 | Integration tests for UDP/TCP loopback | *Not yet in repo* | Planned CI / local harness | Planned |

---

## Hardware driver simulation (engineering view)

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| DRV-001 | Sensor readings synthesized for telemetry (temperature, altitude, speed, position) | `SimulatedAccelerometerDriver`, `SimulatedGpsDriver`, `SimulatedGyroscopeDriver`, `SimulatedHalState`, `TelemetryGenerator` | `EmbeddedPortfolioTests` (ring buffer uses `TelemetryFrame`); manual UDP JSON | Implemented |
| DRV-002 | Motor RPM / health synthesized | `SimulatedMotorDriver`, `TelemetryGenerator` | Manual observation | Partial |
| DRV-003 | Power / battery synthesized | `SimulatedBatteryDriver`, `TelemetryGenerator` | Manual observation; validator battery tests | Partial |

---

## Embedded profile (EMB) — portfolio extension

| Requirement ID | Requirement description | Code component | Test case | Status |
|------------------|-------------------------|----------------|-----------|--------|
| EMB-001 | Finite state machine for simulated flight / fault / shutdown | `DeviceFlightStateMachine`, `CommandProcessor` | `CommandProcessorTests` (FSM + inject side effects) | Implemented |
| EMB-002 | Fixed-period control loop with watchdog silence detection | `DroneDeviceSimulator`, `ControlLoopWatchdog` | `EmbeddedPortfolioTests` | Implemented |
| EMB-003 | Bounded telemetry history (ring buffer) | `TelemetryRingBuffer`, `DeviceRuntimeState` | `EmbeddedPortfolioTests` | Implemented |
| EMB-004 | Moving-average temperature + sustained overheat policy | `MovingAverageTemperatureFilter`, `DroneDeviceSimulator` | `EmbeddedPortfolioTests` | Implemented |
| EMB-005 | C++ reference core (FSM, parser, ring, filter, watchdog) | `src/AeroTestBench.EmbeddedCore` | `embedded_core_tests` (CMake) | Implemented |

*(DRV-* / **EMB-*** IDs are **allocation labels** for this matrix; they roll up to SRS intent under simulated UUT behavior and UDP-002.)*

---

## Quick reference — test assembly → scope

| Automated test source | Primary SRS areas |
|----------------------|-------------------|
| `TelemetryFrameCodecTests`, `TelemetryTransportTests` | UDP-005, NET-001 |
| `TelemetryJsonSerializerTests` | UDP-002, UDP-004, FAULT-002 |
| `TelemetryValidatorTests` | SYS-003, FAULT-004, UDP-002 |
| `CommandParserTests` | TCP-008 (parser subset for bench-style messages in Core) |
| `CommandProcessorTests` | TCP-002…008, FAULT-001, NET-002, EMB-001 |
| `EmbeddedPortfolioTests` | EMB-002, EMB-003, EMB-004 |
| `embedded_core_tests` (CMake) | EMB-005 |
| `FaultInjectionServiceTests` | FAULT-001, FAULT-003 |
| `DiagnosticEvaluatorTests`, `DiagnosticReportTests` | DIAG-SRS |
| `TestResultStoreTests` | SYS-003 |

---

## Maintenance

1. When you add or change a requirement in **REQUIREMENTS.md**, add or update a **row** here and a case in **TEST_PLAN.md** where applicable.  
2. When you add a **test class**, reference it in the **Test case** column for the requirement it proves.  
3. When behavior **intentionally diverges** from the SRS (e.g. TCP host placement), update the **Status** column and the **ICD note** at the top—traceability is also where you record **approved deviations**.

---

## Revision history

| Version | Date | Notes |
|---------|------|--------|
| 0.1 | 2026-04-30 | Initial matrix (high-level). |
| 1.0 | 2026-04-30 | Column layout aligned to engineering practice; mapped to current code paths, xUnit tests, manual/FI cases; noted TCP topology ICD variance; added LOG/DRV rows. |
