# Simulation design — simple language

| Field | Value |
|-------|-------|
| **Audience** | Students and engineers learning **modeling**, **control**, and **simulation** without flight-certification claims. |
| **Scope** | **Civilian** **AeroSimBench.SimulationCore** (C++): point-mass dynamics, **PID altitude hold**, sensors, CSV export. |
| **Related** | [MODELING_REQUIREMENTS.md](MODELING_REQUIREMENTS.md), [src/AeroSimBench.SimulationCore/README.md](../src/AeroSimBench.SimulationCore/README.md) |

---

## What “altitude hold” means here

Imagine a small drone that should **stay near one height** (meters above the ground plane in the model). The **computer** reads **altitude** (from a noisy sensor in the full stack, or from truth in homework), compares it to a **target height**, and decides **how hard to push up** with the propellers. That “push” is modeled as a **vertical thrust** in **Newtons**.

This repository does **not** implement mission planning, GPS navigation, or anything related to **weapons** or **targeting**.

---

## PID control in plain language

**PID** is three intuitive ideas bundled together:

1. **P (proportional)** — “How far am I from the goal **right now**?”  
   If you are **below** the target altitude, the error is **positive**, and the controller **adds thrust** to rise. If you are **above** the target, the error is **negative**, and it **reduces thrust** so you settle downward. The **bigger** the gap, the **stronger** the correction (until you hit a limit).

2. **I (integral)** — “Have I been **stuck** below/above the goal for a while?”  
   If a small **P** alone leaves a **steady offset** (common in real systems with bias), **I** slowly **accumulates** past errors and nudges the command until average error improves. Too much **I** can make the system **sluggish or oscillatory**, so we keep gains modest in the demo.

3. **D (derivative)** — “How **fast** is the error changing?”  
   If altitude is **rushing** toward the target too quickly, **D** acts like a **brake** on the command to reduce **overshoot** and ringing.

In code, each time step the controller computes a **normalized command** between **0 and 1**, then **`AltitudeHoldController`** maps that smoothly to **minimum and maximum thrust** (Newtons). That mapping is how we keep the PID math simple while still speaking in **physical units** outside the controller.

**Feedback altitude** in the loop is not the raw baro sample: a **`LowPassFilter`** smooths the noisy **altimeter** so the PID does not chase every random spike. Noisy **speed** (**‖v‖** with Gaussian error) is passed through a **`MovingAverageFilter`** for the CSV trace (the altitude PID in this toy stack does not yet close the loop on speed).

---

## Sensor noise (what we simulate)

Real sensors do not print the exact truth from the physics integrator. We add **Gaussian** (bell-shaped) **random error** with a standard deviation you can tune per channel:

| Notional sensor | Modeled quantity | Noise (σ) name in code |
|-----------------|-------------------|-------------------------|
| **Altimeter** | Height **z** [m] | `altimeter_m` |
| **GPS** | Position **x, y, z** [m] | `gps_horizontal_m` on **x/y**, `gps_vertical_m` on **z** |
| **Accelerometer** | **a** in world frame [m/s²] (same as truth acceleration here) | `accelerometer_m_s2` per axis |
| **Gyroscope** | Body angular rate [rad/s] | `gyroscope_rad_s` per axis; truth is **{0,0,0}** in this **no-attitude** model |
| **Temperature** | Lumped board/motor °C | `temperature_c` |

We also keep **noisy** vertical speed, **‖v‖**, battery SOC, and motor RPM for logging exercises, each with its own σ.

If you set a σ to **zero**, that channel matches truth (useful when isolating one effect).

---

## Filtering (why and how)

**Moving average** — average the last **N** readings. Random noise tends to **cancel** in the sum, so the trace **wiggles less**, at the cost of **lag** when the real signal moves quickly.

**Low-pass (exponential)** — blend the new reading with the previous output: **output = α·input + (1−α)·old_output**. Small **α** means heavy smoothing and more lag; larger **α** follows changes faster but leaves more noise.

In **`SimulationRunner`**, one noisy sample is drawn per step; the **altimeter** path is low-pass filtered before the PID, and **noisy speed** is moving-averaged for export. Compare **`noisy_*`** vs **`filtered_*`** columns in the CSV to see the effect.

---

## Safety ideas built into the demo stack

- **Clamp** thrust to a **min/max** band so a homework bug cannot command negative infinite thrust or megawatts of fantasy power in one line of code.
- **Clamp** altitude to **not dip below zero** in the physics step (ground plane), and keep **battery** and **temperature** in **reasonable ranges** after each step.

These are **numerical guard rails** for teaching, not a statement about real aircraft certification.

---

## Trade studies (one knob at a time)

**Structured sweeps** (e.g. mass vs endurance time with a **battery SOC early stop**, wind vs horizontal drift) are run by **`analysis/run_trade_study.py`**; objectives, metrics, and limitations are documented in [TRADE_STUDY_PLAN.md](TRADE_STUDY_PLAN.md).

---

## Monte Carlo (many “what if” runs)

For **uncertainty** across many randomized inputs at once, the same simulator can be run hundreds of times with **randomized** mass, wind, drag, battery size, sensor noise scale, and PID gains. The helper binary **`aerosim_parametric_run`** prints **one JSON line** per run (metrics + inputs). The script **`analysis/run_monte_carlo.py`** drives it and saves **`data/monte_carlo/monte_carlo_results.csv`**; **`analysis/analyze_monte_carlo.py`** summarizes that CSV with the Python standard library (**mean, std, min, max, percentiles, failure rate**) and optionally writes **matplotlib** histograms (see **`analysis/requirements-monte-carlo.txt`**). See [src/AeroSimBench.SimulationCore/README.md](../src/AeroSimBench.SimulationCore/README.md) for commands.

---

## How to experiment safely in software

- Turn **sensor noise** down to **zero** to see the **ideal** PID behavior, then raise noise to see **jitter** in the command.
- Sweep **`kp`** slowly: too low feels “lazy,” too high **oscillates**.
- Log **`thrust_command_n`** from the CSV and plot it against **altitude** to connect **cause** and **effect**.
- In exported CSV, **`throttle_normalized`** is **current thrust divided by maximum thrust** (a 0–1 scale for the toy motor model), **not** a literal ESC PWM duty cycle.

---

## Revision

| Version | Date | Notes |
|---------|------|-------|
| 1.0 | 2026-04-30 | Initial **PID / altitude hold** explainer for AeroSimBench.SimulationCore. |
| 1.1 | 2026-04-30 | **Sensor channels**, Gaussian noise, **moving average** and **low-pass** filtering. |
| 1.2 | 2026-04-30 | **Monte Carlo** scripts + parametric C++ runner (batch CSV + plots). |
| 1.3 | 2026-04-30 | **Trade study** script + **TRADE_STUDY_PLAN**; parametric JSON extras + SOC early stop. |
