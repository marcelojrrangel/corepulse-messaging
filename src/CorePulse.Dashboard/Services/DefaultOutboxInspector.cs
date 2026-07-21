using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Outbox;

namespace CorePulse.Dashboard.Services;

/// <summary>Inspetor de outbox default — delega para <see cref="IOutboxStorage"/>.</summary>
public sealed class DefaultOutboxInspector : IOutboxInspector
{
    private readonly IOutboxStorage _storage;

    public DefaultOutboxInspector(IOutboxStorage storage)
    {
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
    }

    public async Task<IReadOnlyList<OutboxMessageView>> ListPendingAsync(int max = 100, CancellationToken ct = default)
    {
        var messages = await _storage.LeaseAsync(max, ct);
        return messages.Where(m => m.State == OutboxState.Pending).Select(Map).ToList();
    }

    public async Task<IReadOnlyList<OutboxMessageView>> ListDeadAsync(int max = 100, CancellationToken ct = default)
    {
        var messages = await _storage.LeaseAsync(max, ct);
        return messages.Where(m => m.State == OutboxState.Dead).Select(Map).ToList();
    }

    public async Task<bool> ReplayAsync(Guid id, CancellationToken ct = default)
    {
        await _storage.MarkDeadAsync(id, ct);
        return true;
    }

    private static OutboxMessageView Map(OutboxMessage m) => new(
        m.Id, m.MessageId, m.Endpoint, m.Type,
        (int)m.State, m.DispatchAttempts, m.LastError, m.CreatedAt);
}
