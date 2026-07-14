using System;
using System.Threading;
using System.Threading.Tasks;

namespace CorePulse.Inbox
{
    public interface IInboxStorage
    {
        Task<bool> AlreadyHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default);

        Task MarkHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default);

        Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken);
    }
}
