using AeroTestBench.Core.Models;

namespace AeroTestBench.Core.Embedded;

/// <summary>
/// Fixed-size ring buffer of recent <see cref="TelemetryFrame"/> samples (embedded-style bounded RAM).
/// </summary>
public sealed class TelemetryRingBuffer
{
    private readonly object _sync = new();
    private readonly TelemetryFrame?[] _slots;
    private readonly int _capacity;
    private int _head;
    private int _count;

    public TelemetryRingBuffer(int capacity = 100)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
        _slots = new TelemetryFrame[capacity];
    }

    public int Capacity => _capacity;

    public int Count
    {
        get
        {
            lock (_sync)
                return _count;
        }
    }

    /// <summary>Push one frame (oldest overwritten when full).</summary>
    public void Push(in TelemetryFrame frame)
    {
        lock (_sync)
        {
            _slots[_head] = frame;
            _head = (_head + 1) % _capacity;
            if (_count < _capacity)
                _count++;
        }
    }

    /// <summary>Copies newest-first snapshot (up to <paramref name="max"/>).</summary>
    public IReadOnlyList<TelemetryFrame> SnapshotNewestFirst(int max)
    {
        lock (_sync)
        {
            var take = Math.Min(max, _count);
            if (take == 0)
                return Array.Empty<TelemetryFrame>();

            var list = new List<TelemetryFrame>(take);
            var idx = (_head - 1 + _capacity) % _capacity;
            for (var i = 0; i < take; i++)
            {
                var f = _slots[idx];
                if (f is not null)
                    list.Add(f);
                idx = (idx - 1 + _capacity) % _capacity;
            }

            return list;
        }
    }

    public void ResetForTests()
    {
        lock (_sync)
        {
            Array.Clear(_slots, 0, _slots.Length);
            _head = 0;
            _count = 0;
        }
    }
}
