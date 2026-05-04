# AeroSimBench — Modeling, simulation, and analysis requirements

| Field | Value |
|-------|-------|
| **Document title** | AeroSimBench Modeling & Simulation Requirements |
| **Product / module** | **AeroSimBench** — **companion** modeling stack to [AeroTestBench](../README.md) for **physics-based** time-domain simulation, **control evaluation**, **Monte Carlo** / **trade studies**, and **post-run analysis**. **Initial C++17 core** is implemented under **`src/AeroSimBench.SimulationCore/`**; this SRS remains the **normative** target for depth, validation, and reporting as the module grows. |
| **Audience** | Engineering, verification, portfolio / teaching use |
| **Normative language** | **Shall** / **shall not** denote mandatory requirements for this module once implemented. **Should** denotes recommendation. |
| **Related documents** | [REQUIREMENTS.md](REQUIREMENTS.md) (system SRS), [SIMULATION_DESIGN.md](SIMULATION_DESIGN.md) (plain-language PID / sensors / filters / Monte Carlo / trades), [TECHNICAL_BRIEFING.md](TECHNICAL_BRIEFING.md) (interview-oriented **REPORT-001** summary), [TRADE_STUDY_PLAN.md](TRADE_STUDY_PLAN.md), [UML.md](UML.md), [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md), [TEST_PLAN.md](TEST_PLAN.md), [SCM_PLAN.md](SCM_PLAN.md) |

---

## 0. Purpose, scope, and constraints

### 0.1 Purpose

**AeroSimBench** shall provide a **civilian, educational** capability to **model**, **simulate**, and **analyze** a **drone-like aerial vehicle** using a **transparent, physics-based** lumped-parameter or low–degrees-of-freedom formulation suitable for **laptop-scale** runs, **parameter sweeps**, and **grading / comparison** of controllers—not for operational flight software.

### 0.2 Explicit out of scope (non-negotiable)

The module **shall not** model, simulate, analyze, or document **weapon targeting**, **interception**, **terminal engagement**, **counter-UAS attack** trajectories, or any **military fire-control** behavior. All examples, plots, and briefings **shall** use **civilian** scenarios (e.g., altitude hold, energy management, weather disturbances, logistics-style range/endurance questions).

### 0.3 Relationship to AeroTestBench

**AeroSimBench** **should** reuse **shared quantities** (units, naming) where they overlap with existing **telemetry** and **validation** concepts in **AeroTestBench.Core**, but **may** exist initially as a **separate library or script bundle** with its own configuration and outputs until integration is scheduled under change control. An initial **C++17** implementation lives under **`src/AeroSimBench.SimulationCore/`** (see that folder’s `README.md`).

---

## 1. Simulation core (SIM)

| ID | Priority | Requirement |
|----|----------|-------------|
| **SIM-001** | High | The system **shall** simulate a **drone-like aerial vehicle** using a **physics-based model** that integrates translational dynamics (at minimum vertical axis for altitude-focused demos; horizontal motion **should** be supported for completeness) with a documented equation set in the **technical briefing** (see **REPORT-001**). |
| **SIM-002** | High | The simulation **shall** advance **vehicle state** on a **fixed time step** \(\Delta t\) (seconds) chosen by configuration; the integrator **shall** be **deterministic** for a given seed and parameter set unless **Monte Carlo** explicitly randomizes parameters per **MC-001**. |
| **SIM-003** | High | The **vehicle state** (truth for simulation, before sensor noise) **shall** include, at minimum: **position** (appropriate frame, documented), **velocity**, **acceleration**, **altitude** (or vertical position consistent with the frame), **speed** (magnitude of velocity where 3-D), **battery state of charge** (or equivalent energy fraction), **bulk or motor-adjacent temperature** (lumped thermal state), **motor RPM** (or equivalent rotor speed), and **control error** (scalar or vector difference between commanded and achieved quantity, e.g., altitude error, documented in ICD). |

---

## 2. Physics and environment (PHYS)

| ID | Priority | Requirement |
|----|----------|-------------|
| **PHYS-001** | High | The simulation **shall** include **gravity** along the vertical axis, **aerodynamic drag** dependent on documented coefficients and airspeed, **thrust** from the propulsion model (bounded, consistent with battery/power limits), **wind** as an exogenous disturbance (constant, profile, or stochastic per configuration, documented), and **battery usage** tied to thrust/electrical load such that **state of charge** decreases monotonically under sustained positive thrust unless a recharge model is explicitly enabled and documented. |

---

## 3. Sensors (SENSOR)

