# Technical briefing — AeroTestBench & AeroSimBench

**Purpose:** A concise, interview-ready summary of what the repository does, how the pieces fit, and how **modeling, simulation, and analysis** are exercised. This is **portfolio / educational** scope, not a claim of flight certification or production ATE qualification.

**Related:** [SIMULATION_DESIGN.md](SIMULATION_DESIGN.md), [TRADE_STUDY_PLAN.md](TRADE_STUDY_PLAN.md), [MODELING_REQUIREMENTS.md](MODELING_REQUIREMENTS.md) (SRS IDs **SIM-*** … **REPORT-001**; this briefing supports **REPORT-001**), [INTERVIEW_NOTES.md](INTERVIEW_NOTES.md), [README.md](../README.md).

---

## Interview pitch (30 seconds)

“AeroTestBench is a **simulated factory test bench** for a drone-like unit under test: a **.NET** device simulator, UDP telemetry with **HMAC**, signed TCP commands, a test station, and a small REST API. On top of that, **AeroSimBench.SimulationCore** is a **C++** toy **point-mass** model with **PID altitude hold**, **noisy sensors**, **CSV export**, and **Python** drivers for **Monte Carlo** and **one-parameter trade studies**. It shows how I separate **truth dynamics** from **measurements**, close a **control loop**, and quantify **sensitivity** and **uncertainty** while stating **limitations** clearly.”

---

## Interview pitch (~2 minutes)

“I built AeroTestBench to look like a **credible slice of manufacturing test software**: clear boundaries between **UDP telemetry**, **TCP command/response**, and **HTTP** supervision, shared validation rules so parsers do not drift, and automated tests plus written requirements.

The **device side** runs a periodic loop with a **finite state machine**, **HAL-style drivers** for sensors and actuators, a **ring buffer** and **watchdog**, and optional **native interop** for an embedded feel. The **bench** ingests telemetry, verifies integrity, applies limits, and stores structured results.

Separately, **AeroSimBench.SimulationCore** answers the question: *given a very simple physics story*, how do **noise**, **filters**, **PID gains**, and **environment** change outcomes? It integrates **gravity, quadratic drag, wind, thrust, battery energy, and lumped temperature** in a fixed time step, runs **altitude hold** with clamped thrust, and logs **truth vs sensors**. Python scripts batch the native **`aerosim_parametric_run`** helper for **Monte Carlo** (randomized multi-parameter trials) and **trade studies** (single-parameter sweeps with plots). I document **assumptions**, **metrics**, and **limitations** so the results read as **engineering judgment**, not magic numbers from a black box.”

---

## 1. Project objective

**Primary:** Demonstrate **automated test equipment** patterns—protocol separation, validation, logging, fault handling, and traceability—for a **civilian**, **drone-like** unit under test (UUT).

**Secondary (simulation track):** Provide a **transparent** dynamics and control sandbox (**AeroSimBench**) where altitude regulation, sensor effects, and batch **analysis** can be taught and repeated without claiming avionics certification.

---

## 2. System architecture

| Layer | Technology | Role |
|--------|------------|------|
| **Core** | C# / .NET 8 | Shared telemetry models, codecs, validation, diagnostics. |
| **Device simulator** | C# console (+ optional C++ `NativeDriver`) | Periodic control loop, FSM, simulated HAL, UDP send, TCP server. |
| **Test station** | C# | UDP receive, MAC policy, limit checks, result store, TCP client. |
| **API** | ASP.NET Core Minimal API | HTTP/JSON façade; forwards signed commands. |
| **Dashboard** | WPF (optional, Windows) | UI over REST only. |
| **Security tooling** | C++ (`SecureFirmwareCore`, `AeroSecureBench`) | Mirrors signing, replay, and secure-boot checks for cross-language parity. |
| **Physics / control lab** | C++17 `AeroSimBench.SimulationCore` | Point-mass sim, PID altitude hold, sensors, CSV; driven by Python analysis scripts. |
| **Real drone observation (optional)** | C# `AeroTestBench.RealDrone` | Recorded video / frame ingestion + stream metrics + sim alignment (**no** real-vehicle control). See [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md). |

High-level data flow (bench stack): device → **UDP** → station; station/API → **TCP** → device. Details and diagrams: [UML.md](UML.md).

---

## 3. Physics model assumptions

- **Point mass**, **flat Earth**, **+Z up**; thrust along **+Z** (no attitude or rotor tilt).
- **Gravity** from environment; **quadratic drag** on **air-relative** velocity (**vehicle − wind**).
- **Explicit Euler** integration (teaching scope; large `dt` can destabilize).
- **Ground** at **z ≥ 0** with vertical velocity zeroed on contact.
- **Battery:** energy bucket scaled by thrust use; **SOC** in **[0, 1]**.
- **Temperature:** lumped node heated by electrical power and relaxed toward ambient, with **numerical clamps**.

Full narrative: [SIMULATION_DESIGN.md](SIMULATION_DESIGN.md).

---

## 4. Control model

- **Single-loop PID** on **altitude** (setpoint vs measured).
- **AltitudeHoldController** maps normalized PID output **[0, 1]** to **vertical thrust [N]** with **min/max** clamping against vehicle **max thrust**.
- **Discrete-time** implementation with configurable **kp, ki, kd** and output saturation.

---

## 5. Sensor model

