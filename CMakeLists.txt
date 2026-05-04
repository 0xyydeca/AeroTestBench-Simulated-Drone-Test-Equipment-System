# Root CMake superbuild — optional native C++ libraries (Unix-friendly workflow).
# Does not build .NET; use Makefile targets `dotnet-build` / `dotnet-test` or scripts/build-dotnet-linux.sh.
cmake_minimum_required(VERSION 3.15)
if(POLICY CMP0135)
    cmake_policy(SET CMP0135 NEW)
endif()

project(AeroTestBench_Native LANGUAGES CXX)

add_subdirectory(src/AeroTestBench.NativeDriver AeroTestBench.NativeDriver)
add_subdirectory(src/SecureFirmwareCore SecureFirmwareCore)
add_subdirectory(src/AeroSecureBench.SecureFirmwareCore AeroSecureBench.SecureFirmwareCore)
add_subdirectory(src/AeroTestBench.EmbeddedCore AeroTestBench.EmbeddedCore)
add_subdirectory(src/AeroSimBench.SimulationCore AeroSimBench.SimulationCore)
