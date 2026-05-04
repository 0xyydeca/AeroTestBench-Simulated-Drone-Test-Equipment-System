# AeroSecureBench — Security requirements (portfolio extension)

| Field | Value |
|-------|-------|
| **Document title** | AeroSecureBench Security Requirements |
| **Product** | **AeroSecureBench** — a **security-focused profile** of [AeroTestBench](../README.md): same repository and code paths, with requirements phrased for **embedded software security** discussions relevant to **aerospace and defense** *vocabulary* (this is **not** a certified security artifact). |
| **Normative language** | **Shall** / **shall not** denote mandatory requirements for this profile. |
| **Related documents** | [REQUIREMENTS.md](REQUIREMENTS.md) (system SRS), [SECURITY_ARCHITECTURE.md](SECURITY_ARCHITECTURE.md) (diagrams + threat table), [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md), [TEST_PLAN.md](TEST_PLAN.md) §7 (security suite), [INTERVIEW_NOTES.md](INTERVIEW_NOTES.md) |

**Purpose:** AeroSecureBench names the **simulation** of embedded-style controls—**integrity**, **authenticity**, **freshness**, **replay resistance**, **command policy**, **secure boot**, **real-time budgets**, and **automated proof**—so reviewers can map the repo to **security-oriented embedded software engineering** without conflating it with flight software certification.

---

## SEC-001 — UDP telemetry message authentication (HMAC-SHA256)

**Priority:** High  

The simulated device **shall** transmit UDP telemetry using **message authentication** based on **HMAC-SHA256** over a **normative canonical binding** that includes packet identity, ordering, time binding, and the exact inner payload octets, so that **integrity** and **authenticity** of each datagram can be verified before trust is placed in its contents.

**Rationale (aerospace / defense framing):** High-rate measurement traffic on factory or field buses is often **unauthenticated by default**; adding a **cryptographic MAC** is a standard pattern for **tamper detection** and **spoof resistance** on paths that are not inherently confidential.

**Implementation pointer:** `AuthenticatedTelemetryWire`, schema `aerobench.auth.v1`.

---

## SEC-002 — Telemetry packet contents (identity, time, order, payload, tag)

**Priority:** High  

Each authenticated telemetry envelope **shall** include at minimum:

1. **Device ID** (logical source identity, carried in the inner payload and consistent with the envelope **sequence** binding).  
2. **Timestamp** (UTC, bound into the MAC input as **Unix epoch milliseconds** alongside the canonical prefix).  
3. **Sequence number** (monotonic logical counter per device policy; carried in the envelope and **shall** match the inner payload **sequence**).  
4. **Payload** (the inner telemetry JSON octets exactly as hashed).  
5. **Authentication tag** (HMAC output, Base64-encoded in the envelope).

**Rationale:** Embedded security designs routinely **bind** measurements to **who**, **when**, and **which message instance** before higher-level safety or mission logic consumes data.

**Implementation pointer:** `TelemetryFrame`, `AuthenticatedTelemetryWire.CreateSignedDatagram` / `TryVerifyDatagram`.

---

## SEC-TEL-001 — Receiver rejection of invalid telemetry authentication

**Priority:** High  

The telemetry receiver path **shall** **reject** (not pass to limit-checking or storage as valid authenticated telemetry) any UDP datagram that fails **schema**, **algorithm**, **MAC verification**, **inner payload parse**, or **sequence metadata mismatch** between envelope and inner frame, and **shall** count or log such rejects without terminating the receive loop.

**Rationale:** **Fail-safe ingestion**—bad MACs must not become “weakly trusted” measurements.

**Implementation pointer:** `UdpTelemetryReceiver`, `TelemetryTransport.TryDecodeUdpDatagram`, `AuthenticatedTelemetryWire.TryVerifyDatagram`.

---

## SEC-REPLAY-001 — Replay rejection using sequence checks

**Priority:** High  

After successful authentication of a telemetry frame, the receiver **shall** enforce **strict monotonic sequence acceptance per `deviceId`**: a frame **shall** be rejected when its **sequence** is **less than or equal to** the last accepted sequence for that **device ID** (duplicate or stale replay).

