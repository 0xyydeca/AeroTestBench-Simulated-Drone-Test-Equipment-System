# AeroTestBench — Test plan (initial)

## 1. Objectives

Verify correctness of shared parsing/validation/diagnostics in **Core**, and provide repeatable automated checks for regressions during portfolio development.

## 2. Test levels

| Level | Scope | Tooling |
|-------|--------|---------|
| Unit | `TelemetryFrameCodec`, `CommandParser`, `TelemetryValidator`, `DiagnosticEvaluator` | xUnit in `AeroTestBench.Tests` |
| Integration (planned) | Loopback UDP + TCP between DeviceSimulator and TestStation | xUnit + background processes or test hosts |
| Manual | REST API smoke via browser or `curl` | ad hoc |

## 3. Test cases (unit, implemented)

| TC-ID | Description | Expected |
|-------|-------------|----------|
| UT-TCODE-01 | Encode/decode round-trip for a nominal `TelemetryFrame` | Fields match within numeric tolerance |
| UT-TCODE-02 | Malformed / wrong-version frames | `TryDecode` returns false |
| UT-CMD-01 | Valid `ECHO`, `RUN_DIAG`, `NOOP` lines | Parse succeeds with correct subtype |
| UT-CMD-02 | Empty / incomplete / unknown verb | Parse fails with error message |
| UT-VAL-01 | Nominal telemetry | `IsPlausible` true |
| UT-VAL-02 | Out-of-range sequence, voltage, RPM, temperature | `IsPlausible` false |
| UT-DIAG-01 | Healthy battery window for power-bus diagnostic | Pass |
| UT-DIAG-02 | Low battery for same diagnostic | Fail |

## 4. Exit criteria (this milestone)

- `dotnet test` passes with **zero failures** on a machine with .NET 8 SDK.  
- Manual smoke: API `/health` returns HTTP 200.

## 5. Fault injection and troubleshooting (manual / demo)

These scenarios use the **device simulator TCP command port** (default **6000**). After each fault, restore a clean state with **`CLEAR_FAULTS`** or **`RESET_FAULTS`** (both clear telemetry faults and transport simulations).

| TC-ID | Fault / scenario | Operator command(s) | Expected bench behavior |
|-------|-------------------|----------------------|-------------------------|
| FI-01 | Low battery | `INJECT_FAULT LOW_BATTERY` then `START` if needed | Telemetry shows `ActiveFault=LowBattery` and low battery %; **TELEM-LIMITS** records **Fail**; console **\[TROUBLE\]** explains fault, timestamp, validator detail, passed=false. |
| FI-02 | Overheating | `INJECT_FAULT OVERHEAT` | `ActiveFault=OverTemperature` and high °C; limits **Fail**; **\[TROUBLE\]** log as above. |
| FI-03 | Motor failure | `INJECT_FAULT MOTOR_FAILURE` | `ActiveFault=MotorAnomaly` and abnormal RPM; limits **Fail**. |
| FI-04 | Sensor dropout | `INJECT_FAULT SENSOR_DROPOUT` | `ActiveFault=SensorDropout` with absurd altitude/speed/RPM mix; limits **Fail**. |
| FI-05 | Invalid telemetry packet | `INJECT_FAULT INVALID_TELEMETRY` | Next UDP datagram is malformed JSON; bench **\[UDP\] malformed** + **\[TROUBLE\]** (parse path); no valid limits row for that datagram. |
| FI-06 | Lost UDP packets | `INJECT_FAULT UDP_LOSS 0.5` (probability 0–1) | Some sends skipped on device; bench may log **\[TROUBLE\] Possible lost UDP… sequence jumped** when a later frame arrives. |
| FI-07 | TCP command timeout | `INJECT_FAULT TCP_TIMEOUT 15000` | Device delays each TCP reply by 15 s; clients without a long read timeout appear to hang or time out—simulates overloaded UUT or control path. |
| FI-08 | Clear all | `CLEAR_FAULTS` | `OK FAULTS_CLEARED`; telemetry faults and UDP/TCP simulations cleared. |

