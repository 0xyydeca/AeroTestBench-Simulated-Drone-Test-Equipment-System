add_library(AeroTestBenchEmbeddedCore STATIC
    src/device_state.cpp
)
target_include_directories(AeroTestBenchEmbeddedCore PUBLIC
    ${CMAKE_CURRENT_SOURCE_DIR}/include
)
target_compile_features(AeroTestBenchEmbeddedCore PUBLIC cxx_std_17)

add_executable(embedded_core_tests
    tests/embedded_core_tests.cpp
)
target_link_libraries(embedded_core_tests PRIVATE AeroTestBenchEmbeddedCore)
target_compile_features(embedded_core_tests PRIVATE cxx_std_17)
