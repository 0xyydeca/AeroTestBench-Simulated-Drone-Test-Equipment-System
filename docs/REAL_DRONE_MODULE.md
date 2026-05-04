# Real drone observation mode (`AeroTestBench.RealDrone`)

| Field | Value |
|-------|-------|
| **Audience** | Operators and engineers who want to **compare** a **consumer WiFi camera drone** (e.g. KY UFO / F2000-class) **recordings or streams** against **AeroTestBench** simulations—**without** controlling the real aircraft from this repo. |
| **Module** | `src/AeroTestBench.RealDrone/` (**C# / .NET 8**, references **`AeroTestBench.Core`** only). |

---

## Non‑negotiable constraints

1. **No firmware hacking** — do not flash, decrypt, or reverse-engineer drone firmware or the vendor mobile app.
2. **No autonomous flight control** — this library does **not** send stick commands, armed flags, or takeoff/land instructions to a real drone.
3. **Observation only** — treat the drone as an **external sensor** (video) you may **record** or **probe** with **standard tools** (FFmpeg) under your own legal and safety obligations.
4. **Network hygiene** — only connect to URLs / SSIDs you **own** or have **written permission** to use. Consumer drones often use **proprietary** streaming stacks; this module stays **generic** (URLs + files).

---

## Three phases (roadmap baked into code layout)

| Phase | What exists today | Notes |
|------|-------------------|--------|
| **1 — Recorded video** | `RecordedVideoIngestionSession` (FFmpeg → temp PNGs) + `RecordedImageSequenceFrameSource` | Requires **`ffmpeg`** on `PATH` or **`AEROTB_FFMPEG`**. |
| **2 — Live stream** | `LiveStreamProbe` (short URL check) + `LiveStreamAnalyzer` (bounded capture + metrics) | FFmpeg-backed **OpenCV** capture; **no** flight control. |
| **3 — Validation compare** | `SimulationComparisonService` (per-sample alignment + session report) | Compare **timing / cadence / heuristics**, not “vision agrees with altimeter.” |

---

## Why compare real vs simulated?

**Model validation** is stronger when the bench can show *where* a simulation diverges from what you actually measured in the field or lab:

- **Cadence** — Expected vs observed frame / telemetry rates expose overly optimistic link models (or under-modeled jitter) before you trust timing-sensitive scenarios.
- **Dropouts & stability** — Side-by-side dropout counts and gap heuristics turn “the video felt glitchy” into comparable numbers against the simulator’s comms timeline.
- **Quality scores** — The real **stream quality score** and the simulated **communication quality score** (same 0–100 heuristic applied to timestamp gaps) give a single-line sanity check for reports and regressions.
- **Session length** — Duration mismatches catch truncated captures, different run lengths, or simulator sessions that do not represent the same operating window.

The CLI command **`compare-real-sim`** ingests a **real** per-frame CSV (`analyze-video` / `analyze-live-stream` export) and a **simulated** telemetry CSV, appends one row to **`data/comparisons/real_vs_sim_report.csv`**, and prints a short narrative plus **recommended model adjustments** (heuristic text, not auto-tuning).

---

## Telemetry mapping (read before plotting)

`StreamMetricsTelemetryMapper` builds a `TelemetryFrame` so existing benches can **log** observation rows.

- **Unknown physics** (altitude, GNSS, battery, motor) use **neutral placeholders** (see mapper XML comments).
- **`SpeedMetersPerSecond` is reused** to carry **rolling stream FPS (Hz)**—a **deliberate dimensional hack** for demo dashboards. **Do not** interpret that field as true airspeed.

---

## Environment variables

| Variable | Purpose |
|----------|---------|
| `AEROTB_FFMPEG` | Optional full path to `ffmpeg` **or** directory containing it. |
| `AEROTB_FFPROBE` | Optional full path to `ffprobe`. |

---

## Normative requirements (SRS-style)

Engineering **shall / shall not** statements and requirement IDs (**REAL-001**, **REAL-VIDEO-001**, …) live in **[REAL_DRONE_INTEGRATION_REQUIREMENTS.md](REAL_DRONE_INTEGRATION_REQUIREMENTS.md)**.

---

## Related code & tests

- Library entry points: `Analysis/`, `Import/`, `Export/`, `Stream/`, `Telemetry/`, `Video/`
- Unit tests: `tests/AeroTestBench.Tests/RealDrone/`

---

## Revision

| Version | Date | Notes |
|---------|------|-------|
| 1.0 | 2026-04-30 | Initial **RealDrone** module (recorded path, probe, comparison scaffolding). |
| 1.1 | 2026-04-30 | **Real vs sim** session report, CSV append under `data/comparisons/`, and `compare-real-sim` CLI. |
