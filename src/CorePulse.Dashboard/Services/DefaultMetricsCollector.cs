using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace CorePulse.Dashboard.Services;

/// <summary>Coletor de métricas default — acumula em memória (in-process).</summary>
public sealed class DefaultMetricsCollector : IMetricsCollector
{
    private long _producedCount;
    private long _consumedCount;
    private long _dlqCount;
    private long _outboxBacklog;
    private long _inflightCount;

    private readonly ConcurrentQueue<(DateTimeOffset Time, MetricsSnapshot Snapshot)> _history = new();

    public void IncrementProduced() => Interlocked.Increment(ref _producedCount);
    public void IncrementConsumed() => Interlocked.Increment(ref _consumedCount);
    public void IncrementDlq() => Interlocked.Increment(ref _dlqCount);
    public void UpdateOutboxBacklog(long value) => Interlocked.Exchange(ref _outboxBacklog, value);
    public void UpdateInflight(long value) => Interlocked.Exchange(ref _inflightCount, value);

    public MetricsSnapshot GetSnapshot()
    {
        var snap = new MetricsSnapshot(
            ProducedCount: Interlocked.Read(ref _producedCount),
            ConsumedCount: Interlocked.Read(ref _consumedCount),
            DlqCount: Interlocked.Read(ref _dlqCount),
            OutboxBacklog: Interlocked.Read(ref _outboxBacklog),
            DurationP95Ms: 0,
            InflightCount: Interlocked.Read(ref _inflightCount));

        _history.Enqueue((DateTimeOffset.UtcNow, snap));
        while (_history.TryPeek(out var oldest) && oldest.Time < DateTimeOffset.UtcNow.AddSeconds(-120))
            _history.TryDequeue(out _);

        return snap;
    }

    public IReadOnlyList<MetricsSnapshot> GetHistory(int seconds = 60)
    {
        var cutoff = DateTimeOffset.UtcNow.AddSeconds(-seconds);
        return _history.Where(h => h.Time > cutoff).Select(h => h.Snapshot).ToList();
    }
}
