using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CorePulse.Dashboard;

/// <summary>Mensagem do outbox para inspeção visual.</summary>
public sealed record OutboxMessageView(
    Guid Id, string MessageId, string Endpoint, string Type,
    int State, int DispatchAttempts, string? LastError,
    DateTimeOffset CreatedAt);

/// <summary>Inspetor de outbox para dashboard — lista e faz replay de mensagens.</summary>
public interface IOutboxInspector
{
    Task<IReadOnlyList<OutboxMessageView>> ListPendingAsync(int max = 100, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessageView>> ListDeadAsync(int max = 100, CancellationToken ct = default);
    Task<bool> ReplayAsync(Guid id, CancellationToken ct = default);
}
