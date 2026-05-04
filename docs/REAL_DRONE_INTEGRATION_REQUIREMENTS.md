# Real drone integration — engineering requirements

| Field | Value |
|-------|-------|
| **Document title** | KY UFO / F2000–class WiFi streaming drone — integration requirements |
| **Product context** | **AeroTestBench** + optional **`AeroTestBench.RealDrone`** observation path |
| **Normative language** | **Shall** / **shall not** denote mandatory requirements for this integration track. **Should** denotes recommendation. |
| **Audience** | Software, test, and systems engineers learning **hardware/software integration**, **test instrumentation**, **validation**, and **modeling & simulation comparison** — **not** operational flight certification. |
| **Related** | [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md), [TECHNICAL_BRIEFING.md](TECHNICAL_BRIEFING.md), [MODELING_REQUIREMENTS.md](MODELING_REQUIREMENTS.md) |

---

## 0. Purpose and learning scope

### REAL-001 — Purpose (learning, instrumentation, validation, M&S)

**Priority:** High  

The **real drone integration** shall exist to support **learning** and **portfolio-grade** engineering in four areas:

1. **Hardware / software integration** — connecting bench software workflows to **real-world sensors** (here: **video streams** and recordings) without pretending the bench is the autopilot.
2. **Test instrumentation** — measuring **stream health** (timing, dropouts, resolution) the same way industrial ATE measures **signal integrity** on a bus: **observe**, **log**, **compare**.
3. **Validation** — checking that **observed behavior** (e.g. stable frame cadence under WiFi conditions) meets **stated criteria** before drawing conclusions about simulation fidelity.
4. **Modeling & simulation comparison** — juxtaposing **simulated** `TelemetryFrame` timelines from **AeroTestBench** / **AeroSimBench** with **real stream–derived** metrics to discuss **assumptions**, **limitations**, and **what would need a richer model** next.

The integration **shall not** claim to certify the drone, the mobile app, or regulatory airworthiness. It **shall** remain **civilian** and **non–flight-control** in scope (see **REAL-SAFETY-001**).

---

## 1. Recorded media ingestion

### REAL-VIDEO-001 — Recorded video from the KY UFO mobile app

**Priority:** High  

The system **shall** support **importing recorded video** that the operator captured lawfully using the **KY UFO** (or F2000-class) **mobile app** (or equivalent screen/camera recordings the operator owns).

**Notes:**

- Implementation **may** rely on **standard tools** (e.g. **FFmpeg**) to decode or **down-sample** video to a frame sequence on disk; the bench **shall not** require reverse-engineering of the app binary.
- File formats **should** follow what the app exports (often MP4/MOV); exact containers **should** be documented in **REAL-DOC-001** for beginners.

---

## 2. Live network observation (optional)

### REAL-STREAM-001 — Optional live stream probing on drone WiFi

**Priority:** Medium  

When the **computer** is **joined to the drone’s own Wi‑Fi hotspot** (e.g. vendor-style **FLOW-…** SSIDs) **and** the operator has permission to use that network, the system **shall** support **optional live stream probing** (e.g. metadata discovery via **ffprobe** against a user-supplied **URL**).

**Notes:**

- Probing **shall** default to **read-only** operations (no sustained proprietary protocol “hacking”).
- The system **should** time-bound probes and surface **clear errors** when URLs are unreachable or unsupported.

---

## 3. Safety and ethics (hard constraints)

### REAL-SAFETY-001 — No autonomous control; no firmware modification

**Priority:** High (non-negotiable)  

The system **shall not** attempt **autonomous flight control** of the real drone (no takeoff/land/motor/arm commands from AeroTestBench).  

The system **shall not** **modify**, **flash**, **patch**, or **reverse-engineer** drone **firmware** or the vendor **mobile app**.

**Notes:**

- Treat the aircraft as an **external observation source** only.
- Bench-side automation **shall** be limited to **ingest, measure, log, and compare** per **REAL-METRIC-001**, **REAL-TELEM-001**, **REAL-VALIDATION-001**, and **REAL-LOG-001**.

---

## 4. Stream measurement and dropout detection

### REAL-METRIC-001 — Frame rate, dropout estimates, duration, resolution, timestamps

**Priority:** High  

For each analyzed recording or probed stream session, the system **shall** calculate and retain at minimum:

- **Video frame rate** (estimated from frame / sample timing where full decode is not used, or from container metadata when available).
- **Dropped-frame estimates** derived from **inter-frame gaps** versus a **nominal cadence** (see thresholding below).
- **Stream duration** (wall-clock analysis duration and/or container duration when available).
- **Resolution** (width × height) when discoverable without violating **REAL-SAFETY-001**.
- **Frame timestamps** — at minimum **UTC wall-clock receive time** per frame in software; **should** also capture **media timestamps** when the pipeline exposes them.

