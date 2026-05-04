# AeroTestBench — Software Requirements Specification (SRS)

| Field | Value |
|-------|--------|
| **Document title** | AeroTestBench Software Requirements Specification |
| **Product** | AeroTestBench — Simulated Drone Test Equipment System |
| **Audience** | Development, verification, portfolio review |
| **Normative language** | **Shall** / **shall not** denote mandatory requirements. **Should** denotes recommendation unless stated otherwise. |

## 1. Purpose and scope

### 1.1 Purpose

This specification defines the functional and non-functional requirements for **AeroTestBench**, a **simulated factory test-equipment software system** that communicates with a **simulated drone-like unit under test (UUT)**. The system is intended for **education and portfolio demonstration** of C#, object-oriented design, UDP/TCP networking, REST interfaces, diagnostics, logging, fault handling, and requirements-driven verification.

### 1.2 In scope

- UDP telemetry transport from the simulated device to the test station.  
- TCP command/response interface on the test station.  
- Pass/fail evaluation of telemetry against documented limits.  
- REST API exposure of telemetry, results, and status.  
- Event and error logging and persistence strategy (see logging requirements).  
- Simulated hardware fault injection and clearing.  
- Automated unit tests and traceability to this document.

### 1.3 Out of scope

- Real flight control, navigation, or mission management software.  
- Production certification (DO-178C, ISO 26262, etc.); this SRS uses similar *structure* but is **not** a certified artifact.  
- Authentication, authorization, and multi-tenant security for the REST API (may be added under separate change control).

### 1.4 System context

The logical system comprises at least:

1. **Simulated device** — generates telemetry and fault states.  
2. **Test station** — ingests telemetry, validates data, accepts operator/MES-style commands over TCP, runs diagnostics, coordinates faults.  
3. **REST API service** — read-oriented access for supervisors or factory systems.  
4. **Shared domain library** — common models, codecs, validation rules, and diagnostic definitions.

---

## 2. References and assumptions

### 2.1 References

- Project test plan: [TEST_PLAN.md](TEST_PLAN.md).  
- Traceability matrix: [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md).  
- Architecture sketches: [UML.md](UML.md).  
- AeroSecureBench security profile: [SECURITY_REQUIREMENTS.md](SECURITY_REQUIREMENTS.md).

### 2.2 Assumptions

- **A-01**: Deployment target is a general-purpose computer running **.NET 8** on Windows, Linux, or macOS unless otherwise specified.  
- **A-02**: Clocks are monotonic enough for 1 Hz telemetry scheduling in the simulator; wall-clock synchronization across processes is **not** required for baseline operation.  
- **A-03**: Network connectivity between components is reliable localhost unless fault-injection tests explicitly degrade the channel.

### 2.3 Definitions

| Term | Definition |
|------|------------|
| **UUT** | Unit under test; here, the simulated drone-like device. |
| **Telemetry frame** | One logical datagram payload carrying synchronized measurements and status for one sample instant. |
| **Diagnostic** | A defined test procedure that consumes telemetry and/or internal state and yields a pass/fail **test result**. |
| **Fault** | A simulated abnormal condition (sensor, power, motor, etc.) represented in telemetry and/or internal state until cleared. |

---

## 3. System requirements (SYS)

| ID | Priority | Requirement |
|----|----------|-------------|
| **SYS-001** | High | The system shall provide a **simulated factory test station** capable of interacting with a **simulated UUT** without physical avionics hardware. |
| **SYS-002** | High | The system shall be decomposable into **separate executables or services** (device simulator, test station, REST API) that may run concurrently on one host for integration demonstrations. |
| **SYS-003** | High | The test station shall **validate incoming telemetry** against documented **pass/fail thresholds** for each required telemetry field and shall classify each validation outcome as **pass**, **fail**, or **indeterminate** (e.g., missing or stale data) as defined in the validation ruleset. |
| **SYS-004** | Medium | Shared data types, codecs, validation rules, and diagnostic algorithms shall reside in a **single shared class library** referenced by simulator, test station, API, and automated tests to prevent specification drift. |
| **SYS-005** | Medium | The system shall target **.NET 8** and shall build with the **.NET 8 SDK** without reliance on preview language features. |

**Verification (SYS):** Architecture review against repository layout; successful `dotnet build` on .NET 8 SDK; traceability rows in [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md) for SYS items.

---

## 4. Network architecture (NET)

| ID | Priority | Requirement |
|----|----------|-------------|
| **NET-001** | High | The system shall use **IPv4 UDP** as the **normative transport** for telemetry from the simulated device to the test station unless superseded by an approved interface control document (ICD) revision. |
| **NET-002** | High | The system shall use **IPv4 TCP** as the **normative transport** for command and response traffic between test-station clients and the test station’s command server. |
| **NET-003** | Medium | All IP addresses and port numbers used for telemetry and commands shall be **configurable** via command-line arguments, configuration files, or environment variables documented in the user-facing README. |
| **NET-004** | Medium | The default configuration shall support **loopback** integration (e.g., `127.0.0.1`) so that a single developer machine can run simulator, station, and API together. |

