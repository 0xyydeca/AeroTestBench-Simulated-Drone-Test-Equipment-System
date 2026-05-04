#!/usr/bin/env bash
# Device simulator (UDP telemetry + TCP commands). Run from repo root context.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "${ROOT}"
exec dotnet run --project src/AeroTestBench.DeviceSimulator/AeroTestBench.DeviceSimulator.csproj -- "$@"
