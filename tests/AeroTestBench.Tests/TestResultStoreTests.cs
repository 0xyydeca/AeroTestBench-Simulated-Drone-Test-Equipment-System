using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.TestStation;

namespace AeroTestBench.Tests;

public sealed class TestResultStoreTests
{
    [Fact]
    public void GetRecent_when_empty_returns_empty_list_without_throwing()
    {
        var store = new TestResultStore();
        var recent = store.GetRecent();
        Assert.NotNull(recent);
        Assert.Empty(recent);
    }

    [Fact]
    public void Add_stores_results_and_getRecent_returns_them_in_order()
    {
        var store = new TestResultStore(capacity: 100);
        var t0 = DateTimeOffset.Parse("2026-01-15T10:00:00Z");
        var r1 = new TestResult("T-1", "First", TestOutcome.Pass, null, t0);
        var r2 = new TestResult("T-2", "Second", TestOutcome.Fail, "detail", t0.AddMinutes(1));

        store.Add(r1);
        store.Add(r2);

        var recent = store.GetRecent();
        Assert.Equal(2, recent.Count);
        Assert.Equal("T-1", recent[0].TestId);
        Assert.Equal("T-2", recent[1].TestId);
    }

    [Fact]
    public void Add_respects_capacity_dropping_oldest()
    {
        var store = new TestResultStore(capacity: 2);
        var baseTime = DateTimeOffset.Parse("2026-02-01T08:00:00Z");
        store.Add(new TestResult("A", "a", TestOutcome.Pass, null, baseTime));
        store.Add(new TestResult("B", "b", TestOutcome.Pass, null, baseTime.AddSeconds(1)));
        store.Add(new TestResult("C", "c", TestOutcome.Pass, null, baseTime.AddSeconds(2)));

        var recent = store.GetRecent();
        Assert.Equal(2, recent.Count);
        Assert.Equal("B", recent[0].TestId);
        Assert.Equal("C", recent[1].TestId);
    }
}