**Verification (NET):** Configuration matrix in test plan; manual or automated integration checks with non-default ports.

---

## 5. UDP telemetry (UDP)

| ID | Priority | Requirement |
|----|----------|-------------|
| **UDP-001** | High | The simulated device shall transmit **exactly one telemetry frame per second** (nominal **1.0 Hz**) on average over any **60-second** observation window, with **instantaneous period** between consecutive frames in the range **0.95 s to 1.05 s** unless a documented test mode explicitly changes the rate. |
| **UDP-002** | High | Each telemetry frame shall be **machine-parseable** and shall include, at minimum, the following **logical fields** with **documented units** in the ICD (see §5.1): **timestamp** (UTC), **device ID**, **battery percentage** (%), **temperature** (°C), **altitude** (m, relative to a defined datum stated in the ICD), **speed** (m/s), **latitude** (decimal degrees), **longitude** (decimal degrees), **motor RPM** (rev/min), and **fault status** (enumerated; see FAULT requirements). |
| **UDP-003** | High | The test station shall **receive** telemetry datagrams over **UDP** on the configured bind address and port and shall maintain the **latest valid** telemetry sample for use by validation, diagnostics, and API projection. |
| **UDP-004** | High | The test station shall **reject** frames that fail schema, range, checksum/CRC (if specified in ICD), or version checks **without** terminating the receive path; each reject shall increment a **dropped-frame counter** and emit a **LOG**-level event (see LOG requirements). |
| **UDP-005** | Medium | The telemetry on-wire format shall carry an explicit **format version** token to allow backward-compatible evolution (e.g., `V1`, `V2`). |

### 5.1 Telemetry field specification (normative minimum)

The following table is the **minimum** semantic content of **UDP-002**. Concrete serialization (delimiter order, endianness, optional CRC) is defined in the **Interface Control Document** maintained alongside code (codec type and unit tests).

| Field | Type / range | Notes |
|--------|----------------|-------|
| Timestamp | UTC, ≤ 1 ms resolution recommended | Monotonic with respect to device simulation clock |
| Device ID | Non-empty string, ≤ 64 characters | Identifies simulated asset / serial |
| Battery % | 0–100 | State of charge representation for simulation |
| Temperature °C | −40 to +125 (simulation limits may be narrower) | Single representative junction/board sensor |
| Altitude m | IEEE-754 double; sensible band per scenario | Datum defined in ICD |
| Speed m/s | ≥ 0 | Ground or airspeed per ICD convention |
| Latitude ° | −90 to +90 | WGS-84 decimal degrees unless ICD states otherwise |
| Longitude ° | −180 to +180 | WGS-84 decimal degrees unless ICD states otherwise |
| Motor RPM | ≥ 0 | Representative main lift motor or aggregate per ICD |
| Fault status | Enumeration | See **FAULT-003** |

**Verification (UDP):** Unit tests on encode/decode round-trip and boundary rejection; timed capture test or instrumented test proving **UDP-001** rate; station logs showing receive and reject behavior.

---

## 6. TCP command interface (TCP)

| ID | Priority | Requirement |
|----|----------|-------------|
| **TCP-001** | High | The test station shall expose a **TCP command interface** (listening server unless ICD specifies outbound client mode) that accepts **line-oriented ASCII commands** terminated by **LF** or **CRLF**, with responses also line-oriented. |
| **TCP-002** | High | The command set shall include at minimum: **`START`**, **`STOP`**, **`STATUS`**, **`RESET_FAULTS`**, and **`RUN_DIAGNOSTIC`** (with parameters as defined in §6.1). Command verbs shall be **case-insensitive** unless a mode flag specifies strict parsing. |
| **TCP-003** | High | **`START`** shall transition the test station from **Idle** to an **Active testing** state in which telemetry validation and scheduled diagnostics are enabled per the test station state machine. |
| **TCP-004** | High | **`STOP`** shall transition the test station to a **safe stopped** state in which new diagnostics shall not start; behavior of in-flight diagnostics shall be defined as **run-to-completion** or **abort** in the ICD and implemented consistently. |
| **TCP-005** | High | **`STATUS`** shall return a **human-readable and machine-parseable** summary including at least: station state, last telemetry timestamp, last validation outcome, active fault flags, and dropped UDP frame count. |
| **TCP-006** | High | **`RESET_FAULTS`** shall clear **all simulated hardware faults** in the UUT model **and** reset fault latched state in the station such that subsequent telemetry reflects **no active fault** unless reinjected. |
| **TCP-007** | High | **`RUN_DIAGNOSTIC`** shall accept a **diagnostic identifier** argument, execute the corresponding diagnostic procedure against the latest valid telemetry (and other defined inputs), record a **test result**, and return **pass/fail** plus a short reason string. |
| **TCP-008** | Medium | For unknown verbs, malformed lines, or illegal arguments, the station shall respond with an **error code or prefix** documented in the ICD and shall not enter an undefined state. |