**Rationale:** **Replay** of valid authenticated datagrams is a classic threat when UDP lacks intrinsic ordering; sequence **high-water marks** are a simple **embedded-style** countermeasure (with documented limits vs reordering).

**Implementation pointer:** `TestEquipmentController.TryAcceptTelemetryForReplayPolicy`, `UdpTelemetryReceiver`.

---

## SEC-CMD-001 — TCP signed commands: allowlist, freshness fields, and rejection policy

**Priority:** High  

The simulated secure TCP command path **shall** satisfy all of the following:

1. **Allowlist:** The device **shall** accept only command lines whose first whitespace-delimited token is on a **fixed verb allowlist** after successful envelope checks.  
2. **Fields:** Each signed command **shall** include **monotonic sequence**, **UTC timestamp**, **command line**, and **HMAC-SHA256** tag over a canonical **`CMDv1|…`** binding.  
3. **Rejection:** The device **shall** reject **malformed** envelopes, **bad MAC / wrong key**, **stale or future timestamps** outside configured skew, **non-monotonic or replayed sequence** for the session, and **unknown verbs** (including correctly MAC’d but disallowed verbs).

**Rationale:** **Command injection** resistance in embedded systems often combines **static policy** (allowlist) with **freshness** and **session context** (sequence) under a MAC.

**Implementation pointer:** `SecureCommandWire`, `SecureCommandAllowlist`, `TcpSecureCommandSession`, `TcpCommandServer`.

---

## SEC-BOOT-001 — Simulated secure boot (measure then trust)

**Priority:** Medium  

The system **shall** provide a **simulated secure boot** path that **measures** the firmware image with **SHA-256**, verifies the manifest’s claimed digest, and verifies an **RSA PKCS#1 v1.5 with SHA-256** signature over a **canonical manifest signing string** using an **OEM trust anchor** (public key PEM), **before** treating the image as **trusted** for the simulated boot decision.

**Rationale:** **Chain of trust** and **code identity** are central to aerospace/defense boot narratives; this repo models the **cryptographic story** without claiming silicon ROM or fuse programming.

**Implementation pointer:** `SecureBootVerifier`, `firmware/`, `AeroTestBench.SecureBootSimulator`. Native OOP simulation: **`src/AeroSecureBench.SecureFirmwareCore/`** (`aerosecure::SecureBootVerifier`).

---

## SEC-PERF-001 — Real-time performance budget for telemetry authentication

**Priority:** Medium  

Telemetry **authentication** (verify one signed UDP envelope on the **reference implementation path**) **shall** complete within a **defined mean wall-clock budget** of **under 5 milliseconds per datagram** when measured by **`SecurityPerformanceBenchmarkTests`**, so that security features remain **compatible with bounded real-time** ingest assumptions.

**Rationale:** Security must be **budgeted** like any ISR or DAQ task; explicit numbers support **schedulability** discussions.

**Normative cross-reference:** Also recorded in [REQUIREMENTS.md](REQUIREMENTS.md) §13 (SEC-PERF).

**Implementation pointer:** `SecurityPerformanceBenchmarkTests`, `AuthenticatedTelemetryWire.TryVerifyDatagram`; native teaching analogue **`aerosecure_security_benchmark`** / `SecureTelemetryValidator` ([SECURITY_REALTIME_AND_BENCH.md](SECURITY_REALTIME_AND_BENCH.md)).

---

## SEC-TEST-001 — Automated security validation tests

**Priority:** High  

The project **shall** maintain **automated tests** that demonstrate **positive** and **negative** security outcomes for:

- Valid authenticated telemetry accepted;  
- Tampered telemetry rejected;  
- Replayed telemetry sequence rejected;  
- Expired (stale) signed commands rejected;  
- Unknown (off-allowlist) signed commands rejected;  
- Corrupted firmware rejected;  
- Valid firmware bundle accepted.

**Rationale:** **Verification** is how security engineering earns **maturity** claims; tests are the portable evidence for interviews and regressions.

**Implementation pointer:** `SecurityTestSuiteTests`; [TEST_PLAN.md](TEST_PLAN.md) §7 (SEC-V).

