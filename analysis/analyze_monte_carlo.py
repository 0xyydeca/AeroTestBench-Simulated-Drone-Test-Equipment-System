#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Read **`monte_carlo_results.csv`**, print **summary statistics**, and save simple **matplotlib** plots.

Design goals:
  - **No pandas required** — we use the standard library **`csv`** module so the script runs on a
    fresh Python install (many classroom machines use PEP 668 and block `pip install` globally).
  - **matplotlib** is optional for plots: use `--no-plots` to only print numbers, or install
    matplotlib in a **virtual environment** (recommended on macOS/Homebrew Python):

      python3 -m venv .venv
      source .venv/bin/activate   # Windows: .venv\\Scripts\\activate
      pip install matplotlib
      python3 analysis/analyze_monte_carlo.py

Example:
  python3 analysis/analyze_monte_carlo.py
  python3 analysis/analyze_monte_carlo.py --csv data/monte_carlo/monte_carlo_results.csv --plots-dir data/monte_carlo/plots
"""

from __future__ import annotations

import argparse
import csv
import math
import statistics
import sys
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_CSV = REPO_ROOT / "data" / "monte_carlo" / "monte_carlo_results.csv"
DEFAULT_PLOTS_DIR = REPO_ROOT / "data" / "monte_carlo" / "plots"


def load_rows(csv_path: Path) -> list[dict[str, str]]:
    with csv_path.open(newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def col_float(rows: list[dict[str, str]], name: str) -> list[float]:
    out: list[float] = []
    for r in rows:
        if name not in r or r[name] == "":
            continue
        try:
            out.append(float(r[name]))
        except ValueError:
            continue
    return out


def percentile_linear(sorted_vals: list[float], p: float) -> float:
    """
    Linear-interpolated percentile, p in [0, 100].
    `sorted_vals` must be sorted ascending.
    """
    if not sorted_vals:
        return float("nan")
    if len(sorted_vals) == 1:
        return sorted_vals[0]
    k = (len(sorted_vals) - 1) * (p / 100.0)
    lo = int(math.floor(k))
    hi = int(math.ceil(k))
    w = k - lo
    return sorted_vals[lo] * (1.0 - w) + sorted_vals[hi] * w


def summarize(name: str, values: list[float], percentiles: list[float]) -> None:
    if not values:
        print(f"=== {name} ===\n  (no numeric data)\n")
        return
    xs = sorted(values)
    print(f"=== {name} ===")
    print(f"  count: {len(values)}")
    print(f"  mean : {statistics.mean(values):.6g}")
    if len(values) >= 2:
        print(f"  std  : {statistics.stdev(values):.6g}")
    else:
        print("  std  : n/a (need ≥2 rows)")
    print(f"  min  : {xs[0]:.6g}")
    print(f"  max  : {xs[-1]:.6g}")
    for p in percentiles:
        print(f"  p{p:02.0f}: {percentile_linear(xs, p):.6g}")
    print()


def parse_success(rows: list[dict[str, str]]) -> list[bool] | None:
    if not rows or "success" not in rows[0]:
        return None
    out: list[bool] = []
    for r in rows:
        v = str(r.get("success", "")).strip().lower()
        out.append(v in ("true", "1", "yes"))
    return out


def main() -> int:
    parser = argparse.ArgumentParser(description="Summarize and plot Monte Carlo CSV output.")
    parser.add_argument("--csv", type=Path, default=DEFAULT_CSV, help="Input CSV from run_monte_carlo.py")
    parser.add_argument(
        "--plots-dir",
        type=Path,
        default=DEFAULT_PLOTS_DIR,
        help="Directory for PNG figures (created if missing).",
    )
    parser.add_argument(
        "--no-plots",
        action="store_true",
        help="Skip matplotlib figures (statistics only).",
    )
    args = parser.parse_args()

    csv_path: Path = args.csv
    if not csv_path.is_file():
        print(f"error: CSV not found: {csv_path}\nRun analysis/run_monte_carlo.py first.", file=sys.stderr)
        return 1

    rows = load_rows(csv_path)
    if not rows:
        print("error: CSV has no data rows.", file=sys.stderr)
        return 1

    print(f"Loaded {len(rows)} rows from:\n  {csv_path}\n")

    ok_flags = parse_success(rows)
    if ok_flags is not None:
        failures = sum(1 for x in ok_flags if not x)
        failure_rate = failures / len(ok_flags)
        print(f"Failure rate (success == false): {failure_rate:.4f}  ({failure_rate * 100:.2f}%)\n")
    else:
        print("Column `success` not found — skipping failure rate.\n")

    percentiles = [5, 25, 50, 75, 95]
    numeric_cols = [
        "flight_duration_s",
        "final_altitude_error_m",
        "max_temperature_c",
        "min_battery_soc",
        "avg_abs_control_error_m",
    ]
    for col in numeric_cols:
        if col not in rows[0]:
            continue
        summarize(col, col_float(rows, col), percentiles)

    if args.no_plots:
        print("Skipping plots (--no-plots).")
        return 0

    try:
        import matplotlib

        matplotlib.use("Agg")
        import matplotlib.pyplot as plt
    except ImportError:
        print(
            "matplotlib not installed — skipping plots.\n"
            "Install in a virtual environment:\n"
            "  python3 -m venv .venv && source .venv/bin/activate && pip install matplotlib",
            file=sys.stderr,
        )
        return 0

    plots_dir: Path = args.plots_dir
    plots_dir.mkdir(parents=True, exist_ok=True)

    def save_hist(values: list[float], title: str, fname: str, xlabel: str) -> None:
        if len(values) < 2:
            return
        fig, ax = plt.subplots(figsize=(7, 4))
        bins = min(30, max(8, len(values) // 3))
        ax.hist(values, bins=bins, color="#3366cc", edgecolor="white")
        ax.set_title(title)
        ax.set_xlabel(xlabel)
        ax.set_ylabel("count")
        fig.tight_layout()
        path = plots_dir / fname
        fig.savefig(path, dpi=120)
        plt.close(fig)
        print(f"Wrote plot: {path}")

    fe = col_float(rows, "final_altitude_error_m")
    if fe:
        save_hist(fe, "Final altitude error (last step)", "hist_final_altitude_error_m.png", "meters")

    mb = col_float(rows, "min_battery_soc")
    if mb:
        save_hist(mb, "Minimum battery SOC during run", "hist_min_battery_soc.png", "SOC [0–1]")

    ae = col_float(rows, "avg_abs_control_error_m")
    if ae:
        save_hist(ae, "Average |altitude control error|", "hist_avg_abs_control_error_m.png", "meters")

    pairs: list[tuple[float, float]] = []
    for r in rows:
        try:
            pairs.append((float(r["mass_kg"]), float(r["final_altitude_error_m"])))
        except (KeyError, ValueError, TypeError):
            continue
    if pairs:
        mass_x = [p[0] for p in pairs]
        fe_y = [p[1] for p in pairs]
        fig, ax = plt.subplots(figsize=(7, 4))
        ax.scatter(mass_x, fe_y, s=22, alpha=0.65, c="#cc6633", edgecolors="none")
        ax.set_title("Sampled mass vs final altitude error")
        ax.set_xlabel("mass [kg]")
        ax.set_ylabel("final altitude error [m]")
        fig.tight_layout()
        p = plots_dir / "scatter_mass_vs_final_altitude_error.png"
        fig.savefig(p, dpi=120)
        plt.close(fig)
        print(f"Wrote plot: {p}")

    print("\nAnalysis complete.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
