using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace CorePulse.Outbox
{
    public interface IOutboxStorage
    {
        Task EnqueueAsync(OutboxMessage message, IDbTransaction? transaction, CancellationToken cancellationToken);

        Task<IReadOnlyList<OutboxMessage>> LeaseAsync(int batchSize, CancellationToken cancellationToken);

        Task MarkDispatchedAsync(Guid messageId, CancellationToken cancellationToken);

        Task IncrementAttemptAsync(Guid messageId, string? lastError, CancellationToken cancellationToken);

        Task MarkDeadAsync(Guid messageId, CancellationToken cancellationToken);

        Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken);
    }
}
