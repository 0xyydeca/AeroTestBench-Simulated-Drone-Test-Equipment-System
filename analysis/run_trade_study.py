#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Trade studies for **AeroSimBench.SimulationCore** using **`aerosim_parametric_run`**.

What is a trade study?
  You **vary one design or environment knob** (mass, wind, …), hold the others near nominal,
  and watch how **metrics** (time, error, energy, …) move. This script automates the loop:
  **run native sim → collect JSON → save CSV → plot → print a short text summary**.

Prerequisites:
  - Build **`aerosim_parametric_run`** (same as Monte Carlo; see repo `README.md` / `docs/LINUX.md`).
  - Optional PNG plots: `pip install matplotlib` in a venv, or pass **`--no-plots`**.

Example:
  python3 analysis/run_trade_study.py --study mass_vs_time
  python3 analysis/run_trade_study.py --study wind_vs_position --points 20 --no-plots

Engineering plan (objectives, metrics, limitations): **docs/TRADE_STUDY_PLAN.md**
"""

from __future__ import annotations

import argparse
import csv
import json
import statistics
import subprocess
import sys
from pathlib import Path


# Repository root = parent of `analysis/`.
REPO_ROOT = Path(__file__).resolve().parent.parent

DEFAULT_EXE = (
    REPO_ROOT
    / "build"
    / "cmake-unix"
    / "AeroSimBench.SimulationCore"
    / "aerosim_parametric_run"
)

DEFAULT_OUT_DIR = REPO_ROOT / "data" / "trade_studies"


def linspace(a: float, b: float, n: int) -> list[float]:
    """Evenly spaced floats from **a** to **b** inclusive (beginner substitute for numpy)."""
    if n < 2:
        return [a]
    step = (b - a) / (n - 1)
    return [a + i * step for i in range(n)]


def run_one_simulation(
    exe: Path,
    *,
    run_id: int,
    seed: int,
    overrides: dict[str, str | int | float],
) -> dict:
    """
    Spawn **`aerosim_parametric_run`** with `--key value` pairs built from **overrides**.

    `overrides` maps CLI flag names **without** the leading `--` (e.g. `"mass-kg": 1.1`).
    """
    cmd: list[str] = [str(exe), "--run-id", str(run_id), "--seed", str(seed)]
    for key, val in overrides.items():
        cmd.extend([f"--{key}", str(val)])

    proc = subprocess.run(
        cmd,
        cwd=str(REPO_ROOT),
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
        check=False,
    )
    if proc.returncode != 0:
        raise RuntimeError(
            f"simulator exit {proc.returncode}\ncommand: {' '.join(cmd)}\nstderr:\n{proc.stderr}"
        )
    lines = [ln for ln in proc.stdout.strip().splitlines() if ln.strip()]
    if not lines:
        raise RuntimeError("empty stdout from simulator")
    return json.loads(lines[-1])


def write_csv(path: Path, rows: list[dict[str, object]], fieldnames: list[str]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fieldnames, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in fieldnames})


def try_plot_xy(
    xs: list[float],
    ys: list[float],
    *,
    title: str,
    xlabel: str,
    ylabel: str,
    out_png: Path,
) -> bool:
    """Save a simple line+markers figure. Returns **False** if matplotlib is missing."""
    try:
        import matplotlib

        matplotlib.use("Agg")
        import matplotlib.pyplot as plt
    except ImportError:
        return False

    fig, ax = plt.subplots(figsize=(7.5, 4.5))
    ax.plot(xs, ys, "-o", color="#1f77b4", markersize=5, linewidth=1.5)
    ax.set_title(title)
    ax.set_xlabel(xlabel)
    ax.set_ylabel(ylabel)
    ax.grid(True, alpha=0.3)
    fig.tight_layout()
    out_png.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(out_png, dpi=120)
    plt.close(fig)
    return True


def print_short_summary(study: str, x_name: str, xs: list[float], y_name: str, ys: list[float]) -> None:
    """Human-readable one-screen takeaway (no extra libraries)."""
    pairs = sorted(zip(xs, ys), key=lambda t: t[1])
    ymin, ymax = pairs[0][1], pairs[-1][1]
    x_at_ymin, x_at_ymax = pairs[0][0], pairs[-1][0]
    print(f"\n=== Summary: {study} ===")
    print(f"  Points: {len(xs)}")
    print(f"  {y_name}: min = {ymin:.6g} (at {x_name} = {x_at_ymin:.6g})")
    print(f"  {y_name}: max = {ymax:.6g} (at {x_name} = {x_at_ymax:.6g})")
    if len(ys) >= 2:
        print(f"  {y_name}: mean = {statistics.mean(ys):.6g}, stdev = {statistics.stdev(ys):.6g}")
    print()


# ---------------------------------------------------------------------------
# Study definitions: sweep one parameter, fix the rest to “typical demo” values.
# ---------------------------------------------------------------------------

def study_mass_vs_time(n: int, seed: int) -> tuple[str, str, str, list[float], dict, str, str]:
    """Heavier craft → more thrust → more electrical power → battery hits stop sooner (usually)."""
    sweep_key = "mass-kg"
    xs = linspace(0.88, 1.52, n)
    base = {
        # Large cap so light masses usually hit the SOC stop first (see `early-stop-soc`).
        "steps": 120_000,
        "dt": 0.01,
        "setpoint-m": 8.0,
        "drag-cd": 0.8,
        "battery-energy-j": 50_000.0,
        "wind-speed-ms": 0.8,
        "noise-scale": 0.35,
        "kp": 0.65,
        "ki": 0.15,
        "kd": 0.35,
        # Stop when pack reaches 20 % SOC — proxy for “reserve landing” endurance.
        "early-stop-soc": 0.20,
    }
    return (
        "mass_vs_time",
        sweep_key,
        "flight_duration_s",
        xs,
        base,
        "Vehicle mass [kg]",
        "Flight time until SOC ≤ 20 % [s]",
    )


def study_wind_vs_position(n: int, seed: int) -> tuple[str, str, str, list[float], dict, str, str]:
    """Wind along +X integrates into horizontal drift; error = ‖(x,y)‖ at end of horizon."""
    sweep_key = "wind-speed-ms"
    xs = linspace(-3.5, 3.5, n)
    base = {
        "steps": 8000,
        "dt": 0.01,
        "setpoint-m": 8.0,
        "mass-kg": 1.2,
        "drag-cd": 0.8,
        "battery-energy-j": 55_000.0,
        "noise-scale": 0.25,
        "kp": 0.65,
        "ki": 0.15,
        "kd": 0.35,
        "early-stop-soc": -1.0,
    }
    return (
        "wind_vs_position",
        sweep_key,
        "final_horizontal_position_error_m",
        xs,
        base,
        "Wind +X [m/s]",
        "Final horizontal position error ‖(x,y)‖ [m]",
    )


def study_battery_vs_mission(n: int, seed: int) -> tuple[str, str, str, list[float], dict, str, str]:
    """Smaller energy bucket → harder to finish “healthy” mission under same gates."""
    sweep_key = "battery-energy-j"
    xs = linspace(22_000.0, 72_000.0, n)
    base = {
        "steps": 6000,
        "dt": 0.01,
        "setpoint-m": 8.0,
        "mass-kg": 1.2,
        "drag-cd": 0.82,
        "wind-speed-ms": 1.0,
        "noise-scale": 0.4,
        "kp": 0.65,
        "ki": 0.15,
        "kd": 0.35,
        "early-stop-soc": -1.0,
    }
    # We plot **mission_altitude_ok** (0/1) vs battery; also keep **success** in CSV.
    return (
        "battery_vs_mission",
        sweep_key,
        "mission_altitude_ok",
        xs,
        base,
        "Battery energy [J]",
        "Mission altitude OK (1 = |final alt error| < 2 m)",
    )


def study_drag_vs_energy(n: int, seed: int) -> tuple[str, str, str, list[float], dict, str, str]:
    """Higher drag → more thrust needed in wind → more electrical energy drawn (toy SOC model)."""
    sweep_key = "drag-cd"
    xs = linspace(0.42, 1.08, n)
    base = {
        "steps": 7000,
        "dt": 0.01,
        "setpoint-m": 8.0,
        "mass-kg": 1.2,
        "battery-energy-j": 50_000.0,
        "wind-speed-ms": 1.5,
        "noise-scale": 0.2,
        "kp": 0.65,
        "ki": 0.15,
        "kd": 0.35,
        "early-stop-soc": -1.0,
    }
    return (
        "drag_vs_energy",
        sweep_key,
        "energy_used_soc_fraction",
        xs,
        base,
        "Drag coefficient Cd [-]",
        "Energy used (1 − min SOC) [-]",
    )


def study_pid_vs_altitude(n: int, seed: int) -> tuple[str, str, str, list[float], dict, str, str]:
    """Sweep proportional gain **kp**; ki, kd fixed — classic first-pass tuning lab."""
    sweep_key = "kp"
    xs = linspace(0.34, 0.92, n)
    base = {
        "steps": 5000,
        "dt": 0.01,
        "setpoint-m": 8.0,
        "mass-kg": 1.2,
        "drag-cd": 0.8,
        "battery-energy-j": 52_000.0,
        "wind-speed-ms": 0.6,
        "noise-scale": 0.45,
        "ki": 0.15,
        "kd": 0.35,
        "early-stop-soc": -1.0,
    }
    return (
        "pid_vs_altitude",
        sweep_key,
        "avg_abs_control_error_m",
        xs,
        base,
        "PID gain kp [-]",
        "Average |altitude error| [m]",
    )


STUDIES = {
    "mass_vs_time": study_mass_vs_time,
    "wind_vs_position": study_wind_vs_position,
    "battery_vs_mission": study_battery_vs_mission,
    "drag_vs_energy": study_drag_vs_energy,
    "pid_vs_altitude": study_pid_vs_altitude,
}


def collect_fieldnames(rows: list[dict]) -> list[str]:
    keys: set[str] = set()
    for r in rows:
        keys.update(r.keys())
    # Stable, readable column order: sweep first, main metric next, then alphabetical rest.
    preferred = [
        "study",
        "sweep_param",
        "sweep_value",
        "run_id",
        "seed",
        "success",
        "mission_altitude_ok",
        "flight_duration_s",
        "final_altitude_error_m",
        "final_horizontal_position_error_m",
        "avg_abs_control_error_m",
        "energy_used_soc_fraction",
        "min_battery_soc",
        "max_temperature_c",
        "early_stop_triggered",
    ]
    ordered = [k for k in preferred if k in keys]
    rest = sorted(k for k in keys if k not in ordered)
    return ordered + rest


def main() -> int:
    parser = argparse.ArgumentParser(description="Run AeroSimBench trade studies.")
    parser.add_argument(
        "--study",
        choices=sorted(STUDIES.keys()),
        required=True,
        help="Which 1-D sweep to execute.",
    )
    parser.add_argument("--points", type=int, default=14, help="Number of sweep samples (default: 14).")
    parser.add_argument("--seed", type=int, default=4242, help="RNG seed passed to C++ each trial.")
    parser.add_argument("--exe", type=Path, default=DEFAULT_EXE, help="Path to aerosim_parametric_run.")
    parser.add_argument("--out-dir", type=Path, default=DEFAULT_OUT_DIR, help="Output directory root.")
    parser.add_argument("--no-plots", action="store_true", help="Skip matplotlib PNG export.")
    args = parser.parse_args()

    if args.points < 2:
        print("error: --points must be at least 2", file=sys.stderr)
        return 2

    exe: Path = args.exe
    if not exe.is_file():
        print(
            "error: aerosim_parametric_run not found:\n"
            f"  {exe}\n"
            "Build it with CMake, e.g.\n"
            "  cmake --build build/cmake-unix -j --target aerosim_parametric_run",
            file=sys.stderr,
        )
        return 2

    study_fn = STUDIES[args.study]
    study_id, sweep_key, y_metric, sweep_values, base_overrides, xlabel, ytitle = study_fn(args.points, args.seed)

    out_dir = args.out_dir / study_id
    csv_path = out_dir / "run_results.csv"
    plot_path = out_dir / "trade_plot.png"

    rows: list[dict] = []
    xs: list[float] = []
    ys: list[float] = []

    print(f"Study: {study_id}")
    print(f"Sweep: {sweep_key}  →  metric: {y_metric}")
    print(f"Writing: {csv_path}")

    for i, v in enumerate(sweep_values):
        ov = dict(base_overrides)
        ov[sweep_key] = v
        j = run_one_simulation(exe, run_id=i, seed=args.seed, overrides=ov)
        j["study"] = study_id
        j["sweep_param"] = sweep_key
        j["sweep_value"] = float(v)
        rows.append(j)

        xs.append(float(v))
        # mission_altitude_ok arrives as bool from JSON.loads — coerce to 0/1 for plotting.
        yraw = j.get(y_metric)
        if isinstance(yraw, bool):
            ys.append(1.0 if yraw else 0.0)
        else:
            ys.append(float(yraw))

        if (i + 1) % max(1, args.points // 5) == 0 or i == 0 or i + 1 == args.points:
            print(f"  progress {i + 1}/{args.points} …", flush=True)

    fields = collect_fieldnames(rows)
    write_csv(csv_path, rows, fields)

    if not args.no_plots:
        ok = try_plot_xy(xs, ys, title=study_id.replace("_", " ").title(), xlabel=xlabel, ylabel=ytitle, out_png=plot_path)
        if ok:
            print(f"Wrote plot: {plot_path}")
        else:
            print("matplotlib not installed — skipped plot (use a venv + pip install matplotlib).", file=sys.stderr)
    else:
        print("Plots skipped (--no-plots).")

    print_short_summary(study_id, sweep_key, xs, y_metric, ys)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
