namespace AeroTestBench.Core.Enums;

/// <summary>
/// High-level health of a **recorded real-drone video** analysis for the test station (not a live RF link state).
/// </summary>
public enum RealDroneConnectionStatus
{
    /// <summary>Heuristics indicate the recording looks smooth enough for typical lab use.</summary>
    Pass,

    /// <summary>FPS, dropouts, or quality score suggest caution — review notes and CSV.</summary>
    Warn,

    /// <summary>The file could not be analyzed or produced no decodable frames.</summary>
    Fail,
}
