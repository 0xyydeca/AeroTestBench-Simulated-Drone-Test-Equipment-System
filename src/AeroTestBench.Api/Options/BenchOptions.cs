namespace AeroTestBench.Api.Options;

/// <summary>Configuration for in-memory bench data shown by the REST API.</summary>
public sealed class BenchOptions
{
    public const string SectionName = "Bench";

    /// <summary>
    /// When true, the API seeds one telemetry frame and a boot test result on startup so GET routes
    /// return sample data without the test station. When false, telemetry starts empty until ingested or configured.
    /// </summary>
    public bool SeedDemoDataOnStartup { get; set; } = false;
}


