using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Inbox;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Inbox;

public class InboxStorageSpecs
{
    [Fact]
    public async Task AlreadyHandledAsync_returns_false_for_first_arrival()
    {
        var storage = new FakeInboxStorage();

        var result = await storage.AlreadyHandledAsync("abc", "order-created", cancellationToken: CancellationToken.None);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task MarkHandledAsync_persists_message()
    {
        var storage = new FakeInboxStorage();

        await storage.MarkHandledAsync("abc", "order-created", cancellationToken: CancellationToken.None);

        storage.Messages.Should().ContainSingle();
    }

    [Fact]
    public async Task AlreadyHandledAsync_returns_true_after_mark()
    {
        var storage = new FakeInboxStorage();
        await storage.MarkHandledAsync("abc", "order-created", cancellationToken: CancellationToken.None);

        var result = await storage.AlreadyHandledAsync("abc", "order-created", cancellationToken: CancellationToken.None);

        result.Should().BeTrue();
    }

    [Fact]
    public async Task Same_messageId_different_endpoints_do_not_collide()
    {
        var storage = new FakeInboxStorage();
        await storage.MarkHandledAsync("abc", "order-created", cancellationToken: CancellationToken.None);

        var result = await storage.AlreadyHandledAsync("abc", "payment-failed", cancellationToken: CancellationToken.None);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task ConsumerId_distinguishes_consumers_on_same_endpoint()
    {
        var storage = new FakeInboxStorage();
        await storage.MarkHandledAsync("abc", "queue-shared", "ConsumerA", CancellationToken.None);

        var resultA = await storage.AlreadyHandledAsync("abc", "queue-shared", "ConsumerA", CancellationToken.None);
        var resultB = await storage.AlreadyHandledAsync("abc", "queue-shared", "ConsumerB", CancellationToken.None);

        resultA.Should().BeTrue();
        resultB.Should().BeFalse();
    }

    [Fact]
    public async Task PurgeAsync_removes_only_processed_expired()
    {
        var storage = new FakeInboxStorage();
        await storage.MarkHandledAsync("old", "ep1", cancellationToken: CancellationToken.None);
        await storage.MarkHandledAsync("recent", "ep2", cancellationToken: CancellationToken.None);
        var old = storage.Messages.Single(m => m.MessageId == "old");
        old.ProcessedAt = DateTimeOffset.UtcNow.AddDays(-10);
        old.State = InboxState.Processed;

        var removed = await storage.PurgeAsync(DateTimeOffset.UtcNow.AddDays(-7), CancellationToken.None);

        removed.Should().Be(1);
        storage.Messages.Should().ContainSingle(m => m.MessageId == "recent");
    }

    private sealed class FakeInboxStorage : IInboxStorage
    {
        public List<InboxMessage> Messages { get; } = new List<InboxMessage>();

        public Task<bool> AlreadyHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default)
        {
            var found = Messages.Any(m =>
                m.MessageId == messageId &&
                m.Endpoint == endpoint &&
                (consumerId is null || m.ConsumerId == consumerId));
            return Task.FromResult(found);
        }

        public Task MarkHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default)
        {
            Messages.Add(new InboxMessage(messageId, endpoint, DateTimeOffset.UtcNow)
            {
                ConsumerId = consumerId,
                ProcessedAt = DateTimeOffset.UtcNow,
                State = InboxState.Processed
            });
            return Task.CompletedTask;
        }

        public Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
        {
            var toRemove = Messages
                .Where(m => m.State == InboxState.Processed && m.ProcessedAt <= olderThan)
                .ToList();
            foreach (var m in toRemove)
                Messages.Remove(m);
            return Task.FromResult(toRemove.Count);
        }
    }
}
