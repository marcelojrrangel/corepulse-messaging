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

public sealed record CbMessage(string Payload) : Message, IEvent;

public class CircuitBreakerSpecs
{
    [Fact]
    public async Task Closed_circuit_allows_calls()
    {
        var state = new CircuitBreakerState(threshold: 5, cooldown: TimeSpan.FromSeconds(30));
        var filter = new CircuitBreakerFilter<CbMessage>(state);
        var ctx = new TestConsumeCtx(new CbMessage("ok"));

        await filter.Send(ctx, new DelegateFilter<IConsumeContext<CbMessage>>((c, n, ct) => Task.CompletedTask), CancellationToken.None);

        state.State.Should().Be(CircuitState.Closed);
    }

    [Fact]
    public async Task Circuit_opens_after_threshold_failures()
    {
        var state = new CircuitBreakerState(threshold: 3, cooldown: TimeSpan.FromSeconds(30));
        var filter = new CircuitBreakerFilter<CbMessage>(state);

        for (int i = 0; i < 3; i++)
        {
            var ctx = new TestConsumeCtx(new CbMessage($"fail-{i}"));
            var act = () => filter.Send(ctx, new DelegateFilter<IConsumeContext<CbMessage>>((c, n, ct) =>
                throw new TransientOperationException("fail")), CancellationToken.None);
            await act.Should().ThrowAsync<TransientOperationException>();
        }

        state.State.Should().Be(CircuitState.Open);
    }

    [Fact]
    public async Task Open_circuit_rejects_calls_immediately()
    {
        var state = new CircuitBreakerState(threshold: 5, cooldown: TimeSpan.FromSeconds(30));
        var filter = new CircuitBreakerFilter<CbMessage>(state);
        // Force open
        typeof(CircuitBreakerState).GetProperty("State")!.GetValue(state);

        var ctx = new TestConsumeCtx(new CbMessage("rejected"));
        var next = new DelegateFilter<IConsumeContext<CbMessage>>((c, n, ct) => Task.CompletedTask);

        // Open circuit: TryCall returns false → Negate is called
        // Simulate by recording state
        var called = false;
        var checkNext = new DelegateFilter<IConsumeContext<CbMessage>>((c, n, ct) =>
        {
            called = true;
            return Task.CompletedTask;
        });

        // Manually open
        state.RecordFailure(); // 1
        state.RecordFailure(); // 2
        state.RecordFailure(); // 3
        state.RecordFailure(); // 4
        state.RecordFailure(); // 5 — opens

        await filter.Send(ctx, checkNext, CancellationToken.None);

        called.Should().BeFalse();
    }

    [Fact]
    public async Task Half_open_transitions_to_closed_on_success()
    {
        var state = new CircuitBreakerState(threshold: 2, cooldown: TimeSpan.FromMilliseconds(10));
        state.RecordFailure();
        state.RecordFailure();

        state.State.Should().Be(CircuitState.Open);

        // Wait for cooldown
        await Task.Delay(20);

        var filter = new CircuitBreakerFilter<CbMessage>(state);
        var ctx = new TestConsumeCtx(new CbMessage("probe"));

        await filter.Send(ctx, new DelegateFilter<IConsumeContext<CbMessage>>((c, n, ct) => Task.CompletedTask), CancellationToken.None);

        state.State.Should().Be(CircuitState.Closed);
    }

    [Fact]
    public async Task Half_open_transitions_back_to_open_on_failure()
    {
        var state = new CircuitBreakerState(threshold: 2, cooldown: TimeSpan.FromMilliseconds(10));
        state.RecordFailure();
        state.RecordFailure();

        await Task.Delay(20);

        var filter = new CircuitBreakerFilter<CbMessage>(state);
        var ctx = new TestConsumeCtx(new CbMessage("probe-fail"));

        var act = () => filter.Send(ctx, new DelegateFilter<IConsumeContext<CbMessage>>((c, n, ct) =>
            throw new TransientOperationException("fail")), CancellationToken.None);

        await act.Should().ThrowAsync<TransientOperationException>();
        state.State.Should().Be(CircuitState.Open);
    }

    private sealed class TestConsumeCtx : IConsumeContext<CbMessage>
    {
        private Headers _headers;
        public TestConsumeCtx(CbMessage message)
        {
            Message = message;
            _headers = message.Headers;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
            Endpoint = new EndpointSpec { Name = "test" };
        }
        public CbMessage Message { get; }
        public DateTimeOffset ReceiveTimestamp { get; } = DateTimeOffset.UtcNow;
        public int DeliveryAttempt { get; set; }
        public int RedeliveryCount { get; set; }
        public bool IsSettled { get; private set; }
        public EndpointSpec Endpoint { get; }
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
                if (!string.Equals(kv.Key, key, StringComparison.Ordinal))
                    b.Add(kv.Key, kv.Value);
            _headers = b.Add(key, value).Build();
        }
    }

    private sealed class DelegateFilter<TContext> : IFilter<TContext> where TContext : IContextBase
    {
        private readonly Func<TContext, IFilter<TContext>, CancellationToken, Task> _handler;
        public DelegateFilter(Func<TContext, IFilter<TContext>, CancellationToken, Task> handler) => _handler = handler;
        public Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken) => _handler(context, next, cancellationToken);
    }
}