- **Truth** state from dynamics; **measurements** add **Gaussian** noise per channel with configurable σ.
- Channels include **altimeter**, **GPS position**, **accelerometer**, **gyro** (truth angular rate is **zero** in this vertical-only model; noise still represents a stream), **temperature**, plus auxiliary **vertical speed**, **scalar speed ‖v‖**, **SOC**, **RPM** for logging exercises.
- **Low-pass filter** on noisy **altimeter** before the PID; **moving average** on noisy **‖v‖** for exported traces.

---

## 6. Monte Carlo setup

- **Driver:** `analysis/run_monte_carlo.py`.
- **Engine:** `aerosim_parametric_run` (one JSON line per trial: metrics + inputs).
- **Randomized** (illustrative ranges): mass, wind (+X), drag **Cd**, battery energy, **sensor noise scale**, PID gains; fixed-step horizon unless extended elsewhere.
- **Output:** `data/monte_carlo/monte_carlo_results.csv` (gitignored by default).
- **Post-processing:** `analysis/analyze_monte_carlo.py` — summary stats, percentiles, failure rate, optional **matplotlib** histograms.

**Success** in the native helper is a **documented composite gate** (finite states, SOC and temperature thresholds, etc.); treat it as a **study definition**, not a regulatory pass/fail.

---

## 7. Trade study setup

- **Driver:** `analysis/run_trade_study.py`.
- **Studies:** one-dimensional sweeps—for example **mass vs endurance time** (SOC **early stop** at 20 %), **wind vs horizontal drift**, **battery size vs mission altitude band**, **drag vs energy proxy**, **kp vs average altitude error**.
- **Output per study:** `data/trade_studies/<study_id>/run_results.csv` and a simple **line plot**.

Plan and metric definitions: [TRADE_STUDY_PLAN.md](TRADE_STUDY_PLAN.md).

---

## 8. Example results (illustrative)

These are **qualitative patterns** observed when running the bundled scripts; exact numbers depend on seeds, sweep bounds, and horizons.

| Experiment | Typical pattern |
|------------|-----------------|
| **Wind vs position** | Horizontal drift magnitude tends to **grow** with sustained wind and horizon length; there is **no horizontal position loop** in this lab model. |
| **Mass vs time-to-SOC** | Heavier mass often demands **more thrust** for the same vertical dynamics; electrical load rises and the **SOC stop** is reached **sooner** for comparable caps. |
| **Drag vs energy proxy** | Higher **Cd** with wind can increase **thrust demand** and **SOC depletion** over a fixed step budget. |
| **PID gain sweep** | Very low **kp** is **sluggish**; very high **kp** can **amplify noise** and raise average absolute altitude error in this discrete-time, noisy-feedback setup. |
| **Monte Carlo batch** | Distributions of **final error**, **min SOC**, and **temperature** widen as noise and gains vary; **failure rate** responds to the chosen gates. |

Reproduce: build **`aerosim_parametric_run`**, then run the scripts under `analysis/` (see [LINUX.md](LINUX.md)).

---

## 9. Key findings

1. **Separation of concerns works:** truth dynamics, noisy measurements, filtering, and control are distinct modules—easier to test and to explain in an interview.
2. **Guard rails matter:** thrust, SOC, temperature, and ground clamps prevent student-style parameter choices from collapsing the run into NaNs.
3. **Batch runners make the story credible:** JSON-out + CSV + plots is a small version of **HIL prep** and **validation reporting**, without pretending to be full Monte Carlo certification.
4. **Assumptions dominate conclusions:** the same numbers mean little if you do not state **flat Earth**, **no attitude**, and **toy battery**.

---

## 10. Limitations

- **Not** flight-certified GNC, **not** a production ATE qualification.
- **No** six-DOF attitude, motor dynamics, ESC timing, GPS dropout models, or terrain.
- **Battery / thermal** are **lumped teaching models**, not cell-level or thermal network FEM.
- **Monte Carlo / trade** ranges and **success** criteria are **arbitrary** and should be **re-tuned** per question being asked.
- **Security** paths are **simulated** portfolio patterns; keys and policies are for learning, not field deployment.

---

## 11. Future improvements

- **Richer plant:** 3-DOF or 6-DOF attitude, motor first-order lag, sensor bias + scale factor, baro wind coupling.
- **Estimation:** complementary or Kalman filter on IMU + baro; compare filtered vs raw closed-loop behavior.
- **Mission layer:** waypoints or velocity hold; horizontal control to complement altitude PID.
- **Stronger V&V:** golden-reference CSV hashes, CI jobs for native + Python drivers, coverage on edge cases (wind + mass corners).
- **Reporting:** auto-generated Markdown or PDF summary from batch CSVs for lab report workflows.

---

## 12. How this demonstrates modeling, simulation, and analysis

| Skill area | Evidence in repo |
|------------|------------------|
| **Modeling** | Explicit assumptions in code comments and **SIMULATION_DESIGN**; state vector (**position, velocity, SOC, temperature**); environment (**wind, g**). |
| **Simulation** | Fixed-step integrator, deterministic option via RNG seed, **CSV** time series, native **demo** binary. |
| **Analysis** | **Monte Carlo** and **trade** Python drivers; summary statistics and plots; written **plans** (trade study, modeling requirements) stating metrics and limitations. |
| **Software engineering** | CMake superbuild, C# + C++ split, tests, docs, traceability matrix, changelog. |

---

## Revision

| Version | Date | Notes |
|---------|------|-------|
| 1.0 | 2026-04-30 | Initial technical briefing for interviews. |
