# AeroSimBench.SimulationCore

**C++17** library for a **simple, civilian** drone-like **point-mass** simulation: gravity, quadratic drag with **wind**, vertical **thrust** from a **motor map**, **battery** energy bucket, lumped **temperature**, **noisy sensors**, **PID altitude hold**, fixed time-step integration, and **CSV export**.

This is **educational software**, not flight-certified dynamics.

## Build (repository superbuild)

From the repository root (after CMake configure):

```bash
cmake --build build/cmake-unix --target AeroSimBenchSimulationCore aerosimbench_sim_demo -j
./build/cmake-unix/AeroSimBench.SimulationCore/aerosimbench_sim_demo /tmp/aerosimbench_demo.csv
```

## Class map

| Class | Role |
|-------|------|
| `VehicleState` | Truth position/velocity/acceleration, SOC, temp, RPM, altitude error |
| `VehicleParameters` | Mass, drag, thrust cap, battery energy, thermal knobs |
| `EnvironmentState` | Wind vector, gravity magnitude |
| `EnvironmentModel` | Gravity + drag forces |
| `MotorModel` | Throttle → thrust & RPM |
| `FlightDynamicsModel` | Gravity, drag, thrust → acceleration; Euler integration; **ground clamp**; **battery + thermal**; **validation** (finite velocity, SOC 0–1, temperature band) |
| `SensorModel` | Altimeter, GPS position, accelerometer, gyro, temperature (+ aux SOC/RPM); **Gaussian** noise per σ |
| `LowPassFilter` | Exponential smoothing (used on **altimeter** before PID) |
| `MovingAverageFilter` | Causal window average (used on noisy **‖v‖** for logs) |
| `PidController` | Discrete PID: **setpoint**, `update(measured, dt)` → bounded output |
| `AltitudeHoldController` | Wraps PID; maps output to **clamped thrust [N]** |
| `SimulationRunner` | Fixed-`dt` orchestration loop |
| `SimulationResult` | Time series storage |
| `CsvResultWriter` | Export to CSV |

## Monte Carlo (batch runs)

1. Build **`aerosim_parametric_run`** (CMake target next to the demo).
2. `python3 analysis/run_monte_carlo.py --runs 100` → writes **`data/monte_carlo/monte_carlo_results.csv`** (gitignored; folder has `.gitkeep`).
3. `python3 analysis/analyze_monte_carlo.py` → prints **mean / std / min / max / percentiles / failure rate** using the stdlib (**no pandas**). For PNG plots, use a venv and `pip install -r analysis/requirements-monte-carlo.txt` (see script header), or pass **`--no-plots`**.
4. **`analysis/run_trade_study.py`** — one-parameter sweeps (mass, wind, battery, drag, **kp**); CSV + plot per study under **`data/trade_studies/`**. Engineering plan: [docs/TRADE_STUDY_PLAN.md](../../docs/TRADE_STUDY_PLAN.md).

## Out of scope

No **weapons**, **targeting**, **interception**, or **military** mission logic.
