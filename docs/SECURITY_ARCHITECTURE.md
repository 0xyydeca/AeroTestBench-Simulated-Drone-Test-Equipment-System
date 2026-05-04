# Security architecture (portfolio / educational)

| Field | Value |
|-------|-------|
| **Audience** | Engineers learning **embedded-style** security patterns in a **simulated** lab bench context. |
| **Scope** | **Defensive** description only: this is **not** a certified threat analysis, formal **TLS** design, or product **security target**. |
| **Related** | [SECURITY_REQUIREMENTS.md](SECURITY_REQUIREMENTS.md), [SECURITY_REALTIME_AND_BENCH.md](SECURITY_REALTIME_AND_BENCH.md), [SECURE_BOOT_SIMPLE.md](SECURE_BOOT_SIMPLE.md), [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md) |

This document uses **Mermaid** diagrams you can preview in GitHub, VS Code, or any Markdown viewer with Mermaid support. It explains **how the portfolio ties cryptography, policy, and state together** so that obviously bad inputs are dropped **before** they influence displays, logs, or simulated control paths.

**Two implementation tracks (same ideas, different wire shapes):**

- **Product / C# path:** UDP **`aerobench.auth.v1`** telemetry and TCP **`aerobench.cmd.v1`** commands (`AuthenticatedTelemetryWire`, `SecureCommandWire`, device TCP session).
- **Native teaching path:** **`SecureFirmwareCore`** C ABI with the **same** canonical **`AUTHv1` / `CMDv1`** strings; optional **AeroSecureBench** C++ library with **flat JSON + HMAC** for classroom-style reading.

---

## 1. Secure telemetry flow

```mermaid
flowchart LR
  subgraph Sender["Sender (simulated device / generator)"]
    A[Inner telemetry JSON\n(deviceId, sequence, sensors…)]
    B[Build canonical bytes\nAUTHv1 + packetId + seq + ts_ms + payload]
    C[HMAC-SHA256\nwith shared demo key]
    D[Envelope JSON\naerobench.auth.v1 + mac]
  end
  subgraph Receiver["Receiver (bench / API ingress)"]
    E[Parse envelope + inner JSON]
    F{MAC valid?}
    G{Timestamp\nwithin skew?}
    H{Sequence > last\nfor deviceId?}
    I[Accept → limits / storage]
    J[Reject + count / log]
  end
  A --> B --> C --> D
  D --> E --> F
  F -->|no| J
  F -->|yes| G
  G -->|no| J
  G -->|yes| H
  H -->|no| J
  H -->|yes| I
```

**In simple terms:** the sender **freezes** the important fields (who, which packet, when, what was measured) into a short byte string, mixes in a **secret key** with HMAC, and ships the result as a **tag** next to the payload. The receiver **recomputes** the tag with the same key. If a wire fault or an attacker **changes any protected byte**, the tag will **not match** — so the receiver can **drop** the datagram before it pollutes charts or safety checks. **Time** and **sequence** checks add **freshness** and basic **replay** resistance on top of the MAC.

---

## 2. Secure command flow

```mermaid
flowchart TD
  subgraph Client["Client (test station / API)"]
    U[Logical verb e.g. STATUS]
    V[Canonical CMDv1\nsequence + unix_ms + commandLine]
    W[HMAC-SHA256]
    X[Signed JSON line\naerobench.cmd.v1]
  end
  subgraph Device["Device simulator (TCP)"]
    P[Parse JSON envelope]
    Q{Verb on\nallowlist?}
    R{MAC valid?}
    S{Clock skew\nOK?}
    T{Sequence\nmonotonic?}
    Y[Execute allowlisted handler]
    Z[ERROR … response]
  end
  U --> V --> W --> X
  X --> P --> Q
  Q -->|no| Z
  Q -->|yes| R
  R -->|no| Z
  R -->|yes| S
  S -->|no| Z
  S -->|yes| T
  T -->|no| Z
  T -->|yes| Y
```

**In simple terms:** even if someone knows how to **speak TCP**, they still have to present a **line the device is willing to parse**, with a **MAC** that proves the line was produced with the **session key**, inside a **time window**, with a **rising sequence number**. The **allowlist** is deliberate **defense in depth**: cryptography proves **integrity** of bytes, while policy says **which verbs exist** in this firmware build — unknown verbs are **rejected** even if a MAC were somehow present.

---

## 3. Replay protection logic

```mermaid
flowchart TD
  subgraph TelemetryReplay["Telemetry — per deviceId"]
    T1[Incoming authenticated frame]
    T2{seq > last_seq[deviceId]?}
    T3[Update last_seq := seq\nAccept]
    T4[Reject replay / stale order]
  end
  subgraph CommandReplay["Commands — per TCP session"]
    C1[Incoming signed command]
    C2{seq > cmd_last?}
    C3[Update cmd_last := seq\nAccept]
    C4[Reject replay / non-monotonic]
  end
  T1 --> T2
  T2 -->|yes| T3
  T2 -->|no| T4
  C1 --> C2
  C2 -->|yes| C3
  C2 -->|no| C4
```

**In simple terms:** a **replay attack** re-sends an **old but valid** message. Cryptography alone cannot always tell “first use” from “tenth use” of the **same bytes**. A **sequence high-water mark** is a simple teaching pattern: “I already processed **N**; I will not accept **≤ N** again for this **device** (telemetry) or this **session** (commands).” **Trade-off:** strict monotonic acceptance **rejects reordering** on lossy networks — real systems sometimes use **windows** or **nonces**; this repo keeps a **strict** policy to make failures obvious for demos.

