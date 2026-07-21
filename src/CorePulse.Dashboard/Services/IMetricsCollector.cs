using System.Collections.Generic;

namespace CorePulse.Dashboard;

/// <summary>Snapshot de métricas do CorePulse.</summary>
public sealed record MetricsSnapshot(
    long ProducedCount,
    long ConsumedCount,
    long DlqCount,
    long OutboxBacklog,
    double DurationP95Ms,
    double InflightCount);

/// <summary>Coletor de métricas live do CorePulse.</summary>
public interface IMetricsCollector
{
    /// <summary>Obtém snapshot atual das métricas.</summary>
    MetricsSnapshot GetSnapshot();

    /// <summary>Obtém histórico de pontos para sparkline (últimos N segundos).</summary>
    IReadOnlyList<MetricsSnapshot> GetHistory(int seconds = 60);
}
