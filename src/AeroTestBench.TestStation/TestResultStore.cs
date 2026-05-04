using AeroTestBench.Core.Models;

namespace AeroTestBench.TestStation;

/// <summary>
/// Ring of <b>recent automated test results</b> (limit checks, diagnostics, etc.) kept in RAM
/// so operators can scroll back without a database during demos.
/// </summary>
public sealed class TestResultStore
{
    private readonly object _sync = new();
    private readonly int _capacity;
    private readonly List<TestResult> _results = new();

    public TestResultStore(int capacity = 200)
    {
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity));

        _capacity = capacity;
    }

    /// <summary>Appends a result and drops the oldest rows when over capacity.</summary>
    public void Add(TestResult result)
    {
        lock (_sync)
        {
            _results.Add(result);
            while (_results.Count > _capacity)
                _results.RemoveAt(0);
        }
    }

    /// <summary>Snapshot copy safe to read outside the store lock.</summary>
    public IReadOnlyList<TestResult> GetRecent()
    {
        lock (_sync)
            return _results.ToArray();
    }
}