---

## SEC-003 — Implementation integrity (constant-time MAC / ordering of checks)

**Priority:** Medium  

The telemetry authentication implementation **shall** compare **HMAC tags** to computed values using **constant-time** comparison to reduce **timing side-channel** risk in the simulated verifier.  

When the test station is configured for **authenticated-only** UDP ingress, the pipeline **shall** **reject** unauthenticated or failing samples **before** those samples are treated as trusted inputs to **limit checking** or result recording.

**Rationale:** Embedded security code often specifies **side-channel awareness** and **fail-fast ordering** (“authenticate, then act”).

**Implementation pointer:** `AuthenticatedTelemetryWire.TryVerifyDatagram`; `TelemetryUdpIngressOptions`, `UdpTelemetryReceiver`.

---

## Traceability snapshot (AeroSecureBench IDs → repo artifacts)

| ID | Primary verification |
|----|------------------------|
| SEC-001 | `AuthenticatedTelemetryWireTests`; `SecurityTestSuiteTests` |
| SEC-002 | `AuthenticatedTelemetryWireTests`; `SecurityTestSuiteTests` |
| SEC-003 | `AuthenticatedTelemetryWireTests` (MAC path); `TelemetryTransport` / ingest options |
| SEC-TEL-001 | `AuthenticatedTelemetryWireTests`; `TelemetryTransport`; `SecurityTestSuiteTests` |
| SEC-REPLAY-001 | `TestEquipmentControllerReplayTests`; `SecurityTestSuiteTests` |
| SEC-CMD-001 | `SecureTcpCommandTests`; `SecurityTestSuiteTests`; `TcpSecureCommandSession` |
| SEC-BOOT-001 | `SecureBootVerifierTests`; `SecurityTestSuiteTests` |
| SEC-PERF-001 | `SecurityPerformanceBenchmarkTests` |
| SEC-TEST-001 | `SecurityTestSuiteTests`; [TEST_PLAN.md](TEST_PLAN.md) §7 |

**Simulation honesty (portfolio):** centralized crypto in **`AeroTestBench.Core.Security`**, **demo PSKs** in `TelemetrySecurityConstants`, and explicit README / interview caveats—**not** a separate SEC-ID, but required context for AeroSecureBench claims.

Full matrix rows live in [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md) (UDP/TCP/SB/SEC-V/SEC-PERF entries).

---

## How this maps to embedded software security engineering

| Embedded / A&D security theme | How AeroSecureBench represents it |
|------------------------------|-------------------------------------|
| **Boot integrity** | **SEC-BOOT-001**: measure firmware, verify digest + **RSA** signature vs trust anchor (simulated bootloader). |
| **Secure communications** | **SEC-001**, **SEC-002**, **SEC-TEL-001**: **MAC**’d telemetry with explicit **binding fields**; reject bad MACs before use. |
| **Replay and freshness** | **SEC-REPLAY-001**, **SEC-CMD-001**: **sequence** and **timestamp** policies reduce replay and stale-command windows. |
| **Least privilege / command policy** | **SEC-CMD-001**: **allowlist** verbs—**policy** layered after cryptography. |
| **Real-time coexistence** | **SEC-PERF-001**: security work is **time-bounded** on the hot path. |
| **Verification & maturity** | **SEC-TEST-001**: **automated** evidence for positive/negative cases; README and interview notes document **demo key** limitations. |
| **Side channels & ordering** | **SEC-003**: **constant-time** MAC compare and **authenticate-before-limits** ordering on authenticated-only ingress. |

This mapping is **intentional vocabulary** for interviews: you can discuss **threats**, **controls**, **trade-offs**, and **V&V** the same way embedded security teams do—while stating clearly that **AeroSecureBench** is a **structured simulation** inside a learning repository, not a replacement for program-specific **security requirements**, **key management**, or **certification evidence**.

---

## Revision history

| Version | Date | Description |
|---------|------|-------------|
| 1.0 | 2026-04-30 | Initial AeroSecureBench security requirements (SEC-* IDs aligned with implementation). |
