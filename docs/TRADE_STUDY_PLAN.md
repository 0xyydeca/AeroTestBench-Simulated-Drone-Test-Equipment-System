# Trade study plan — AeroSimBench.SimulationCore

| Field | Value |
|-------|-------|
| **Audience** | Students and engineers practicing **systems analysis**: vary one knob, observe metrics, document limitations. |
| **Scope** | **Civilian** point-mass toy model + PID altitude hold + noisy sensors (see [SIMULATION_DESIGN.md](SIMULATION_DESIGN.md)). |
| **Automation** | `analysis/run_trade_study.py` drives **`aerosim_parametric_run`**; results under **`data/trade_studies/<study>/`**. |

---

## Objective

Demonstrate **engineering evaluation**: isolate how a **single parameter** affects **measurable outcomes** while holding other settings near a nominal “bench demo.” Results are **not** certification evidence; they illustrate **cause → effect** reasoning and **sensitivity** in a transparent simulation.

---

## Studies implemented (1-D sweeps)

| Study ID | Parameter varied | Primary metric | Supporting columns in CSV |
|----------|------------------|----------------|----------------------------|
| **`mass_vs_time`** | Vehicle **mass** [kg] | **Flight time** [s] until battery SOC falls to **20 %** (early stop in C++) | `early_stop_triggered`, `min_battery_soc`, `energy_used_soc_fraction` |
| **`wind_vs_position`** | **Wind +X** [m/s] | **Horizontal position error** ‖(x,y)‖ at end of fixed horizon | `final_altitude_error_m`, `success` |
| **`battery_vs_mission`** | **Battery energy** [J] | **Mission altitude OK** (1 if \|final altitude error\| < **2 m**) | `success`, `final_altitude_error_m`, `min_battery_soc` |
| **`drag_vs_energy`** | **Drag coefficient** Cd | **Energy used** = **1 − min(SOC)** over fixed horizon | `flight_duration_s`, `success` |
| **`pid_vs_altitude`** | PID **kp** (ki, kd fixed) | **Average \|altitude error\|** [m] | `final_altitude_error_m`, `success` |

Sweep count, nominal winds, and horizons are chosen for **speed on a laptop**; widen ranges in `analysis/run_trade_study.py` for deeper campaigns.

---

## Metrics evaluated (definitions)

- **`flight_duration_s`** — **Actual** simulated seconds (`executed_steps × dt`). With **`--early-stop-soc`**, the run may end before the requested `--steps`; otherwise it equals `steps × dt`.
- **`final_horizontal_position_error_m`** — ‖(x, y)‖ of truth position at the **last** sample (wind + drag cause drift in this frame).
- **`energy_used_soc_fraction`** — **1 − min(battery_soc)** over the run; a **lumped** proxy for electrical energy removed from the toy “SOC bucket.”
- **`mission_altitude_ok`** — Boolean: **|final_altitude_error_m| < 2 m** (band for “close enough” hover teaching).
- **`success`** — Composite gate in C++: finite kinematics, **min SOC > 2 %**, **max temperature < 100 °C**, finite errors (see `tools/parametric_run_main.cpp`).

---

## Expected interpretation (qualitative)

1. **Mass vs time** — Heavier vehicles need **more thrust** for the same vertical acceleration; electrical power scales with thrust usage, so the pack often reaches the **20 % SOC** stop **sooner** (shorter endurance), all else equal.
2. **Wind vs position** — Constant wind accelerates the mass horizontally; with **no position controller** in this stack, **‖(x,y)‖** grows roughly with wind magnitude × time (modified by drag coupling).
3. **Battery vs mission** — A **larger energy bucket** makes it easier to finish the horizon without breaching SOC/temperature gates and to stay inside the **2 m** altitude band under noise + PID.
4. **Drag vs energy** — Higher **Cd** increases drag power at a given airspeed; combined with wind, the controller may command **more thrust**, increasing **energy_used_soc_fraction** over the same number of steps.
5. **PID vs altitude** — **kp** trades responsiveness vs oscillation; very low **kp** is sluggish; too high **kp** can **amplify noise** and raise average absolute altitude error in this discrete-time toy.

Always compare against **limitations** below before generalizing to real aircraft.

---

## Limitations (read before citing results)

- **Point-mass, no attitude** — Thrust is always +Z; no rotor tilt, ground effect, or propeller physics.
- **Flat Earth, simple wind** — Uniform constant wind; no gust models or spatial variation.
- **Battery + thermal are educational** — Not a cell chemistry model; SOC is an energy integral, not voltage sag.
- **Sensors + PID** — Altimeter is low-pass filtered; other channels are not fused into the altitude loop.
- **Success flags are arbitrary thresholds** — Tuned for teaching, not operational requirements.
- **Single-parameter sweeps** — Real trades are **multi-dimensional**; interaction effects (e.g. mass × wind) need **factorial** or **Monte Carlo** extensions (see `analysis/run_monte_carlo.py`).

---

## Related artifacts

| Artifact | Role |
|----------|------|
| [SIMULATION_DESIGN.md](SIMULATION_DESIGN.md) | Physics, PID, sensors, Monte Carlo overview |
| [MODELING_REQUIREMENTS.md](MODELING_REQUIREMENTS.md) | SRS-style IDs for future modeling depth |
| `analysis/run_trade_study.py` | Sweeps + CSV + plots + console summary |
| `analysis/run_monte_carlo.py` | Randomized multi-parameter batches |

---

## Revision

| Version | Date | Notes |
|---------|------|-------|
| 1.0 | 2026-04-30 | Initial trade study plan + script linkage. |
