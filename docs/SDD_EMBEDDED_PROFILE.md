# Software design description — embedded / real-time profile (AeroSecureBench extension)

| Field | Value |
|-------|-------|
| **Purpose** | Describe **design intent** for the simulated **control loop**, **FSM**, **HAL split**, **signal processing**, and **native teaching core** — not a certified SDD. |
| **Scope** | **Portfolio / interview** depth: dual track **C# runtime simulator** + **`AeroTestBench.EmbeddedCore`** C++ reference types. |
| **Related** | [UML.md](UML.md) §5–6, [REQUIREMENTS.md](REQUIREMENTS.md), [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md), [SECURITY_REQUIREMENTS.md](SECURITY_REQUIREMENTS.md) |

---

## 1. Context

The **device simulator** remains the primary **runnable** artifact for UDP/TCP demos. Embedded concepts are implemented **first** where operators can see them (C#), and **mirrored** in a small **C++17** library for discussions that favor **native embedded** résumés.

---

## 2. Architectural decisions

| Decision | Rationale |
|----------|-----------|
| **Fixed-period loop** (`DeviceRuntimeState.PeriodMilliseconds`, min **20 ms**) | Models **soft real-time** sampling; `SET_RATE` maps to loop period. |
| **FSM separate from TCP parser** | **`CommandProcessor`** validates text; **`DeviceFlightStateMachine`** owns legal transitions (testable, thread-safe). |
| **Split HAL interfaces** | Maps to **driver bring-up** interviews (`IAccelerometerDriver`, `IGpsDriver`, …) while keeping one shared **`SimulatedHalState`** for coherent physics. |
| **Ring buffer capacity 100** | Bounded RAM for **recent telemetry** on the device side (`TelemetryRingBuffer`). |
| **Watchdog wall-clock silence > 100 ms** | Detects **stalled** iterations vs expected period (educational; not a hardware WDT). |
| **Moving average + sustained threshold** | Differentiates **spikes** from **thermal runaway** policy (5 ticks above threshold while filtered). |
| **C++ `AeroTestBench.EmbeddedCore`** | Header-first library + **`embedded_core_tests`** for **state**, **parser**, **filter**, **ring**, **watchdog** without pulling OpenSSL. |

---

## 3. Interfaces (summary)

- **C#:** `AeroTestBench.Core.Drivers` — `IAccelerometerDriver`, `IGyroscopeDriver`, `IGpsDriver`, `IBatteryDriver`, plus existing `IMotorDriver`.
- **C#:** `AeroTestBench.Core.Embedded` — `DeviceFlightStateMachine`, `TelemetryRingBuffer`, `ControlLoopWatchdog`, `MovingAverageTemperatureFilter`.
- **C++:** `aerotb/embedded/*` — parallel types under `src/AeroTestBench.EmbeddedCore/`.

---

## 4. Verification

| Area | Automated |
|------|-----------|
| FSM + commands | `CommandProcessorTests`, `EmbeddedPortfolioTests` |
| Ring / filter / watchdog | `EmbeddedPortfolioTests` |
| Native embedded core | `embedded_core_tests` (CMake target) |

---

## Revision

| Version | Date | Notes |
|---------|------|-------|
| 1.0 | 2026-04-30 | Initial SDD for embedded profile + C++ core pointer. |
