#!/usr/bin/env bash
# Test station (UDP ingest + operator TCP client). Run from repo root context.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "${ROOT}"
exec dotnet run --project src/AeroTestBench.TestStation/AeroTestBench.TestStation.csproj -- "$@"
