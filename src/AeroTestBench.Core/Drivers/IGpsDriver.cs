namespace AeroTestBench.Core.Drivers;

/// <summary>Hardware abstraction for GNSS position and speed-over-ground.</summary>
public interface IGpsDriver
{
    string DriverName { get; }

    GpsSample Read();
}
