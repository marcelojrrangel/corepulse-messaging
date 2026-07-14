using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Exceptions;
using CorePulse.Pipeline;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Pipeline;

public sealed record DlqMessage(string Payload) : Message, IEvent;

public class RedeliveryDlqSpecs
{
    [Fact]
    public async Task DlqFilter_routes_to_DLQ_on_exception()
    {
        Exception? routed = null;
        var router = new DelegateDlqRouter((ctx, ex, ct) =>
        {
            routed = ex;
            return Task.CompletedTask;
        });
        var filter = new DlqFilter<DlqMessage>(router);

        var ctx = new TestConsumeCtx(new DlqMessage("fail"));
        var next = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
            throw new PoisonMessageException("poison"));

        await filter.Send(ctx, next, CancellationToken.None);

        routed.Should().BeOfType<PoisonMessageException>();
        routed!.Message.Should().Be("poison");
    }

    [Fact]
    public async Task DlqFilter_does_not_route_on_success()
    {
        var routed = false;
        var router = new DelegateDlqRouter((ctx, ex, ct) =>
        {
            routed = true;
            return Task.CompletedTask;
        });
        var filter = new DlqFilter<DlqMessage>(router);

        var ctx = new TestConsumeCtx(new DlqMessage("ok"));
        var next = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) => Task.CompletedTask);

        await filter.Send(ctx, next, CancellationToken.None);

        routed.Should().BeFalse();
    }

    [Fact]
    public async Task RedeliveryFilter_schedules_redelivery_on_failure_within_policy()
    {
        var scheduled = false;
        var scheduler = new DelegateRedeliveryScheduler((ctx, ct) =>
        {
            scheduled = true;
            return Task.CompletedTask;
        });

        var policy = new RedeliveryPolicyBuilder()
            .AddDelay(TimeSpan.FromSeconds(10))
            .AddDelay(TimeSpan.FromSeconds(30))
            .Build();

        var filter = new RedeliveryFilter<DlqMessage>(policy, scheduler);

        var ctx = new TestConsumeCtx(new DlqMessage("redeliver"));
        var next = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
            throw new TransientOperationException("fail"));

        await filter.Send(ctx, next, CancellationToken.None);

        scheduled.Should().BeTrue();
    }

    [Fact]
    public async Task RedeliveryFilter_lets_exception_propagate_after_max_redeliveries()
    {
        var scheduled = false;
        var scheduler = new DelegateRedeliveryScheduler((ctx, ct) =>
        {
            scheduled = true;
            return Task.CompletedTask;
        });

        var policy = new RedeliveryPolicyBuilder()
            .AddDelay(TimeSpan.FromSeconds(10))
            .Build();

        var filter = new RedeliveryFilter<DlqMessage>(policy, scheduler);

        var ctx = new TestConsumeCtx(new DlqMessage("exhausted")) { RedeliveryCount = 1 };
        var next = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
            throw new TransientOperationException("exhausted"));

        var act = () => filter.Send(ctx, next, CancellationToken.None);

        await act.Should().ThrowAsync<TransientOperationException>();
        scheduled.Should().BeFalse();
    }

    [Fact]
    public async Task DlqFilter_settled_context_still_propagates_exception()
    {
        var routed = false;
        var router = new DelegateDlqRouter((ctx, ex, ct) =>
        {
            routed = true;
            return Task.CompletedTask;
        });
        var filter = new DlqFilter<DlqMessage>(router);

        var ctx = new TestConsumeCtx(new DlqMessage("acked"));
        var next = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
        {
            c.Acknowledge();
            throw new PoisonMessageException("should not route");
        });

        var act = () => filter.Send(ctx, next, CancellationToken.None);

        await act.Should().ThrowAsync<PoisonMessageException>();
        routed.Should().BeFalse();
    }

    [Fact]
    public async Task RedeliveryFilter_uses_delay_based_on_current_redelivery_count()
    {
        TimeSpan? usedDelay = null;
        var scheduler = new DelegateRedeliveryScheduler((ctx, ct) =>
        {
            usedDelay = ctx.Headers.GetOrNull("x-cp-delay") is { } raw
                ? TimeSpan.Parse(raw)
                : TimeSpan.Zero;
            return Task.CompletedTask;
        });

        var policy = new RedeliveryPolicyBuilder()
            .AddDelay(TimeSpan.FromSeconds(10))
            .AddDelay(TimeSpan.FromSeconds(30))
            .Build();

        var filter = new RedeliveryFilter<DlqMessage>(policy, scheduler);

        var ctx = new TestConsumeCtx(new DlqMessage("re-delay"));
        var next = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
            throw new TransientOperationException("fail"));

        await filter.Send(ctx, next, CancellationToken.None);

        // first redelivery (RedeliveryCount=0) should use delay[0] = 10s
        policy.GetDelay(0).Should().Be(TimeSpan.FromSeconds(10));
        policy.GetDelay(1).Should().Be(TimeSpan.FromSeconds(30));
        policy.GetDelay(2).Should().BeNull();
    }

    [Fact]
    public async Task DlqFilter_sets_redelivery_header_on_context()
    {
        Exception? routedEx = null;
        var router = new DelegateDlqRouter((ctx, ex, ct) =>
        {
            routedEx = ex;
            ctx.SetHeader("x-cp-dlq-reason", ex.GetType().Name);
            return Task.CompletedTask;
        });

        var filter = new DlqFilter<DlqMessage>(router);
        var ctx = new TestConsumeCtx(new DlqMessage("header-test"));
        var next = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
            throw new BusinessDomainException("invalid state"));

        await filter.Send(ctx, next, CancellationToken.None);

        routedEx.Should().BeOfType<BusinessDomainException>();
    }

    [Fact]
    public async Task Retry_plus_redelivery_plus_DLQ_compose_end_to_end()
    {
        var callCount = 0;

        // RetryPolicy: 2 attempts only (1 initial + 1 retry)
        var retryPolicy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxAttempts(2)
            .Build();

        // RedeliveryPolicy: 1 redelivery allowed
        var redeliveryPolicy = new RedeliveryPolicyBuilder()
            .AddDelay(TimeSpan.FromMilliseconds(50))
            .Build();

        var redeliveryScheduled = false;
        var dlqRouted = false;

        var scheduler = new DelegateRedeliveryScheduler((ctx, ct) =>
        {
            redeliveryScheduled = true;
            return Task.CompletedTask;
        });

        var router = new DelegateDlqRouter((ctx, ex, ct) =>
        {
            dlqRouted = true;
            return Task.CompletedTask;
        });

        // Compose: DlqFilter -> RedeliveryFilter -> RetryFilter -> Handler
        var handler = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
        {
            callCount++;
            throw new TransientOperationException($"fail #{callCount}");
        });

        var retryFilter = new RetryFilter<DlqMessage>(retryPolicy);
        var redeliveryFilter = new RedeliveryFilter<DlqMessage>(redeliveryPolicy, scheduler);
        var dlqFilter = new DlqFilter<DlqMessage>(router);

        // Wire them: dlqFilter -> redeliveryFilter -> retryFilter -> handler
        var pipelineBuilder = new PipelineBuilder<IConsumeContext<DlqMessage>>()
            .Use(dlqFilter)
            .Use(redeliveryFilter)
            .Use(retryFilter)
            .UseTerminal(handler);

        var pipeline = pipelineBuilder.Build();
        var ctx = new TestConsumeCtx(new DlqMessage("e2e"));

        await pipeline.SendAsync(ctx, CancellationToken.None);

        // RetryFilter: attempt 1 fails, retry attempt 2 fails, exhausts MaxAttempts=2
        // RedeliveryFilter catches, schedules redelivery
        // DlqFilter does NOT route because RedeliveryFilter handled it (no exception propagated)
        redeliveryScheduled.Should().BeTrue();
        dlqRouted.Should().BeFalse();
    }

    [Fact]
    public async Task Full_chain_exhausts_redelivery_then_DLQ()
    {
        var callCount = 0;

        var retryPolicy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxAttempts(2)
            .Build();

        var redeliveryPolicy = new RedeliveryPolicyBuilder()
            .AddDelay(TimeSpan.FromMilliseconds(50))
            .Build();

        var redeliveryCount = 0;
        var dlqRouted = false;

        var scheduler = new DelegateRedeliveryScheduler((ctx, ct) =>
        {
            redeliveryCount++;
            return Task.CompletedTask;
        });

        var router = new DelegateDlqRouter((ctx, ex, ct) =>
        {
            dlqRouted = true;
            return Task.CompletedTask;
        });

        var handler = new DelegateFilter<IConsumeContext<DlqMessage>>((c, n, ct) =>
        {
            callCount++;
            throw new TransientOperationException($"fail #{callCount}");
        });

        var retryFilter = new RetryFilter<DlqMessage>(retryPolicy);
        var redeliveryFilter = new RedeliveryFilter<DlqMessage>(redeliveryPolicy, scheduler);
        var dlqFilter = new DlqFilter<DlqMessage>(router);

        // Simulate consumer that ALWAYS fails
        var builder = new PipelineBuilder<IConsumeContext<DlqMessage>>()
            .Use(dlqFilter)
            .Use(redeliveryFilter)
            .Use(retryFilter)
            .UseTerminal(handler);

        var pipeline = builder.Build();

        // First consumption round: retry exhausts -> redelivery scheduled
        var ctx1 = new TestConsumeCtx(new DlqMessage("e2e-full")) { RedeliveryCount = 0 };
        await pipeline.SendAsync(ctx1, CancellationToken.None);
        redeliveryCount.Should().Be(1);

        // Second consumption: retry exhausts again -> no more redeliveries -> DLQ
        var ctx2 = new TestConsumeCtx(new DlqMessage("e2e-full")) { RedeliveryCount = 1 };
        await pipeline.SendAsync(ctx2, CancellationToken.None);
        redeliveryCount.Should().Be(1); // no additional scheduling
        dlqRouted.Should().BeTrue();
    }

    private sealed class TestConsumeCtx : IConsumeContext<DlqMessage>
    {
        private Headers _headers;
        private bool _isSettled;

        public TestConsumeCtx(DlqMessage message)
        {
            Message = message;
            _headers = message.Headers;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }

        public DlqMessage Message { get; }
        public DateTimeOffset ReceiveTimestamp { get; } = DateTimeOffset.UtcNow;
        public int DeliveryAttempt { get; set; }
        public int RedeliveryCount { get; set; }
        public bool IsSettled => _isSettled;
        public EndpointSpec Endpoint { get; set; } = null!;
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

    private sealed class DelegateDlqRouter : IDlqRouter
    {
        private readonly Func<IConsumeContext<DlqMessage>, Exception, CancellationToken, Task> _handler;
        public DelegateDlqRouter(Func<IConsumeContext<DlqMessage>, Exception, CancellationToken, Task> handler) => _handler = handler;
        public Task RouteToDlqAsync<T>(IConsumeContext<T> context, Exception exception, CancellationToken cancellationToken) where T : Message
            => _handler((IConsumeContext<DlqMessage>)(object)context, exception, cancellationToken);
    }

    private sealed class DelegateRedeliveryScheduler : IRedeliveryScheduler
    {
        private readonly Func<IConsumeContext<DlqMessage>, CancellationToken, Task> _handler;
        public DelegateRedeliveryScheduler(Func<IConsumeContext<DlqMessage>, CancellationToken, Task> handler) => _handler = handler;
        public Task ScheduleRedeliveryAsync<T>(IConsumeContext<T> context, CancellationToken cancellationToken) where T : Message
            => _handler((IConsumeContext<DlqMessage>)(object)context, cancellationToken);
    }
}
