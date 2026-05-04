#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Monte Carlo driver for **AeroSimBench.SimulationCore**.

What this script does (big picture):
  1. Pick random **vehicle**, **environment**, **sensor**, and **controller** parameters.
  2. For each trial, run the native **`aerosim_parametric_run`** binary once.
  3. That program flies the toy altitude-hold sim and prints **one JSON line** with metrics.
  4. We append each trial as a **row in a CSV** so you can analyze in Excel, pandas, or MATLAB.

Prerequisites:
  - Build the C++ superbuild first (see repo `README.md` / `docs/LINUX.md`), so that
    `build/cmake-unix/AeroSimBench.SimulationCore/aerosim_parametric_run` exists.
  - Python 3.9+ recommended (uses `pathlib`, `subprocess`, `json` only — **no pip packages** here).

Per-run **`success`** (see `tools/parametric_run_main.cpp`): all sampled truth states finite,
**min_battery_soc > 0.02**, **max_temperature_c < 100 °C**, and finite altitude-error metrics.
Tune thresholds there if your study needs stricter or looser gates.

Example:
  python3 analysis/run_monte_carlo.py --runs 50 --seed 7
"""

from __future__ import annotations

import argparse
import csv
import json
import random
import subprocess
import sys
from pathlib import Path


# ---------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------

# This file lives in `analysis/`. The repository root is one level up.
REPO_ROOT = Path(__file__).resolve().parent.parent

# Default location of the C++ helper after a normal CMake superbuild on Linux/macOS.
DEFAULT_PARAMETRIC_EXE = (
    REPO_ROOT
    / "build"
    / "cmake-unix"
    / "AeroSimBench.SimulationCore"
    / "aerosim_parametric_run"
)

# Output CSV requested by the project brief.
DEFAULT_OUT_CSV = REPO_ROOT / "data" / "monte_carlo" / "monte_carlo_results.csv"


# ---------------------------------------------------------------------------
# Random sampling (beginner-friendly: plain `random`, one RNG with a seed)
# ---------------------------------------------------------------------------

def sample_trial_params(rng: random.Random) -> dict[str, float | int]:
    """
    Draw one set of randomized parameters.

    Each field name matches the CLI flag suffix used by `aerosim_parametric_run`
    (e.g. `--mass-kg`).

    Ranges are **illustrative** for teaching — tighten or widen them for your study.
    """
    return {
        # Vehicle / environment / energy
        "mass_kg": rng.uniform(0.85, 1.55),
        "wind_speed_ms": rng.uniform(-3.5, 3.5),  # along +X in the C++ toy model
        "drag_cd": rng.uniform(0.45, 1.05),
        "battery_energy_j": rng.uniform(35_000.0, 72_000.0),
        # `noise_scale` multiplies the default Gaussian sigmas in C++ (0 == perfect sensors).
        "noise_scale": rng.uniform(0.0, 1.8),
        # Inner PID on measured (filtered) altitude → normalized throttle [0,1]
        "kp": rng.uniform(0.38, 0.92),
        "ki": rng.uniform(0.05, 0.26),
        "kd": rng.uniform(0.12, 0.52),
    }


def build_command(
    exe: Path,
    run_id: int,
    trial_seed: int,
    params: dict[str, float | int],
    *,
    steps: int,
    dt: float,
    setpoint_m: float,
) -> list[str]:
    """Assemble argv for `subprocess.run` (list form avoids shell quoting issues)."""
    p = params
    return [
        str(exe),
        "--run-id",
        str(run_id),
        "--seed",
        str(trial_seed),
        "--steps",
        str(steps),
        "--dt",
        str(dt),
        "--setpoint-m",
        str(setpoint_m),
        "--mass-kg",
        str(p["mass_kg"]),
        "--drag-cd",
        str(p["drag_cd"]),
        "--battery-energy-j",
        str(p["battery_energy_j"]),
        "--wind-speed-ms",
        str(p["wind_speed_ms"]),
        "--noise-scale",
        str(p["noise_scale"]),
        "--kp",
        str(p["kp"]),
        "--ki",
        str(p["ki"]),
        "--kd",
        str(p["kd"]),
    ]


# Stable column order for the results CSV (header written once).
CSV_COLUMNS = [
    "run_id",
    "seed",
    "success",
    "mission_altitude_ok",
    "flight_duration_s",
    "final_altitude_error_m",
    "final_horizontal_position_error_m",
    "max_temperature_c",
    "min_battery_soc",
    "energy_used_soc_fraction",
    "avg_abs_control_error_m",
    "early_stop_triggered",
    "mass_kg",
    "wind_speed_ms",
    "drag_cd",
    "battery_energy_j",
    "noise_scale",
    "kp",
    "ki",
    "kd",
    "setpoint_m",
]


def main() -> int:
    parser = argparse.ArgumentParser(description="Monte Carlo batch for aerosim_parametric_run.")
    parser.add_argument(
        "--runs",
        type=int,
        default=40,
        help="Number of randomized trials (default: 40).",
    )
    parser.add_argument(
        "--master-seed",
        type=int,
        default=12345,
        help="Seed for Python's RNG (sampling parameters). Each trial also gets its own `--seed`.",
    )
    parser.add_argument(
        "--exe",
        type=Path,
        default=DEFAULT_PARAMETRIC_EXE,
        help="Path to aerosim_parametric_run (default: build/cmake-unix/.../aerosim_parametric_run).",
    )
    parser.add_argument(
        "--out",
        type=Path,
        default=DEFAULT_OUT_CSV,
        help="Output CSV path (default: data/monte_carlo/monte_carlo_results.csv).",
    )
    parser.add_argument("--steps", type=int, default=3000, help="Simulation steps per trial.")
    parser.add_argument("--dt", type=float, default=0.01, help="Fixed step [s].")
    parser.add_argument("--setpoint-m", type=float, default=8.0, help="Altitude setpoint [m].")
    args = parser.parse_args()

    if args.runs <= 0:
        print("error: --runs must be positive", file=sys.stderr)
        return 2

    exe: Path = args.exe
    if not exe.is_file():
        print(
            "error: parametric executable not found:\n"
            f"  {exe}\n"
            "Build the native target first, for example:\n"
            "  cmake -S . -B build/cmake-unix && cmake --build build/cmake-unix -j --target aerosim_parametric_run",
            file=sys.stderr,
        )
        return 2

    out_csv: Path = args.out
    out_csv.parent.mkdir(parents=True, exist_ok=True)

    rng = random.Random(args.master_seed)

    # Trial i uses a different C++ RNG seed so sensor noise streams differ even if masses match.
    base_trial_seed = rng.randrange(0, 2**31 - 1)

    print(f"Writing {args.runs} trials to:\n  {out_csv}")
    print(f"Using executable:\n  {exe}")

    with out_csv.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=CSV_COLUMNS)
        writer.writeheader()

        for run_id in range(args.runs):
            params = sample_trial_params(rng)
            trial_seed = (base_trial_seed + run_id) % (2**32)

            cmd = build_command(
                exe,
                run_id,
                trial_seed,
                params,
                steps=args.steps,
                dt=args.dt,
                setpoint_m=args.setpoint_m,
            )

            # Run the C++ helper. We capture stdout to parse the JSON line.
            proc = subprocess.run(
                cmd,
                cwd=str(REPO_ROOT),
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                check=False,
            )

            if proc.returncode != 0:
                print(f"\n[run_id={run_id}] subprocess failed (code {proc.returncode})", file=sys.stderr)
                print(proc.stderr, file=sys.stderr)
                return proc.returncode or 1

            line = proc.stdout.strip().splitlines()
            if not line:
                print(f"\n[run_id={run_id}] empty stdout from simulator", file=sys.stderr)
                return 1

            try:
                row = json.loads(line[-1])
            except json.JSONDecodeError as e:
                print(f"\n[run_id={run_id}] bad JSON:\n{line[-1]}", file=sys.stderr)
                print(e, file=sys.stderr)
                return 1

            # Ensure analysis columns exist even if C++ adds fields later.
            row_out = {k: row.get(k, "") for k in CSV_COLUMNS}
            # Normalize bool for CSV readability.
            if isinstance(row_out.get("success"), bool):
                row_out["success"] = str(row_out["success"])
            row_out["setpoint_m"] = args.setpoint_m

            writer.writerow(row_out)

            step = max(1, args.runs // 10)
            if run_id == 0 or (run_id + 1) % step == 0 or run_id + 1 == args.runs:
                print(f"  completed {run_id + 1}/{args.runs} …", flush=True)

    print("Done.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
