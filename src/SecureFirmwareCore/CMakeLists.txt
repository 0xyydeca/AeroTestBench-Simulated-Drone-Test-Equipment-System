cmake_minimum_required(VERSION 3.15)
if(POLICY CMP0135)
    cmake_policy(SET CMP0135 NEW)
endif()
project(SecureFirmwareCore LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

find_package(OpenSSL REQUIRED)

include(FetchContent)
FetchContent_Declare(
    nlohmann_json
    URL https://github.com/nlohmann/json/releases/download/v3.11.3/json.tar.xz
    DOWNLOAD_EXTRACT_TIMESTAMP TRUE
)
FetchContent_MakeAvailable(nlohmann_json)

add_library(SecureFirmwareCore SHARED
    src/sfc_core.cpp
)

target_include_directories(SecureFirmwareCore
    PUBLIC
        ${CMAKE_CURRENT_SOURCE_DIR}/include
    PRIVATE
        ${nlohmann_json_SOURCE_DIR}/include
)

target_link_libraries(SecureFirmwareCore PRIVATE OpenSSL::Crypto)

target_compile_definitions(SecureFirmwareCore PRIVATE SFC_BUILD_SHARED)

set_target_properties(SecureFirmwareCore PROPERTIES
    OUTPUT_NAME "SecureFirmwareCore"
    PREFIX ""
)
