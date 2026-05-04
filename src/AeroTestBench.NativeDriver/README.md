# AeroTestBench.NativeDriver (optional C++)

Small **shared library** exposing three **C-callable** functions used by the C# device simulator via **P/Invoke**.

This is **not** a real device driver (no kernel mode, no USB/PCI access). It demonstrates how factory or lab software sometimes links a **native** shim for vendor HALs, performance, or legacy C/C++ stacks.

## Build (CMake)

From this directory:

```bash
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build
```

Copy the produced shared library next to the **DeviceSimulator** binary (same folder as `AeroTestBench.DeviceSimulator.dll` / executable):

| OS | Typical output (with `PREFIX ""` in CMake) |
|----|----------------------------------------------|
| Windows | `build/Release/AeroTestBench.NativeDriver.dll` or `build/AeroTestBench.NativeDriver.dll` |
| macOS | `build/libAeroTestBench.NativeDriver.dylib` — **note:** CMake may still prefix `lib` depending on generator; copy the file that is produced and match the names in `NativeDriverInterop.cs` if you change them. |
| Linux | `build/libAeroTestBench.NativeDriver.so` |

If your CMake output name differs, either adjust CMake `OUTPUT_NAME`/`PREFIX` or add the filename to the probe list in `NativeDriverInterop.cs`.

## API (C)

- `double GetSimulatedTemperature(void);`
- `double GetSimulatedMotorRpm(void);`
- `double GetSimulatedBatteryVoltage(void);`

See `include/aero_native_driver.h`.