### 6.1 `RUN_DIAGNOSTIC` syntax (baseline)

Normative minimal form:

```text
RUN_DIAGNOSTIC <diagnostic_id>
```

Example: `RUN_DIAGNOSTIC PWR-001`. Additional parameters may be appended per ICD revision with backward compatibility rules.

**Verification (TCP):** Automated parser unit tests; manual or scripted TCP session covering every command; state machine review.

---

## 7. REST API (API)

| ID | Priority | Requirement |
|----|----------|-------------|
| **API-001** | High | The REST API shall expose a resource representing the **latest valid telemetry** (or a documented **404 / empty** response when no valid sample has been received yet). |
| **API-002** | High | The REST API shall expose **test results** (history or paginated list, or latest N results—behavior shall be documented and stable for clients). |
| **API-003** | High | The REST API shall expose **device status** aggregating at least: connection/health of data path, last telemetry age, validation summary, and active fault summary. |
| **API-004** | Medium | The REST API shall expose a **liveness or health** endpoint suitable for orchestration probes (e.g., `GET /health`). |
| **API-005** | Medium | All JSON field names shall follow a **consistent casing policy** (default: **camelCase**) documented for integrators. |
| **API-006** | Low | The API may expose **non-normative** demo or integration endpoints (e.g., manual telemetry injection) clearly labeled as such in documentation and **not** relied upon by production integrators without ICD update. |

**Verification (API):** Contract tests or manual `curl`/HTTP checks; documented OpenAPI or equivalent endpoint table (recommended future work).

---

## 8. Logging (LOG)

| ID | Priority | Requirement |
|----|----------|-------------|
| **LOG-001** | High | The system shall **log important lifecycle events** including at minimum: process start/stop, listener bind addresses and ports, `START`/`STOP` transitions, diagnostic start/end, and fault injection/clear events. |
| **LOG-002** | High | The system shall log **errors** with **exception type and message** (and stack trace at debug verbosity) for any uncaught exception in the test station or API service boundary handlers. |
| **LOG-003** | High | The system shall log each **test result** (identifier, pass/fail, timestamp, and summary text) in a **durable** medium (file, database, or structured log sink) configurable for the deployment; **console-only** logging may be used for early milestones **only if** explicitly documented as a limitation. |
| **LOG-004** | Medium | Log entries shall include **UTC timestamps** and **severity** (e.g., Information, Warning, Error). |

**Verification (LOG):** Review log output from scripted scenarios; unit tests for logging adapters where applicable.

---

## 9. Simulated faults (FAULT)

| ID | Priority | Requirement |
|----|----------|-------------|
| **FAULT-001** | High | The system shall support **simulated hardware faults** (minimum set: **over-temperature**, **low battery**, **motor derate / RPM anomaly**—exact list and parameters in ICD) injectable at runtime via **documented mechanisms** (TCP command, simulator flag, or API in demo mode). |
| **FAULT-002** | High | **Fault status** in telemetry shall reflect **active faults** using an enumerated encoding (e.g., `None`, `Warning`, `Critical`) or a **bitmask** documented in the ICD; the encoding shall be consistent across UDP decode, TCP `STATUS`, and REST **device status**. |
| **FAULT-003** | High | **`RESET_FAULTS`** (see **TCP-006**) shall clear simulated faults such that telemetry **fault status** returns to the **no fault** state and latched station alarms tied to faults are cleared. |
| **FAULT-004** | Medium | When a fault is active, the test station validation rules may classify telemetry as **fail** or **indeterminate** per documented rules; those rules shall be implemented in the shared library and covered by **TEST** requirements. |

**Verification (FAULT):** Fault-injection scenarios in test plan; automated tests for fault encoding and reset behavior where deterministic.

---

## 10. Verification and automated tests (TEST)

| ID | Priority | Requirement |
|----|----------|-------------|
| **TEST-001** | High | The system shall include **automated unit tests** (xUnit or successor) exercising at minimum: telemetry codec(s), command parsing, threshold validation, fault state transitions, and diagnostic evaluation for representative cases. |
| **TEST-002** | High | Each requirement ID in this SRS shall be **traceable** to one or more verification methods (unit test, integration test, inspection, demonstration) in the **traceability matrix**, and the matrix shall be updated when requirements or tests change. |
| **TEST-003** | Medium | Integration tests **should** cover UDP send/receive and TCP command sessions using **loopback** and **ephemeral ports** where practical to avoid port collisions in CI. |

