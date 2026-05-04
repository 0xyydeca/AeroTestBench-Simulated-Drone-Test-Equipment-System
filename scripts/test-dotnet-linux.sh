#!/usr/bin/env bash
# Run xUnit tests on Linux (same solution filter as build-dotnet-linux.sh).
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CFG="${DOTNET_CFG:-Release}"
dotnet test "${ROOT}/AeroTestBench.Linux.slnf" -c "${CFG}" "$@"
