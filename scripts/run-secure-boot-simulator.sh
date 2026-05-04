#!/usr/bin/env bash
# Secure-boot simulator CLI (expects ./firmware relative to cwd unless overridden by project args).
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "${ROOT}"
exec dotnet run --project src/AeroTestBench.SecureBootSimulator/AeroTestBench.SecureBootSimulator.csproj -- "$@"