**Device self-check:** `RUN_DIAGNOSTIC` on the device uses the last **transmitted** frame (including faulted telemetry) and returns `DIAGNOSTIC PASS` or `DIAGNOSTIC FAIL` consistent with `TelemetryValidator`.

## 6. Security performance benchmark (SEC-PERF)

| TC-ID | Description | Expected |
|-------|-------------|----------|
| PERF-SEC-01 | **`SecurityPerformanceBenchmarkTests.Security_crypto_benchmarks_print_means_and_enforce_SEC_PERF_001`** measures mean wall-clock time for **telemetry HMAC verify**, **signed TCP command verify** (includes per-iteration signing), and **secure-boot verify** over the committed **`firmware/`** bundle. | Console / test log reports three **mean ms** lines; **SEC-PERF-001** passes when **telemetry mean &lt; 5 ms** (unless `AERO_ENFORCE_SEC_PERF=0`). |
| PERF-SEC-02 | **`aerosecure_security_benchmark`** (CMake target under `AeroSecureBench.SecureFirmwareCore`) measures mean **JSON telemetry validation**, **JSON command validation**, **secure-boot verify**, and raw **HMAC** gen/val for the educational **`aerosecure::`** types. | Stdout prints labeled **mean ms** lines; stderr **WARNING** if telemetry mean exceeds **5 ms**; exit **2** when **`AERO_ENFORCE_SEC_PERF=1`** and over budget. **`ctest`** runs with **`AERO_ENFORCE_SEC_PERF=0`**. |

**How to run (.NET):** `dotnet test tests/AeroTestBench.Tests/AeroTestBench.Tests.csproj --filter "FullyQualifiedName~SecurityPerformanceBenchmarkTests" --logger "console;verbosity=detailed"` (or full solution test run).

**How to run (native):** `cmake --build build/cmake-unix --target aerosecure_security_benchmark -j` then `./build/cmake-unix/AeroSecureBench.SecureFirmwareCore/aerosecure_security_benchmark`, or `make aerosecure-bench` from the repo root. Background: [SECURITY_REALTIME_AND_BENCH.md](SECURITY_REALTIME_AND_BENCH.md).

**Example output (illustrative — varies by CPU):**

```text
Telemetry validation time: 0.42 ms
Command validation time: 0.31 ms
Secure boot verification time: 12.4 ms
```

**CI note:** set **`AERO_ENFORCE_SEC_PERF=0`** on hosts where mean telemetry verify can exceed **5 ms** so the test still **prints** metrics without failing the ceiling assert.

## 7. Security validation suite (SEC-V)

Portfolio **negative and positive** tests grouped in **`SecurityTestSuiteTests`** (run: `dotnet test --filter "FullyQualifiedName~SecurityTestSuiteTests"`).

| TC-ID | Scenario | Expected |
|-------|----------|----------|
| SEC-V-01 | **Valid signed telemetry** | `TryVerifyDatagram` succeeds; decoded frame matches signed payload. |
| SEC-V-02 | **Tampered telemetry** (corrupt MAC) | `BadMacOrWrongKey`. |
| SEC-V-03 | **Replayed telemetry** (strict monotonic per `deviceId`) | After **601** then **602**, re-accepting **601** fails `TryAcceptTelemetryForReplayPolicy`. |
| SEC-V-04 | **Expired signed TCP command** (stale `timestampUtc`) | `StaleTimestamp`. |
| SEC-V-05 | **Unknown signed TCP command** (valid HMAC, verb off allowlist) | `UnknownVerb`. |
| SEC-V-06 | **Corrupted firmware** (digest mismatch) | `SecureBootVerifier` denies; `DigestMismatch`. |
| SEC-V-07 | **Valid committed firmware bundle** | `VerifyBundle` allows. |

## 8. Future work

- Deterministic integration tests with fixed UDP ports and timeouts.  
- Property-based tests for codec and parser.  
- Broader performance characterization (telemetry rate, TCP fan-out) if required for narrative.
