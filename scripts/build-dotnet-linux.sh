#!/usr/bin/env bash
# Build .NET projects that run on Linux (excludes WPF Dashboard via solution filter).
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CFG="${DOTNET_CFG:-Release}"
dotnet build "${ROOT}/AeroTestBench.Linux.slnf" -c "${CFG}" "$@"
