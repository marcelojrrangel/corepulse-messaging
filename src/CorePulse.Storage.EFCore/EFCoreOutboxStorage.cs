using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Outbox;
using Microsoft.EntityFrameworkCore;

namespace CorePulse.Storage.EFCore
{
    public sealed class EFCoreOutboxStorage : IOutboxStorage
    {
        private readonly IDbContextFactory<CorePulseDbContext> _contextFactory;

        public EFCoreOutboxStorage(IDbContextFactory<CorePulseDbContext> contextFactory)
        {
            _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
        }

        public async Task EnqueueAsync(OutboxMessage message, IDbTransaction? transaction, CancellationToken cancellationToken)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            ctx.OutboxMessages.Add(OutboxMessageEntity.FromOutboxMessage(message));
            await ctx.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<OutboxMessage>> LeaseAsync(int batchSize, CancellationToken cancellationToken)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            var dbConnection = ctx.Database.GetDbConnection();
            await ctx.Database.OpenConnectionAsync(cancellationToken);

            var provider = dbConnection.GetType().Name;
            IReadOnlyList<OutboxMessage> results;
            if (provider.Contains("Npgsql"))
            {
                results = await LeasePostgresAsync(ctx, batchSize, dbConnection, cancellationToken);
            }
            else
            {
                results = await LeaseSqlServerAsync(ctx, batchSize, dbConnection, cancellationToken);
            }

            return results;
        }

        private static async Task<IReadOnlyList<OutboxMessage>> LeasePostgresAsync(
            CorePulseDbContext ctx, int batchSize, DbConnection connection, CancellationToken ct)
        {
            var now = DateTimeOffset.UtcNow;
            var entities = await ctx.OutboxMessages
                .FromSqlInterpolated($@"
                    UPDATE cp_outbox_messages
                    SET ""State"" = 1, ""DispatchedAt"" = {now}
                    WHERE ""Id"" IN (
                        SELECT ""Id"" FROM cp_outbox_messages
                        WHERE ""State"" = 0 AND (""ScheduledFor"" IS NULL OR ""ScheduledFor"" <= {now})
                        ORDER BY ""CreatedAt""
                        FOR UPDATE SKIP LOCKED
                        LIMIT {batchSize}
                    )
                    RETURNING *")
                .ToListAsync(ct);

            return entities.Select(e => e.ToOutboxMessage()).ToList();
        }

        private static async Task<IReadOnlyList<OutboxMessage>> LeaseSqlServerAsync(
            CorePulseDbContext ctx, int batchSize, DbConnection connection, CancellationToken ct)
        {
            var now = DateTimeOffset.UtcNow;
            var ids = await ctx.OutboxMessages
                .FromSqlInterpolated($@"
                    SELECT id FROM cp_outbox_messages WITH (UPDLOCK, READPAST)
                    WHERE state = 0 AND (scheduled_for IS NULL OR scheduled_for <= {now})
                    ORDER BY created_at")
                .Select(e => e.Id)
                .Take(batchSize)
                .ToListAsync(ct);

            if (ids.Count == 0) return Array.Empty<OutboxMessage>();

            var entities = await ctx.OutboxMessages
                .Where(e => ids.Contains(e.Id))
                .ToListAsync(ct);

            foreach (var entity in entities)
            {
                entity.State = 1;
                entity.DispatchedAt = now;
            }

            await ctx.SaveChangesAsync(ct);

            return entities.Select(e => e.ToOutboxMessage()).ToList();
        }

        public async Task MarkDispatchedAsync(Guid messageId, CancellationToken cancellationToken)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            var entity = await ctx.OutboxMessages.FindAsync(new object[] { messageId }, cancellationToken);
            if (entity is not null)
            {
                entity.State = 1;
                entity.DispatchedAt ??= DateTimeOffset.UtcNow;
                await ctx.SaveChangesAsync(cancellationToken);
            }
        }

        public async Task IncrementAttemptAsync(Guid messageId, string? lastError, CancellationToken cancellationToken)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            var entity = await ctx.OutboxMessages.FindAsync(new object[] { messageId }, cancellationToken);
            if (entity is not null)
            {
                entity.DispatchAttempts++;
                entity.LastError = lastError;
                await ctx.SaveChangesAsync(cancellationToken);
            }
        }

        public async Task MarkDeadAsync(Guid messageId, CancellationToken cancellationToken)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            var entity = await ctx.OutboxMessages.FindAsync(new object[] { messageId }, cancellationToken);
            if (entity is not null)
            {
                entity.State = 2;
                await ctx.SaveChangesAsync(cancellationToken);
            }
        }

        public async Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
        {
            await using var ctx = await _contextFactory.CreateDbContextAsync(cancellationToken);
            var toRemove = await ctx.OutboxMessages
                .Where(e => e.State == 1 && e.DispatchedAt <= olderThan)
                .ToListAsync(cancellationToken);

            ctx.OutboxMessages.RemoveRange(toRemove);
            await ctx.SaveChangesAsync(cancellationToken);
            return toRemove.Count;
        }
    }
}