| ID | Priority | Requirement |
|----|----------|-------------|
| **SENSOR-001** | High | The system **shall** produce **noisy sensor measurements** derived from truth state by documented noise models (e.g., additive Gaussian, bounded quantization, bias drift **should** be optional) with **seedable** randomness for repeatability in tests and **Monte Carlo** batches. |

---

## 4. Control (CTRL)

| ID | Priority | Requirement |
|----|----------|-------------|
| **CTRL-001** | High | The system **shall** include a **PID-based altitude controller** (or equivalent parallel/series PID formulation) that commands thrust or collective consistent with **PHYS-001**, with **documented gains** and **anti-windup** or saturation handling **should** be specified in the briefing when nonlinear limits are hit. |

---

## 5. Monte Carlo (MC)

| ID | Priority | Requirement |
|----|----------|-------------|
| **MC-001** | Medium | The system **shall** support **Monte Carlo simulation** by running **N** independent trials with **randomized parameters** drawn from documented distributions (e.g., mass, wind, drag multiplier, sensor noise intensity, initial conditions), each trial **seedable** or derived from a master seed, and **shall** persist **per-trial metadata** (seed, parameters, exit status) alongside time series or summaries. |

---

## 6. Trade studies (TRADE)

| ID | Priority | Requirement |
|----|----------|-------------|
| **TRADE-001** | Medium | The system **shall** support **trade studies** across at least: **vehicle mass**, **wind** level or model intensity, **battery capacity** (or usable energy), **drag coefficient** (or equivalent drag scaling), and **controller gains** (**CTRL-001**), with outputs suitable for comparison plots and tables (see **ANALYSIS-001**, **REPORT-001**). |

---

## 7. Analysis outputs (ANALYSIS)

| ID | Priority | Requirement |
|----|----------|-------------|
| **ANALYSIS-001** | High | The system **shall** **export simulation results to CSV** (UTF-8) with a **documented column schema** including time, truth state fields per **SIM-003**, noisy measurements per **SENSOR-001** when enabled, and control/thrust/wind inputs as applicable. **Python analysis scripts** **shall** consume exported CSV (or native sidecar JSON manifest) to **generate plots** (time histories, histograms, scatter for trades) and **summary statistics** (mean, variance, percentiles, success/failure rates against stated criteria). |

---

## 8. Validation (VALIDATION)

| ID | Priority | Requirement |
|----|----------|-------------|
| **VALIDATION-001** | High | The system **shall** include **automated validation tests** for **physical model behavior** (e.g., free-fall or zero-thrust descent matches gravity within tolerance, level flight power balance, drag increases with speed, battery decreases under load, controller reduces step altitude error in nominal conditions) with **numerical tolerances** stated in the test plan or briefing. |

---

## 9. Documentation and reporting (REPORT)

| ID | Priority | Requirement |
|----|----------|-------------|
| **REPORT-001** | High | The **documentation** **shall** include: **(a)** **model assumptions** (e.g., point mass vs body axes, flat Earth for short range, constant air density unless documented otherwise), **(b)** **limitations** (no blade-element rotor, no aeroelasticity, no certification claims), **(c)** **UML diagrams** (context, class or package diagram for simulator/analysis split, sequence diagram for run → export → analyze), and **(d)** a **technical briefing** (short PDF or Markdown suitable for design review: equations, units, parameter list, example results, civilian scenario description). **Normative Markdown anchor:** [TECHNICAL_BRIEFING.md](TECHNICAL_BRIEFING.md) (portfolio / interview briefing); teaching narrative: [SIMULATION_DESIGN.md](SIMULATION_DESIGN.md). |

---

## 10. Non-functional and quality attributes

| ID | Priority | Requirement |
|----|----------|-------------|
| **SIM-NF-001** | Medium | Configuration for runs **shall** be **version-controlled** or exportable (YAML/JSON/TOML) so that **trade** and **Monte Carlo** campaigns are **reproducible** per [SCM_PLAN.md](SCM_PLAN.md) practices. |
| **SIM-NF-002** | Low | Default scenarios **shall** be **computationally modest** (interactive or CI-friendly runtimes on a typical developer laptop unless explicitly marked “large study”). |

---

## 11. Traceability (placeholder)

Until implementation lands, map **SIM-***, **PHYS-***, **CTRL-***, etc., in [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md) under a dedicated **AeroSimBench** section with status **Planned** or **Partial** when code exists.

---

## Revision history

| Version | Date | Authoring notes |
|---------|------|-----------------|
| 1.0 | 2026-04-30 | Initial **AeroSimBench** modeling/simulation/analysis SRS extract; civilian scope; weapon-related use cases explicitly excluded. |