**Verification (TEST):** Continuous or manual execution of `dotnet test` with zero failing tests on the reference SDK; matrix review.

---

## 11. Documentation deliverables (SYS)

These implement stakeholder expectations for engineering rigor and align with **SYS-001** / portfolio goals.

| ID | Priority | Requirement |
|----|----------|-------------|
| **SYS-006** | High | The project documentation shall include **UML or UML-equivalent architecture diagrams** (Mermaid permitted) showing major components and data flows, maintained under [UML.md](UML.md) or successor. |
| **SYS-007** | High | The project documentation shall include a **traceability matrix** linking SRS requirement IDs to tests and, where helpful, to primary implementation modules, maintained under [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md). |

---

## 12. Mapping to software test equipment engineering

AeroTestBench is structured to mirror **industrial automated test equipment (ATE)** and **manufacturing test software** practice, not avionics application logic.

| Engineering concept | How AeroTestBench represents it |
|----------------------|----------------------------------|
| **UUT / instrument separation** | Simulated **device** process versus **test station** process; clear protocol boundary. |
| **Instrument I/O** | **UDP telemetry** as high-rate, connectionless measurement traffic; **TCP** as session-oriented **operator/MES** control. |
| **Limits file / test limits** | Centralized validation thresholds and diagnostic rules in a **shared library**, analogous to limits shared across sequencer, UI, and reporting. |
| **Sequencer / state machine** | `START` / `STOP` / `STATUS` semantics and diagnostic execution (**RUN_DIAGNOSTIC**) model a simple **test executive**. |
| **DUT fault insertion** | **FAULT** requirements and `RESET_FAULTS` mimic **fault buses** or **injectors** used in hardware-in-the-loop benches. |
| **MES / factory visibility** | **REST API** exposes telemetry, results, and status—similar to **yield servers**, **shop-floor dashboards**, or **quality data APIs**. |
| **V&V discipline** | **SRS + test plan + traceability** mirrors how regulated or high-reliability programs reduce **specification drift** and demonstrate **intended use**. |

This mapping is intentional: reviewers can discuss **protocol design**, **determinism**, **failure modes**, and **verification strategy** in vocabulary familiar to **test equipment** and **embedded manufacturing software** roles.

---

## 13. Security performance (SEC-PERF)

Simulated **cryptography and parsing** add **deterministic CPU cost** on hot paths (UDP ingest, TCP command accept, bootloader-style image checks). The following requirement bounds **telemetry authentication** latency so the portfolio can discuss **real-time implications** of security features without claiming product certification.

| ID | Priority | Requirement |
|----|----------|-------------|
| **SEC-PERF-001** | Medium | **Telemetry authentication** (verify one **signed UDP telemetry** envelope: JSON parse, inner payload parse, **HMAC-SHA256** verify, and related field checks as implemented in **`AuthenticatedTelemetryWire.TryVerifyDatagram`**) shall complete in **under 5 ms** **mean wall-clock time per datagram** when measured by the repository’s **`SecurityPerformanceBenchmarkTests`** micro-benchmark on a **reference developer workstation** (see [TEST_PLAN.md](TEST_PLAN.md) §6). |

**Rationale:** Factory-style benches often budget **milliseconds per sample** for acquisition + limits + safety checks; authentication must stay **bounded** so schedulers and DAQ loops remain predictable.

**Verification (SEC-PERF):** Automated assertion in **`SecurityPerformanceBenchmarkTests`** (xUnit); optional `AERO_ENFORCE_SEC_PERF=0` to print metrics without enforcing the ceiling on constrained CI hosts. The native **`aerosecure_security_benchmark`** (C++ / CMake) applies the **same 5 ms telemetry mean** warning and optional **`AERO_ENFORCE_SEC_PERF=1`** exit (see [SECURITY_REALTIME_AND_BENCH.md](SECURITY_REALTIME_AND_BENCH.md)). Command-line and secure-boot means from the benchmarks are **informational** for the C# SRS path but support interview discussion of **relative cost** (symmetric crypto vs **RSA** verify).

---

## 14. Revision history

| Version | Date | Author / role | Description |
|---------|------|---------------|-------------|
| 0.1 | 2026-04-30 | Project | Initial informal requirements. |
| 1.0 | 2026-04-30 | Project | Formal SRS with SYS/NET/UDP/TCP/API/TEST/LOG/FAULT/DOC IDs; telemetry field set; TCP command set; logging and fault semantics; test-equipment mapping section. |
| 1.1 | 2026-04-30 | Project | **SEC-PERF-001** — telemetry authentication mean latency ceiling (portfolio real-time / security trade-off). |

---

## 15. Approval (optional template)

| Role | Name | Signature / date |
|------|------|-------------------|
| Author | | |
| Technical reviewer | | |
