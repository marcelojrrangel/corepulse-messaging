using System;
using System.Collections.Generic;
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

public sealed record RetryMessage(string Payload) : Message, IEvent;

public class RetryFilterSpecs
{
    [Fact]
    public async Task Transient_exception_retries_up_to_max_attempts()
    {
        var attempts = 0;
        var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxDelay(TimeSpan.FromSeconds(1))
            .WithMaxAttempts(5)
            .Build();

        var filter = new RetryFilter<RetryMessage>(policy);

        var ctx = new TestConsumeCtx(new RetryMessage("x"));
        var next = new DelegateFilter<IConsumeContext<RetryMessage>>(async (c, n, ct) =>
        {
            attempts++;
            if (attempts < 5)
                throw new TransientOperationException($"fail {attempts}");
        });

        await filter.Send(ctx, next, CancellationToken.None);

        attempts.Should().Be(5);
        ctx.GetRetryAttempt().Should().Be(5);
    }

    [Fact]
    public async Task Poison_message_bypasses_retry_immediately()
    {
        var attempts = 0;
        var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxAttempts(5)
            .Build();

        var filter = new RetryFilter<RetryMessage>(policy);

        var ctx = new TestConsumeCtx(new RetryMessage("poison"));
        var next = new DelegateFilter<IConsumeContext<RetryMessage>>((c, n, ct) =>
        {
            attempts++;
            throw new PoisonMessageException("bad message");
        });

        var act = () => filter.Send(ctx, next, CancellationToken.None);

        await act.Should().ThrowAsync<PoisonMessageException>();
        attempts.Should().Be(1);
    }

    [Fact]
    public async Task Business_domain_exception_does_not_retry()
    {
        var attempts = 0;
        var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxAttempts(5)
            .Build();

        var filter = new RetryFilter<RetryMessage>(policy);

        var ctx = new TestConsumeCtx(new RetryMessage("business"));
        var next = new DelegateFilter<IConsumeContext<RetryMessage>>((c, n, ct) =>
        {
            attempts++;
            throw new BusinessDomainException("invalid operation");
        });

        var act = () => filter.Send(ctx, next, CancellationToken.None);

        await act.Should().ThrowAsync<BusinessDomainException>();
        attempts.Should().Be(1);
    }

    [Fact]
    public async Task Custom_exception_classifier_allows_transient_override()
    {
        var attempts = 0;
        var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxAttempts(3)
            .Build();

        var classifier = new DelegateClassifier(ex => ex is InvalidOperationException
            ? ExceptionCategory.Transient
            : ExceptionCategory.Poison);

        var filter = new RetryFilter<RetryMessage>(policy, classifier);

        var ctx = new TestConsumeCtx(new RetryMessage("custom"));
        var next = new DelegateFilter<IConsumeContext<RetryMessage>>(async (c, n, ct) =>
        {
            attempts++;
            if (attempts < 3)
                throw new InvalidOperationException("transient db error");
        });

        await filter.Send(ctx, next, CancellationToken.None);

        attempts.Should().Be(3);
    }

    [Fact]
    public async Task MaxAttempts_reached_throws_last_exception()
    {
        var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(10))
            .WithMaxAttempts(2)
            .Build();

        var filter = new RetryFilter<RetryMessage>(policy);
        var ctx = new TestConsumeCtx(new RetryMessage("fail"));

        var act = () => filter.Send(ctx, new DelegateFilter<IConsumeContext<RetryMessage>>((c, n, ct) =>
            throw new TransientOperationException("always fail")), CancellationToken.None);

        await act.Should().ThrowAsync<TransientOperationException>();
        ctx.GetRetryAttempt().Should().Be(2);
    }

    [Fact]
    public void RetryPolicy_exponential_delays_are_monotonic()
    {
        var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(50))
            .WithMaxDelay(TimeSpan.FromSeconds(5))
            .WithMaxAttempts(10)
            .Build();

        var delays = new List<TimeSpan>();
        for (int i = 2; i <= 10; i++)
            delays.Add(policy.GetDelay(i));

        for (int i = 1; i < delays.Count; i++)
            delays[i].Should().BeGreaterThanOrEqualTo(delays[i - 1],
                $"delay[{i}] ({delays[i].TotalMilliseconds}ms) should be >= delay[{i - 1}] ({delays[i - 1].TotalMilliseconds}ms)");
    }

    [Fact]
    public void RetryPolicy_exponential_respects_max_delay_cap()
    {
        var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(100))
            .WithMaxDelay(TimeSpan.FromMilliseconds(500))
            .WithMaxAttempts(10)
            .Build();

        for (int i = 2; i <= 10; i++)
        {
            var delay = policy.GetDelay(i);
            delay.Should().BeLessThanOrEqualTo(TimeSpan.FromMilliseconds(500));
        }
    }

    [Fact]
    public void RetryPolicy_constant_delay_fixed()
    {
        var policy = new RetryPolicyBuilder(RetryMode.Constant, TimeSpan.FromMilliseconds(200))
            .WithMaxAttempts(5)
            .Build();

        var d2 = policy.GetDelay(2);
        var d3 = policy.GetDelay(3);

        d2.Should().Be(TimeSpan.FromMilliseconds(200));
        d3.Should().Be(TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public void RetryPolicy_jitter_factor_produces_variation()
    {
        var policy = new RetryPolicyBuilder(RetryMode.Constant, TimeSpan.FromMilliseconds(1000))
            .WithJitter(0.3)
            .Build();

        var samples = new HashSet<double>();
        for (int i = 0; i < 50; i++)
            samples.Add(policy.GetDelay(2).TotalMilliseconds);

        samples.Count.Should().BeGreaterThan(1, "jitter deve produzir valores variados");
    }

    private sealed class TestConsumeCtx : IConsumeContext<RetryMessage>
    {
        private Headers _headers;

        public TestConsumeCtx(RetryMessage message)
        {
            Message = message;
            _headers = message.Headers;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }

        public RetryMessage Message { get; }
        public DateTimeOffset ReceiveTimestamp { get; } = DateTimeOffset.UtcNow;
        public int DeliveryAttempt { get; set; }
        public int RedeliveryCount { get; set; }
        public bool IsSettled { get; private set; }
        public EndpointSpec Endpoint { get; set; } = null!;
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers => _headers;
        public CancellationToken CancellationToken { get; }

        public void Acknowledge() => IsSettled = true;
        public void Negate(string reason) { }
        public void Fault(Exception exception) { }

        public void SetHeader(string key, string value)
        {
            var b = new HeadersBuilder();
            foreach (var kv in _headers)
                if (!string.Equals(kv.Key, key, System.StringComparison.Ordinal))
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

    private sealed class DelegateClassifier : IExceptionClassifier
    {
        private readonly Func<Exception, ExceptionCategory> _classify;
        public DelegateClassifier(Func<Exception, ExceptionCategory> classify) => _classify = classify;
        public ExceptionCategory Classify(Exception exception) => _classify(exception);
    }
}
