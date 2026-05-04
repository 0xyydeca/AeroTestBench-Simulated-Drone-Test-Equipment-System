using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace AeroTestBench.DeviceSimulator;

/// <summary>
/// P/Invoke bridge to the optional C++ <c>AeroTestBench.NativeDriver</c> shared library.
/// If the library is missing or <see cref="ForceManagedFallback"/> is true, callers keep using pure C# simulation.
/// </summary>
/// <remarks>
/// <para>
/// We register <see cref="NativeLibrary.SetDllImportResolver"/> so the CLR can find the correct file name per OS
/// (<c>.dll</c>, <c>.so</c>, <c>.dylib</c>) next to the simulator executable. Copy the CMake build output there after building native code.
/// </para>
/// </remarks>
internal static class NativeDriverInterop
{
    private const string LibraryFileName = "AeroTestBench.NativeDriver";

    /// <summary>When true, never loads native code (e.g. <c>--no-native</c> CLI flag).</summary>
    public static bool ForceManagedFallback { get; set; }

    private static int _resolverRegistered;
    private static readonly object ProbeLock = new();
    private static bool? _nativeProbeComplete;

    /// <summary>Must run early in <c>Program.Main</c> before the first P/Invoke on this assembly.</summary>
    public static void EnsureResolverRegistered()
    {
        if (Interlocked.Exchange(ref _resolverRegistered, 1) != 0)
            return;

        NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), ResolveLibrary);
    }

    private static IntPtr ResolveLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, LibraryFileName, StringComparison.Ordinal))
            return IntPtr.Zero;

        foreach (var file in GetProbeFileNames())
        {
            var path = Path.Combine(AppContext.BaseDirectory, file);
            if (File.Exists(path) && NativeLibrary.TryLoad(path, out var handle))
                return handle;
        }

        return IntPtr.Zero;
    }

    private static IEnumerable<string> GetProbeFileNames()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return "AeroTestBench.NativeDriver.dll";
            yield break;
        }

        if (OperatingSystem.IsMacOS())
        {
            yield return "AeroTestBench.NativeDriver.dylib";
            yield return "libAeroTestBench.NativeDriver.dylib";
            yield break;
        }

        yield return "AeroTestBench.NativeDriver.so";
        yield return "libAeroTestBench.NativeDriver.so";
    }

    /// <summary>True when the native exports were resolved and a probe call succeeded.</summary>
    public static bool IsNativeDriverLoaded
    {
        get
        {
            if (ForceManagedFallback)
                return false;

            EnsureResolverRegistered();

            lock (ProbeLock)
            {
                if (_nativeProbeComplete.HasValue)
                    return _nativeProbeComplete.Value;

                try
                {
                    _ = GetSimulatedTemperature();
                    _nativeProbeComplete = true;
                }
                catch (DllNotFoundException)
                {
                    _nativeProbeComplete = false;
                }
                catch (EntryPointNotFoundException)
                {
                    _nativeProbeComplete = false;
                }
                catch (BadImageFormatException)
                {
                    _nativeProbeComplete = false;
                }

                return _nativeProbeComplete.Value;
            }
        }
    }

    [DllImport(LibraryFileName, EntryPoint = "GetSimulatedTemperature", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern double GetSimulatedTemperature();

    [DllImport(LibraryFileName, EntryPoint = "GetSimulatedMotorRpm", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern double GetSimulatedMotorRpm();

    [DllImport(LibraryFileName, EntryPoint = "GetSimulatedBatteryVoltage", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern double GetSimulatedBatteryVoltage();

    public static double? TryGetNativeTemperature() =>
        IsNativeDriverLoaded ? GetSimulatedTemperature() : null;

    public static double? TryGetNativeMotorRpm() =>
        IsNativeDriverLoaded ? GetSimulatedMotorRpm() : null;

    public static double? TryGetNativeBatteryVoltage() =>
        IsNativeDriverLoaded ? GetSimulatedBatteryVoltage() : null;
}
