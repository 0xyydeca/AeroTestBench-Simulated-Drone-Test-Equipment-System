cmake_minimum_required(VERSION 3.15)
project(AeroTestBench.NativeDriver LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# Shared library loaded at runtime by the C# device simulator (P/Invoke).
# With PREFIX "" we get AeroTestBench.NativeDriver.dll / .so / .dylib (no leading "lib" on Unix).
add_library(AeroTestBench.NativeDriver SHARED
    src/native_driver.cpp
)

target_include_directories(AeroTestBench.NativeDriver PUBLIC
    ${CMAKE_CURRENT_SOURCE_DIR}/include
)

set_target_properties(AeroTestBench.NativeDriver PROPERTIES
    OUTPUT_NAME "AeroTestBench.NativeDriver"
    PREFIX ""
)

# Export symbols from the shared object on all toolchains.
target_compile_definitions(AeroTestBench.NativeDriver PRIVATE AERO_NATIVE_EXPORTS)
