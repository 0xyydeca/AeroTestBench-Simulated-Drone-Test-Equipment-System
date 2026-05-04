# AeroSimBench.SimulationCore — C++17 educational physics loop (civilian use only).
add_library(AeroSimBenchSimulationCore STATIC
    src/environment_model.cpp
    src/motor_model.cpp
    src/flight_dynamics_model.cpp
    src/pid_controller.cpp
    src/altitude_hold_controller.cpp
    src/low_pass_filter.cpp
    src/moving_average_filter.cpp
    src/sensor_model.cpp
    src/simulation_result.cpp
    src/simulation_runner.cpp
    src/csv_result_writer.cpp
)

target_include_directories(AeroSimBenchSimulationCore PUBLIC
    ${CMAKE_CURRENT_SOURCE_DIR}/include
)

target_compile_features(AeroSimBenchSimulationCore PUBLIC cxx_std_17)

add_executable(aerosimbench_sim_demo
    tools/sim_demo_main.cpp
)
target_link_libraries(aerosimbench_sim_demo PRIVATE AeroSimBenchSimulationCore)
target_compile_features(aerosimbench_sim_demo PRIVATE cxx_std_17)

# Parametric single-run for Monte Carlo (stdout: one JSON line).
add_executable(aerosim_parametric_run
    tools/parametric_run_main.cpp
)
target_link_libraries(aerosim_parametric_run PRIVATE AeroSimBenchSimulationCore)
target_compile_features(aerosim_parametric_run PRIVATE cxx_std_17)

add_executable(aerosim_flight_dynamics_tests
    tests/flight_dynamics_model_tests.cpp
)
target_link_libraries(aerosim_flight_dynamics_tests PRIVATE AeroSimBenchSimulationCore)
target_compile_features(aerosim_flight_dynamics_tests PRIVATE cxx_std_17)

add_executable(aerosim_altitude_hold_tests
    tests/altitude_hold_controller_tests.cpp
)
target_link_libraries(aerosim_altitude_hold_tests PRIVATE AeroSimBenchSimulationCore)
target_compile_features(aerosim_altitude_hold_tests PRIVATE cxx_std_17)

add_executable(aerosim_sensor_filter_tests
    tests/sensor_filter_tests.cpp
)
target_link_libraries(aerosim_sensor_filter_tests PRIVATE AeroSimBenchSimulationCore)
target_compile_features(aerosim_sensor_filter_tests PRIVATE cxx_std_17)
