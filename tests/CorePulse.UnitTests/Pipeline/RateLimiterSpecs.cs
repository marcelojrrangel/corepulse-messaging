using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Pipeline;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Pipeline;

public class RateLimiterSpecs
{
    [Fact]
    public async Task Rate_limiter_allows_calls_within_rate()
    {
        var options = new RateLimiterOptions { Rate = 1000, Burst = 2000 };
        var filter = new RateLimiterFilter<RateMsg>(options);

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 10; i++)
        {
            var ctx = new Ctx(new RateMsg($"ok-{i}"));
            await filter.Send(ctx, new DelegateFilter((c, n, ct) => Task.CompletedTask), CancellationToken.None);
        }
        sw.Stop();

        sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Burst_allows_initial_burst()
    {
        var options = new RateLimiterOptions { Rate = 100, Burst = 200 };

        var sw = Stopwatch.StartNew();
        var filter = new RateLimiterFilter<RateMsg>(options);

        for (int i = 0; i < 50; i++)
        {
            var ctx = new Ctx(new RateMsg($"burst-{i}"));
            await filter.Send(ctx, new DelegateFilter((c, n, ct) => Task.CompletedTask), CancellationToken.None);
        }
        sw.Stop();

        // 50 immediate calls within burst
        sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    private sealed class DelegateFilter : IFilter<CorePulse.Context.IConsumeContext<RateMsg>>
    {
        private readonly Func<CorePulse.Context.IConsumeContext<RateMsg>, IFilter<CorePulse.Context.IConsumeContext<RateMsg>>, CancellationToken, Task> _handler;
        public DelegateFilter(Func<CorePulse.Context.IConsumeContext<RateMsg>, IFilter<CorePulse.Context.IConsumeContext<RateMsg>>, CancellationToken, Task> handler) => _handler = handler;
        public Task Send(CorePulse.Context.IConsumeContext<RateMsg> context, IFilter<CorePulse.Context.IConsumeContext<RateMsg>> next, CancellationToken cancellationToken)
            => _handler(context, next, cancellationToken);
    }

    private sealed class Ctx : CorePulse.Context.IConsumeContext<RateMsg>
    {
        private CorePulse.Primitives.Headers _headers;
        public Ctx(RateMsg message)
        {
            Message = message;
            _headers = message.Headers;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
            Endpoint = new CorePulse.Transports.EndpointSpec { Name = "test" };
        }
        public RateMsg Message { get; }
        public DateTimeOffset ReceiveTimestamp { get; } = DateTimeOffset.UtcNow;
        public int DeliveryAttempt { get; set; }
        public int RedeliveryCount { get; set; }
        public bool IsSettled { get; private set; }
        public CorePulse.Transports.EndpointSpec Endpoint { get; }
        public CorePulse.Primitives.MessageId MessageId { get; }
        public CorePulse.Primitives.CorrelationId CorrelationId { get; }
        public CorePulse.Primitives.Headers Headers => _headers;
        public CancellationToken CancellationToken { get; }
        public void Acknowledge() => IsSettled = true;
        public void Negate(string reason) { }
        public void Fault(Exception exception) { }
        public void SetHeader(string key, string value)
        {
            var b = new CorePulse.Primitives.HeadersBuilder();
            foreach (var kv in _headers)
                if (!string.Equals(kv.Key, key, StringComparison.Ordinal))
                    b.Add(kv.Key, kv.Value);
            _headers = b.Add(key, value).Build();
        }
    }
}

public sealed record RateMsg(string Payload) : CorePulse.Contracts.Message, CorePulse.Contracts.IEvent;
