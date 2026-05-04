namespace AeroTestBench.TestStation;

/// <summary>Entry point — logic lives in <see cref="StationApplication"/> and supporting types.</summary>
public static class Program
{
    public static Task Main(string[] args) => StationApplication.RunAsync(args);
}