The system **shall** **detect stream dropouts** when **frame gaps exceed a configurable threshold** (operator-tunable multiplier and/or absolute milliseconds), and **shall** flag suspected dropout events in analysis output.

**Notes:**

- “Dropped frame” here means **bench-observed** loss of expected cadence, not necessarily the drone’s internal encoder statistics.
- Current implementation reference: `StreamQualityAnalyzer`, `StreamQualitySample`, `StreamQualityReport` in **`AeroTestBench.RealDrone`**.

---

## 5. Telemetry-shaped observation objects

### REAL-TELEM-001 — RealDroneTelemetry objects

**Priority:** High  

The system **shall** convert **stream quality metrics** into **`RealDroneTelemetry`** objects suitable for logging and comparison.

**Definition (for this document):**  

**`RealDroneTelemetry`** denotes the **observation telemetry shape** the bench uses for real-drone streams. The reference implementation **maps** these to **`TelemetryFrame`** (see `StreamMetricsTelemetryMapper`) so existing APIs can **log** and **plot** one familiar type; **unknown physics fields** **shall** be **documented as placeholders**, and any **dimensional reuse** (e.g. carrying **rolling FPS** in a field nominally named for speed) **shall** be **called out in documentation** so results are not misread as true airspeed or GNSS.

---

## 6. Validation and comparison

### REAL-VALIDATION-001 — Simulated vs real stream behavior comparison

**Priority:** Medium  

The system **shall** allow **comparison** between **simulated** telemetry timelines (e.g. `TelemetryFrame` from **AeroTestBench** device simulator or related sources) and **real drone stream** behavior (metrics from **REAL-METRIC-001** / **`RealDroneTelemetry`**).

**Notes:**

- Comparisons **shall** be framed as **timing / cadence / dropout** alignment unless and until a validated sensor fusion model exists.
- Current implementation reference: `SimVsRealComparisonBuilder`, `SimVsRealComparisonSummary`.

---

## 7. Reporting

### REAL-LOG-001 — CSV logging of analysis results

**Priority:** Medium  

The system **shall** support **logging real-drone analysis results to CSV** (or equivalent row-oriented export) for spreadsheet / Python workflows, including at minimum: session id, source path/URL, duration, mean/percentile inter-frame gaps, dropout counts, resolution (if known), and mapped telemetry fields as columns.

**Notes:**

- CSV schemas **should** be **versioned** (header row with stable column names).
- PII / location data **should not** be logged unless explicitly enabled by the operator under local policy.

---

## 8. Operator documentation

### REAL-DOC-001 — Beginner-friendly safe connection guide

**Priority:** High  

The system **shall** include **beginner-friendly documentation** describing **how to connect the drone safely** for **observation-only** workflows, including at minimum:

- Joining the drone **Wi‑Fi hotspot** only when **legally** and **physically** safe to do so.
- Using the **vendor app** for flight and camera as intended; using **AeroTestBench** only for **recordings** or **permitted** probes.
- **Battery / rotor / people** safety reminders at a **consumer education** level (not a substitute for the manufacturer manual).

**Notes:**

- Canonical module overview: [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md).

---

## 9. Traceability sketch (requirements → artifacts)

| ID | Primary artifact(s) |
|----|----------------------|
| REAL-001 | This document; [TECHNICAL_BRIEFING.md](TECHNICAL_BRIEFING.md) |
| REAL-VIDEO-001 | `RecordedVideoIngestionSession`, `RecordedImageSequenceFrameSource` |
| REAL-STREAM-001 | `LiveStreamProbeService` |
| REAL-SAFETY-001 | Module boundaries (no control path); policy in [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md) |
| REAL-METRIC-001 | `StreamQualityAnalyzer`, `StreamQualityReport` |
| REAL-TELEM-001 | `StreamMetricsTelemetryMapper` → `TelemetryFrame` |
| REAL-VALIDATION-001 | `SimVsRealComparisonBuilder` |
| REAL-LOG-001 | (To be implemented or extended) CSV writer for observation sessions — **gap** if not yet present as a dedicated exporter |
| REAL-DOC-001 | [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md), this file |

**Gap note:** If **REAL-LOG-001** is not yet fully implemented as a dedicated CSV exporter, track it in the backlog and keep manual export via existing logging/serialization until closed.

---

## Revision

| Version | Date | Notes |
|---------|------|-------|
| 1.0 | 2026-04-30 | Initial integration SRS-style requirements for KY UFO–class observation mode. |
