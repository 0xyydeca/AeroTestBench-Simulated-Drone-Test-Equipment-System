# AeroTestBench — common Unix makefile (embedded-style: cmake + dotnet + optional Python).
# Run `make help` from the repository root.

SHELL := /bin/bash
ROOT := $(abspath $(dir $(lastword $(MAKEFILE_LIST))))
CMAKE ?= cmake
BUILD_TYPE ?= Release
CMAKE_BUILD_DIR := $(ROOT)/build/cmake-unix
DOTNET_SLN := $(ROOT)/AeroTestBench.Linux.slnf
DOTNET_CFG ?= Release

.PHONY: help all native dotnet-build dotnet-test native-test embedded-core-test aerosim-sim-demo aerosim-fd-test aerosim-altitude-test aerosim-sensor-test aerosecure-bench security-harness clean check-env

help:
	@echo "AeroTestBench — Unix targets"
	@echo ""
	@echo "  make native          CMake superbuild: NativeDriver + SecureFirmwareCore + AeroSecureBench.SecureFirmwareCore -> $(CMAKE_BUILD_DIR)/"
	@echo "  make dotnet-build    dotnet build (Linux filter; excludes WPF Dashboard)"
	@echo "  make dotnet-test     dotnet test  (same filter)"
	@echo "  make embedded-core-test  run embedded_core_tests (needs: make native)"
	@echo "  make aerosim-sim-demo    build + run AeroSimBench CSV demo (needs: make native)"
	@echo "  make aerosim-fd-test     run FlightDynamicsModel unit harness (needs: make native)"
	@echo "  make aerosim-altitude-test  run PID + altitude hold tests (needs: make native)"
	@echo "  make aerosim-sensor-test    run SensorModel + filter tests (needs: make native)"
	@echo "  make native-test     python3 tools/test_secure_firmware_core.py (needs: make native)"
	@echo "  make aerosecure-bench  run aerosecure_security_benchmark (needs: make native)"
	@echo "  make security-harness  python3 tools/security_test_harness.py (needs: make native)"
	@echo "  make all             native + dotnet-build"
	@echo "  make clean           remove CMake tree + dotnet clean"
	@echo "  make check-env       print expected tools (see docs/LINUX.md)"
	@echo ""
	@echo "Shell scripts (repo root): scripts/build-cpp.sh, scripts/build-dotnet-linux.sh,"
	@echo "  scripts/run-device.sh, scripts/run-station.sh, scripts/run-api.sh"

check-env:
	@command -v dotnet >/dev/null 2>&1 && echo "dotnet: $$(dotnet --version)" || echo "dotnet: MISSING (.NET 8 SDK)"
	@command -v cmake >/dev/null 2>&1 && echo "cmake: $$(cmake --version | head -1)" || echo "cmake: MISSING"
	@command -v python3 >/dev/null 2>&1 && echo "python3: $$(python3 --version)" || echo "python3: MISSING (optional tests)"
	@echo "OpenSSL headers: required for SecureFirmwareCore (e.g. libssl-dev on Debian)"

native:
	$(CMAKE) -S "$(ROOT)" -B "$(CMAKE_BUILD_DIR)" -DCMAKE_BUILD_TYPE=$(BUILD_TYPE)
	$(CMAKE) --build "$(CMAKE_BUILD_DIR)" -j

dotnet-build:
	dotnet build "$(DOTNET_SLN)" -c $(DOTNET_CFG)

dotnet-test:
	dotnet test "$(DOTNET_SLN)" -c $(DOTNET_CFG)

embedded-core-test: native
	"$(CMAKE_BUILD_DIR)/AeroTestBench.EmbeddedCore/embedded_core_tests"

aerosim-sim-demo: native
	"$(CMAKE_BUILD_DIR)/AeroSimBench.SimulationCore/aerosimbench_sim_demo" /tmp/aerosimbench_demo.csv
	@echo "Wrote /tmp/aerosimbench_demo.csv"

aerosim-fd-test: native
	"$(CMAKE_BUILD_DIR)/AeroSimBench.SimulationCore/aerosim_flight_dynamics_tests"

aerosim-altitude-test: native
	"$(CMAKE_BUILD_DIR)/AeroSimBench.SimulationCore/aerosim_altitude_hold_tests"

aerosim-sensor-test: native
	"$(CMAKE_BUILD_DIR)/AeroSimBench.SimulationCore/aerosim_sensor_filter_tests"

native-test: native
	cd "$(ROOT)" && python3 tools/test_secure_firmware_core.py

aerosecure-bench: native
	"$(CMAKE_BUILD_DIR)/AeroSecureBench.SecureFirmwareCore/aerosecure_security_benchmark"

security-harness: native
	cd "$(ROOT)" && python3 tools/security_test_harness.py

all: native dotnet-build

clean:
	@if [ -d "$(CMAKE_BUILD_DIR)" ]; then $(CMAKE) --build "$(CMAKE_BUILD_DIR)" --target clean 2>/dev/null || true; rm -rf "$(CMAKE_BUILD_DIR)"; fi
	dotnet clean "$(DOTNET_SLN)" -c $(DOTNET_CFG) || true
