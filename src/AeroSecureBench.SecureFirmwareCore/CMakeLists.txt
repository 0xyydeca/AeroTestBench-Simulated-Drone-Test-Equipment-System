cmake_minimum_required(VERSION 3.15)
if(POLICY CMP0135)
    cmake_policy(SET CMP0135 NEW)
endif()

# CMake target name must be a valid identifier (no dots).
project(AeroSecureBench_SecureFirmwareCore LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

find_package(OpenSSL REQUIRED)

# Use Populate (not MakeAvailable): the root superbuild may already define target `nlohmann_json`
# from `SecureFirmwareCore`; nlohmann's CMake would collide on target names.
include(FetchContent)
FetchContent_Declare(
    nlohmann_json_aerosb
    URL https://github.com/nlohmann/json/releases/download/v3.11.3/json.tar.xz
    DOWNLOAD_EXTRACT_TIMESTAMP TRUE
)
FetchContent_GetProperties(nlohmann_json_aerosb)
if(NOT nlohmann_json_aerosb_POPULATED)
    FetchContent_Populate(nlohmann_json_aerosb)
endif()

add_library(aerosecure_firmware_cxx SHARED
    src/crypto_service.cpp
    src/dev_hmac_key_config.cpp
    src/replay_protection_service.cpp
    src/detail/wire_util.cpp
    src/secure_telemetry_packet.cpp
    src/secure_command_packet.cpp
    src/secure_telemetry_validator.cpp
    src/secure_command_validator.cpp
    src/secure_boot_verifier.cpp
)

target_include_directories(aerosecure_firmware_cxx
    PUBLIC
        ${CMAKE_CURRENT_SOURCE_DIR}/include
    PRIVATE
        "${nlohmann_json_aerosb_SOURCE_DIR}/include"
)

target_link_libraries(aerosecure_firmware_cxx PRIVATE OpenSSL::Crypto)

set_target_properties(aerosecure_firmware_cxx PROPERTIES
    OUTPUT_NAME "AeroSecureBench.SecureFirmwareCore"
    PREFIX ""
)

enable_testing()

add_executable(aerosecure_telemetry_tests
    tests/telemetry_packet_validator_tests.cpp
)
target_link_libraries(aerosecure_telemetry_tests PRIVATE aerosecure_firmware_cxx)
set_target_properties(aerosecure_telemetry_tests PROPERTIES
    BUILD_RPATH "$<TARGET_FILE_DIR:aerosecure_firmware_cxx>"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
)

add_test(NAME aerosecure_telemetry_tests COMMAND aerosecure_telemetry_tests)

add_executable(aerosecure_crypto_hmac_tests
    tests/crypto_service_telemetry_hmac_tests.cpp
)
target_link_libraries(aerosecure_crypto_hmac_tests PRIVATE aerosecure_firmware_cxx)
set_target_properties(aerosecure_crypto_hmac_tests PROPERTIES
    BUILD_RPATH "$<TARGET_FILE_DIR:aerosecure_firmware_cxx>"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
)

add_test(NAME aerosecure_crypto_hmac_tests COMMAND aerosecure_crypto_hmac_tests)

add_executable(aerosecure_replay_tests
    tests/replay_protection_service_tests.cpp
)
target_link_libraries(aerosecure_replay_tests PRIVATE aerosecure_firmware_cxx)
set_target_properties(aerosecure_replay_tests PROPERTIES
    BUILD_RPATH "$<TARGET_FILE_DIR:aerosecure_firmware_cxx>"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
)

add_test(NAME aerosecure_replay_tests COMMAND aerosecure_replay_tests)

add_executable(aerosecure_command_validator_tests
    tests/secure_command_validator_tests.cpp
)
target_link_libraries(aerosecure_command_validator_tests PRIVATE aerosecure_firmware_cxx)
set_target_properties(aerosecure_command_validator_tests PROPERTIES
    BUILD_RPATH "$<TARGET_FILE_DIR:aerosecure_firmware_cxx>"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
)

add_test(NAME aerosecure_command_validator_tests COMMAND aerosecure_command_validator_tests)

set(AEROSB_FIRMWARE_TEST_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../../firmware")
add_executable(aerosecure_secure_boot_tests
    tests/secure_boot_verifier_tests.cpp
)
target_link_libraries(aerosecure_secure_boot_tests PRIVATE aerosecure_firmware_cxx)
target_compile_definitions(aerosecure_secure_boot_tests PRIVATE
    "FIRMWARE_TEST_DIR=\"${AEROSB_FIRMWARE_TEST_DIR}\"")
set_target_properties(aerosecure_secure_boot_tests PROPERTIES
    BUILD_RPATH "$<TARGET_FILE_DIR:aerosecure_firmware_cxx>"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
)

add_test(NAME aerosecure_secure_boot_tests COMMAND aerosecure_secure_boot_tests)

set(AEROSB_BENCH_FIRMWARE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../../firmware")
add_executable(aerosecure_security_benchmark
    benchmarks/security_benchmark.cpp
)
target_link_libraries(aerosecure_security_benchmark PRIVATE aerosecure_firmware_cxx)
target_compile_definitions(aerosecure_security_benchmark PRIVATE
    "FIRMWARE_TEST_DIR=\"${AEROSB_BENCH_FIRMWARE_DIR}\"")
set_target_properties(aerosecure_security_benchmark PROPERTIES
    BUILD_RPATH "$<TARGET_FILE_DIR:aerosecure_firmware_cxx>"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
)

# Prints metrics; optional fail when AERO_ENFORCE_SEC_PERF=1 and telemetry mean > 5 ms (SEC-PERF-001 spirit).
add_test(
    NAME aerosecure_security_benchmark
    COMMAND aerosecure_security_benchmark
)
set_tests_properties(aerosecure_security_benchmark PROPERTIES
    ENVIRONMENT "AERO_ENFORCE_SEC_PERF=0"
)
