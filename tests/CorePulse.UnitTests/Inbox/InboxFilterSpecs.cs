using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Exceptions;
using CorePulse.Inbox;
using CorePulse.Pipeline;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Inbox;

public sealed record InboxTestEvent(string Payload) : Message, IEvent;

public class InboxFilterSpecs
{
    [Fact]
    public async Task Inbox_filter_skips_handler_when_already_handled()
    {
        var storage = new FakeInboxStorage();
        await storage.MarkHandledAsync("dup-123", "orders", cancellationToken: CancellationToken.None);

        var handlerCalls = 0;
        var filter = new InboxFilter<InboxTestEvent>(storage);
        var ctx = new TestConsumeCtx(new InboxTestEvent("dup"), "dup-123", "orders");
        var next = new DelegateFilter<IConsumeContext<InboxTestEvent>>((c, n, ct) =>
        {
            handlerCalls++;
            return Task.CompletedTask;
        });

        await filter.Send(ctx, next, CancellationToken.None);

        handlerCalls.Should().Be(0);
    }

    [Fact]
    public async Task Inbox_filter_calls_handler_for_first_arrival()
    {
        var storage = new FakeInboxStorage();

        var handlerCalls = 0;
        var filter = new InboxFilter<InboxTestEvent>(storage);
        var ctx = new TestConsumeCtx(new InboxTestEvent("first"), "first-123", "orders");
        var next = new DelegateFilter<IConsumeContext<InboxTestEvent>>((c, n, ct) =>
        {
            handlerCalls++;
            return Task.CompletedTask;
        });

        await filter.Send(ctx, next, CancellationToken.None);

        handlerCalls.Should().Be(1);
        storage.Messages.Should().ContainSingle(m => m.MessageId == "first-123");
    }

    [Fact]
    public async Task Inbox_filter_marks_handled_only_on_success()
    {
        var storage = new FakeInboxStorage();

        var filter = new InboxFilter<InboxTestEvent>(storage);
        var ctx = new TestConsumeCtx(new InboxTestEvent("fail"), "fail-123", "orders");
        var next = new DelegateFilter<IConsumeContext<InboxTestEvent>>((c, n, ct) =>
            throw new TransientOperationException("fail"));

        var act = () => filter.Send(ctx, next, CancellationToken.None);

        await act.Should().ThrowAsync<TransientOperationException>();
        storage.Messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Inbox_filter_marks_handled_on_retry_then_success()
    {
        var storage = new FakeInboxStorage();
        var callCount = 0;

        var filter = new InboxFilter<InboxTestEvent>(storage);
        var ctx = new TestConsumeCtx(new InboxTestEvent("retry"), "retry-456", "orders");
        var next = new DelegateFilter<IConsumeContext<InboxTestEvent>>(async (c, n, ct) =>
        {
            callCount++;
            if (callCount < 2) throw new TransientOperationException($"fail {callCount}");
        });

        // Wrap with RetryFilter
        var retryPolicy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxAttempts(3)
            .Build();
        var retryFilter = new RetryFilter<InboxTestEvent>(retryPolicy);

        var builder = new PipelineBuilder<IConsumeContext<InboxTestEvent>>()
            .Use(filter)
            .Use(retryFilter)
            .UseTerminal(next);

        await builder.Build().SendAsync(ctx, CancellationToken.None);

        callCount.Should().Be(2);
        storage.Messages.Should().ContainSingle(m => m.MessageId == "retry-456");
    }

    [Fact]
    public async Task Poison_does_not_mark_inbox()
    {
        var storage = new FakeInboxStorage();

        var filter = new InboxFilter<InboxTestEvent>(storage);
        var ctx = new TestConsumeCtx(new InboxTestEvent("poison"), "poison-789", "orders");
        var next = new DelegateFilter<IConsumeContext<InboxTestEvent>>((c, n, ct) =>
            throw new PoisonMessageException("poison"));

        var act = () => filter.Send(ctx, next, CancellationToken.None);

        await act.Should().ThrowAsync<PoisonMessageException>();
        storage.Messages.Should().BeEmpty();
    }

    private sealed class TestConsumeCtx : IConsumeContext<InboxTestEvent>
    {
        private Headers _headers;
        private bool _isSettled;

        public TestConsumeCtx(InboxTestEvent message, string messageId, string endpointName)
        {
            Message = message;
            _headers = message.Headers;
            MessageId = MessageId.FromSource(messageId);
            CorrelationId = message.CorrelationId;
            Endpoint = new EndpointSpec { Name = endpointName };
        }

        public InboxTestEvent Message { get; }
        public DateTimeOffset ReceiveTimestamp { get; } = DateTimeOffset.UtcNow;
        public int DeliveryAttempt { get; set; }
        public int RedeliveryCount { get; set; }
        public bool IsSettled => _isSettled;
        public EndpointSpec Endpoint { get; set; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers => _headers;
        public CancellationToken CancellationToken { get; }

        public void Acknowledge() => _isSettled = true;
        public void Negate(string reason) { }
        public void Fault(Exception exception) { }
        public void SetHeader(string key, string value)
        {
            var b = new HeadersBuilder();
            foreach (var kv in _headers)
                if (!string.Equals(kv.Key, key, StringComparison.Ordinal))
                    b.Add(kv.Key, kv.Value);
            _headers = b.Add(key, value).Build();
        }
    }

    private sealed class DelegateFilter<TContext> : IFilter<TContext> where TContext : IContextBase
    {
        private readonly Func<TContext, IFilter<TContext>, CancellationToken, Task> _handler;
        public DelegateFilter(Func<TContext, IFilter<TContext>, CancellationToken, Task> handler) => _handler = handler;
        public Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken)
            => _handler(context, next, cancellationToken);
    }

    private sealed class FakeInboxStorage : IInboxStorage
    {
        public List<CorePulse.Inbox.InboxMessage> Messages { get; } = new List<CorePulse.Inbox.InboxMessage>();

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
            Messages.Add(new CorePulse.Inbox.InboxMessage(messageId, endpoint, DateTimeOffset.UtcNow)
            {
                ConsumerId = consumerId,
                ProcessedAt = DateTimeOffset.UtcNow,
                State = CorePulse.Inbox.InboxState.Processed
            });
            return Task.CompletedTask;
        }

        public Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
            => Task.FromResult(0);
    }
}
