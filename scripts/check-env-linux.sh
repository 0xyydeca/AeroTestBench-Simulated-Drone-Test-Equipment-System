#!/usr/bin/env bash
# Quick sanity check for a typical Linux dev container or workstation.
set -euo pipefail
ok=0
have() { command -v "$1" >/dev/null 2>&1; }

have dotnet && echo "OK  dotnet $($(dotnet --version 2>/dev/null || echo '?'))" || { echo "MISS dotnet (.NET 8 SDK)"; ok=1; }
have cmake && echo "OK  $(cmake --version | head -1)" || { echo "MISS cmake"; ok=1; }
if have c++ || have g++; then echo "OK  C++ compiler present"; else echo "MISS g++ or c++ (e.g. build-essential)"; ok=1; fi
have python3 && echo "OK  $(python3 --version)" || echo "WARN python3 (optional for tools/test_secure_firmware_core.py)"

if pkg-config --exists openssl 2>/dev/null; then
  echo "OK  openssl (pkg-config)"
elif [ -f /usr/include/openssl/ssl.h ] || [ -f /usr/local/include/openssl/ssl.h ]; then
  echo "OK  openssl headers found"
else
  echo "WARN openssl dev headers not detected (install libssl-dev / openssl-devel for SecureFirmwareCore)"
fi

exit "$ok"
