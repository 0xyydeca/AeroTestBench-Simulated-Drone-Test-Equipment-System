namespace AeroTestBench.RealDrone.Stream;

/// <summary>Root JSON shape for <c>config/real_drone_stream_candidates.json</c>.</summary>
public sealed class RealDroneStreamCandidatesDocument
{
    public string? About { get; init; }

    /// <summary>Populated from the JSON <c>candidates</c> array.</summary>
    public List<StreamEndpointCandidate> Candidates { get; init; } = new();
}
