#!/usr/bin/env bash
# ASP.NET Core API. Run from repo root context.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "${ROOT}"
exec dotnet run --project src/AeroTestBench.Api/AeroTestBench.Api.csproj -- "$@"
