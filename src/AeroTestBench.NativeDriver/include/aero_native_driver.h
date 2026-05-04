#pragma once

/**
 * C ABI for the AeroTestBench optional native "hardware" shim.
 * Keep functions plain C so P/Invoke from C# is straightforward (no name mangling).
 */

#if defined(_WIN32) && defined(AERO_NATIVE_EXPORTS)
#define AERO_API __declspec(dllexport)
#elif defined(_WIN32)
#define AERO_API __declspec(dllimport)
#else
#define AERO_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

/** Returns a slowly varying simulated board temperature in °C. */
AERO_API double GetSimulatedTemperature(void);

/** Returns a slowly varying simulated motor speed in RPM. */
AERO_API double GetSimulatedMotorRpm(void);

/** Returns a simulated battery rail voltage in volts (demo range ~10.5–12.6 V style). */
AERO_API double GetSimulatedBatteryVoltage(void);

#ifdef __cplusplus
}
#endif
