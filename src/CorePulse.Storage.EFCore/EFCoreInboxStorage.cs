using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Inbox;
using Microsoft.EntityFrameworkCore;

namespace CorePulse.Storage.EFCore
{
    public sealed class EFCoreInboxStorage : IInboxStorage
    {
        private readonly IDbContextFactory<CorePulseDbContext> _contextFactory;

        public EFCoreInboxStorage(IDbContextFactory<CorePulseDbContext> contextFactory)
        {
            _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
        }

        public async Task<bool> AlreadyHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default)
        {
            var cid = consumerId ?? string.Empty;
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            return await ctx.InboxMessages.AnyAsync(e =>
                e.MessageId == messageId &&
                e.Endpoint == endpoint &&
                e.ConsumerId == cid, cancellationToken);
        }

        public async Task MarkHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            ctx.InboxMessages.Add(new InboxMessageEntity
            {
                MessageId = messageId,
                Endpoint = endpoint,
                ConsumerId = consumerId ?? string.Empty,
                ReceivedAt = DateTimeOffset.UtcNow,
                ProcessedAt = DateTimeOffset.UtcNow,
                State = 1
            });
            await ctx.SaveChangesAsync(cancellationToken);
        }

        public async Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            var toRemove = await ctx.InboxMessages
                .Where(e => e.State == 1 && e.ProcessedAt <= olderThan)
                .ToListAsync(cancellationToken);

            ctx.InboxMessages.RemoveRange(toRemove);
            await ctx.SaveChangesAsync(cancellationToken);
            return toRemove.Count;
        }
    }
}
