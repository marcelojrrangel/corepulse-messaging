using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Outbox;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Outbox;

public class OutboxStorageSpecs
{
    [Fact]
    public async Task EnqueueAsync_persists_message()
    {
        var storage = new FakeOutboxStorage();
        var msg = CreateMessage();

        await storage.EnqueueAsync(msg, null, CancellationToken.None);

        storage.Messages.Should().ContainSingle();
        storage.Messages[0].State.Should().Be(OutboxState.Pending);
    }

    [Fact]
    public async Task LeaseAsync_returns_disjoint_batches()
    {
        var storage = new FakeOutboxStorage();
        for (int i = 0; i < 10; i++)
            await storage.EnqueueAsync(CreateMessage($"msg-{i}"), null, CancellationToken.None);

        var batch1 = await storage.LeaseAsync(5, CancellationToken.None);
        var batch2 = await storage.LeaseAsync(5, CancellationToken.None);

        batch1.Should().HaveCount(5);
        batch2.Should().HaveCount(5);
        batch1.Select(m => m.Id).Should().NotIntersectWith(batch2.Select(m => m.Id));
    }

    [Fact]
    public async Task LeaseAsync_respects_batchSize()
    {
        var storage = new FakeOutboxStorage();
        for (int i = 0; i < 3; i++)
            await storage.EnqueueAsync(CreateMessage($"msg-{i}"), null, CancellationToken.None);

        var batch = await storage.LeaseAsync(10, CancellationToken.None);
        batch.Should().HaveCount(3);
    }

    [Fact]
    public async Task MarkDispatchedAsync_updates_state_and_timestamp()
    {
        var storage = new FakeOutboxStorage();
        var msg = CreateMessage();
        await storage.EnqueueAsync(msg, null, CancellationToken.None);
        await storage.LeaseAsync(10, CancellationToken.None);

        await storage.MarkDispatchedAsync(msg.Id, CancellationToken.None);

        var stored = storage.Messages.Single(m => m.Id == msg.Id);
        stored.State.Should().Be(OutboxState.Dispatched);
        stored.DispatchedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task IncrementAttemptAsync_records_error()
    {
        var storage = new FakeOutboxStorage();
        var msg = CreateMessage();
        await storage.EnqueueAsync(msg, null, CancellationToken.None);

        await storage.IncrementAttemptAsync(msg.Id, "broker timeout", CancellationToken.None);

        var stored = storage.Messages.Single(m => m.Id == msg.Id);
        stored.DispatchAttempts.Should().Be(1);
        stored.LastError.Should().Be("broker timeout");
    }

    [Fact]
    public async Task MarkDeadAsync_sets_dead_state()
    {
        var storage = new FakeOutboxStorage();
        var msg = CreateMessage();
        await storage.EnqueueAsync(msg, null, CancellationToken.None);

        await storage.MarkDeadAsync(msg.Id, CancellationToken.None);

        var stored = storage.Messages.Single(m => m.Id == msg.Id);
        stored.State.Should().Be(OutboxState.Dead);
    }

    [Fact]
    public async Task PurgeAsync_removes_only_dispatched_expired()
    {
        var storage = new FakeOutboxStorage();
        var old = CreateMessage("old", daysAgo: 10);
        var recent = CreateMessage("recent", daysAgo: 1);
        var dead = CreateMessage("dead", daysAgo: 10);
        await storage.EnqueueAsync(old, null, CancellationToken.None);
        await storage.EnqueueAsync(recent, null, CancellationToken.None);
        await storage.EnqueueAsync(dead, null, CancellationToken.None);

        // Simulate old dispatched, recent pending, dead
        var all = storage.Messages;
        all[0].State = OutboxState.Dispatched;
        all[0].DispatchedAt = DateTimeOffset.UtcNow.AddDays(-10);
        all[1].State = OutboxState.Pending;
        all[2].State = OutboxState.Dead;

        var removed = await storage.PurgeAsync(DateTimeOffset.UtcNow.AddDays(-7), CancellationToken.None);

        removed.Should().Be(1);
        storage.Messages.Should().HaveCount(2);
        storage.Messages.Any(m => m.MessageId == "old").Should().BeFalse();
    }

    private static OutboxMessage CreateMessage(string id = "msg-1", int daysAgo = 0)
        => new OutboxMessage(
            Guid.NewGuid(),
            id,
            "orders",
            "CorePulse.OrderCreated",
            new byte[] { 1, 2, 3 },
            DateTimeOffset.UtcNow.AddDays(-daysAgo));

    private sealed class FakeOutboxStorage : IOutboxStorage
    {
        public List<OutboxMessage> Messages { get; } = new List<OutboxMessage>();

        public Task EnqueueAsync(OutboxMessage message, System.Data.IDbTransaction? transaction, CancellationToken cancellationToken)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<OutboxMessage>> LeaseAsync(int batchSize, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var leased = Messages
                .Where(m => m.State == OutboxState.Pending && (!m.ScheduledFor.HasValue || m.ScheduledFor <= now))
                .Take(batchSize)
                .ToList();
            foreach (var m in leased)
                m.State = OutboxState.Dispatched;
            return Task.FromResult<IReadOnlyList<OutboxMessage>>(leased);
        }

        public Task MarkDispatchedAsync(Guid messageId, CancellationToken cancellationToken)
        {
            var msg = Messages.Single(m => m.Id == messageId);
            msg.State = OutboxState.Dispatched;
            msg.DispatchedAt = DateTimeOffset.UtcNow;
            return Task.CompletedTask;
        }

        public Task IncrementAttemptAsync(Guid messageId, string? lastError, CancellationToken cancellationToken)
        {
            var msg = Messages.Single(m => m.Id == messageId);
            msg.DispatchAttempts++;
            msg.LastError = lastError;
            return Task.CompletedTask;
        }

        public Task MarkDeadAsync(Guid messageId, CancellationToken cancellationToken)
        {
            var msg = Messages.Single(m => m.Id == messageId);
            msg.State = OutboxState.Dead;
            return Task.CompletedTask;
        }

        public Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
        {
            var toRemove = Messages
                .Where(m => m.State == OutboxState.Dispatched && m.DispatchedAt <= olderThan)
                .ToList();
            foreach (var m in toRemove)
                Messages.Remove(m);
            return Task.FromResult(toRemove.Count);
        }
    }
}