---

## 4. Secure boot verification flow

```mermaid
flowchart LR
  subgraph Artifacts["On disk (demo bundle)"]
    FB[firmware.bin]
    MJ[manifest.json\nsha256_hash + signature…]
    PK[trusted_pubkey.pem]
  end
  subgraph Verifier["Verifier (CLI / library)"]
    H[SHA-256\nover firmware bytes]
    D{Digest ==\nmanifest hash?}
    S[Build canonical signing string\nversion + file + hash + build_timestamp]
    R{RSA verify\nPKCS#1 SHA-256}
    OK[Boot allowed\n(simulated)]
    BAD[Boot denied]
  end
  FB --> H --> D
  MJ --> S
  PK --> R
  D -->|no| BAD
  D -->|yes| R
  S --> R
  R -->|no| BAD
  R -->|yes| OK
```

**In simple terms:** the **manifest** is a small, **signed** description of what the **firmware file** should be. The verifier **hashes** the actual file and compares it to the manifest. Then it checks that a **publisher key** you trust **signed** the manifest fields. If someone **edits the binary** or **edits the manifest** without re-signing, **either** the **hash** or the **signature** check fails — so the tool can **refuse** the simulated “execute firmware” handoff.

---

## Threat model (educational)

This table is **illustrative** for interviews and teaching. It does **not** claim completeness (no network attacker model, no key provisioning lifecycle, no side-channel analysis).

| Threat | Example | Mitigation (portfolio) | Test case |
|--------|---------|------------------------|-----------|
| **Telemetry tampering** | Flip a byte in the inner JSON or MAC field on the wire. | **HMAC-SHA256** over canonical **`AUTHv1|…|payload`**: any change breaks the tag before limits run. | `SecurityTestSuiteTests` (**SEC-V-02**); **`tools/security_test_harness.py`** (step **2**, tampered telemetry); C++ crypto / telemetry validator tests. |
| **Replay attack** | Record a valid datagram or command and send it again. | **Strict monotonic `sequence` per `deviceId`** after MAC (telemetry); **monotonic command `sequence` per TCP session** after MAC. | `SecurityTestSuiteTests` (**SEC-V-03**); **`security_test_harness.py`** (steps **3** telemetry replay, **8** command replay); `aerosecure_replay_tests`. |
| **Unauthorized command** | Send `EVIL_UNKNOWN_VERB` even with a syntactically valid envelope. | **Verb allowlist** + **HMAC** + **session key** + **skew** + **sequence** — unknown verbs never reach execution. | `SecurityTestSuiteTests` (**SEC-V-05**); **`security_test_harness.py`** (step **6**); `aerosecure_command_validator_tests`. |
| **Malformed input** | Truncate JSON, wrong schema, missing fields, garbage UTF-8. | **Strict JSON parse** and schema checks → **reject** with structured errors / counts (`SFC_ERR_PARSE` / `SFC_ERR_SCHEMA` on native path). | `AuthenticatedTelemetryWireTests`, `UdpTelemetryReceiver` / ingress negatives; C++ `SecureTelemetryValidator` / `SecureCommandValidator`; native **`sfc_verify_*`** with corrupt buffers. |
| **Firmware modification** | Patch `firmware.bin` bytes so the hash no longer matches `manifest.json`. | **SHA-256 digest** of image compared to manifest **before** signature check. | `SecurityTestSuiteTests` (**SEC-V-06**); `SecureBootVerifierTests.Tampered_firmware_fails_digest_check`; **`security_test_harness.py`** (step **9**); `aerosecure_secure_boot_tests` (digest mismatch). |
| **Expired command** (stale timestamp) | Send a correctly MAC’d command whose **`timestampUtc`** is outside the configured skew window. | **Clock skew** check on command timestamp after MAC, before execution. | `SecurityTestSuiteTests` (**SEC-V-04**); C++ command validator stale path; **`security_test_harness.py`** step **4** exercises **stale telemetry** timestamp (same skew idea on the native verifier). |
| **Invalid signature** (secure boot) | Change a field inside the **signed** canonical string (e.g. manifest `version`) without re-signing; digest still matches image. | **RSA PKCS#1 SHA-256** over the **exact** canonical signing string; trust anchor **`trusted_pubkey.pem`**. | `aerosecure_secure_boot_tests` (“Modified manifest” → `BootSignatureInvalid`); native **`sfc_verify_secure_boot`** returns **`SFC_ERR_BOOT_SIGNATURE`** (12); **`security_test_harness.py`** step **10** covers **valid** bundle (round-trip confidence). |

---

## How to use this document

- Pair it with **[SECURITY_REQUIREMENTS.md](SECURITY_REQUIREMENTS.md)** for **IDs** and normative wording.
- Pair diagrams **1–2** with **`AuthenticatedTelemetryWire`** / **`SecureCommandWire`** source when explaining the **C#** path, or **`sfc_verify_*`** when explaining the **ctypes** harness.
- Pair diagram **4** with **`tools/generate_firmware_manifest.py`** and **`docs/SECURE_BOOT_SIMPLE.md`** when explaining **regeneration** and **trust anchors**.

When presenting defensively: emphasize **simulation limits** (demo keys in repo, no hardware root-of-trust, no formal **Common Criteria** evaluation) and treat numbers such as **SEC-PERF-001** as **engineering discussion aids**, not certificates.
