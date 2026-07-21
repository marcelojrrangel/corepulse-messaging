using System.Diagnostics;
using System.Diagnostics.Metrics;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Diagnostics;
using CorePulse.Exceptions;
using CorePulse.Pipeline;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Diagnostics;

[Collection("Diagnostics")]
public sealed class MetricsSpecs
{
    public sealed record PublishTestEvent() : Message, IEvent;
    public sealed record ConsumeTestEvent() : Message;
    public sealed record DlqTestEvent() : Message;
    public sealed record RetryTestEvent() : Message;

    [Fact]
    public void ProducedCount_increments_on_publish()
    {
        using var collector = CollectMetrics("CorePulse.Messaging");
        var filter = new TelemetryPublishFilter<PublishTestEvent>();
        var ctx = new PublishCtx(new PublishTestEvent(), "orders");

        filter.Send(ctx, new DelegatePubFilter((c, n, ct) => Task.CompletedTask), default);

        collector.LastValue("messaging.produced.count").Should().Be(1);
    }

    [Fact]
    public void ConsumedCount_increments_on_consume()
    {
        using var collector = CollectMetrics("CorePulse.Messaging");
        var filter = new TelemetryConsumeFilter<ConsumeTestEvent>();
        var ctx = new ConsumeCtx(new ConsumeTestEvent(), "orders");

        filter.Send(ctx, new DelegateConsumeFilter((c, n, ct) => Task.CompletedTask), default);

        collector.LastValue("messaging.consumed.count").Should().Be(1);
    }

    [Fact]
    public void Duration_records_on_publish()
    {
        using var collector = CollectMetrics("CorePulse.Messaging");
        var filter = new TelemetryPublishFilter<PublishTestEvent>();
        var ctx = new PublishCtx(new PublishTestEvent(), "orders");

        filter.Send(ctx, new DelegatePubFilter((c, n, ct) => Task.CompletedTask), default);

        ((double)collector.LastValue("messaging.duration")!).Should().BeGreaterThan(0);
    }

    [Fact]
    public void DlqCount_increments_on_DLQ_route()
    {
        using var collector = CollectMetrics("CorePulse.Messaging");
        var filter = new DlqFilter<DlqTestEvent>(new DlqRouter());
        var ctx = new DlqCtx(new DlqTestEvent(), "orders");

        var act = () => filter.Send(ctx, new DelegateDlqFilter((c, n, ct) => throw new InvalidOperationException("fail")), default);

        act.Should().ThrowAsync<InvalidOperationException>();
        collector.LastValue("messaging.dlq.count").Should().Be(1);
    }

    [Fact]
    public void RetryCount_increments_on_transient_failure()
    {
        using var collector = CollectMetrics("CorePulse.Messaging");
        var policy = new RetryPolicyBuilder(RetryMode.Constant, TimeSpan.FromMilliseconds(1))
            .WithMaxAttempts(3)
            .Build();
        var filter = new RetryFilter<RetryTestEvent>(policy);
        var ctx = new RetryCtx(new RetryTestEvent(), "orders");

        var act = () => filter.Send(ctx, new DelegateRetryFilter((c, n, ct) => throw new TransientOperationException("transient")), default);

        act.Should().ThrowAsync<TransientOperationException>();
        collector.Sum("messaging.retry.count").Should().Be(2);
    }

    [Fact]
    public void InflightCount_returns_to_zero_after_publish()
    {
        using var collector = CollectMetrics("CorePulse.Messaging");
        var filter = new TelemetryPublishFilter<PublishTestEvent>();
        var ctx = new PublishCtx(new PublishTestEvent(), "orders");

        filter.Send(ctx, new DelegatePubFilter((c, n, ct) => Task.CompletedTask), default);

        collector.Sum("messaging.inflight.count").Should().Be(0);
    }

    private MeterCollector CollectMetrics(string meterName)
    {
        var collector = new MeterCollector();
        var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Meter.Name == meterName)
                l.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<int>((inst, value, _, _) => collector.Record(inst.Name, value));
        listener.SetMeasurementEventCallback<long>((inst, value, _, _) => collector.Record(inst.Name, value));
        listener.SetMeasurementEventCallback<double>((inst, value, _, _) => collector.Record(inst.Name, value));
        listener.Start();
        collector._listener = listener;
        return collector;
    }

    private sealed class MeterCollector : IDisposable
    {
        public MeterListener? _listener;
        private readonly Dictionary<string, object> _values = new();
        private readonly Dictionary<string, long> _sums = new();
        public void Record(string name, object value)
        {
            _values[name] = value;
            if (value is long l)
                _sums[name] = _sums.GetValueOrDefault(name) + l;
            else if (value is int i)
                _sums[name] = _sums.GetValueOrDefault(name) + i;
        }
        public object? LastValue(string name) => _values.GetValueOrDefault(name);
        public long Sum(string name) => _sums.GetValueOrDefault(name);
        public void Dispose() => _listener?.Dispose();
    }

    private sealed class PublishCtx : IPublishContext<PublishTestEvent>
    {
        private Headers _headers;
        public PublishCtx(PublishTestEvent message, string dest)
        {
            Message = message;
            _headers = message.Headers;
            Destination = new EndpointSpec { Name = dest };
            Endpoint = Destination;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }
        public PublishTestEvent Message { get; }
        public EndpointSpec Destination { get; }
        public EndpointSpec Endpoint { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers => _headers;
        public CancellationToken CancellationToken { get; }
        public void SetHeader(string key, string value)
        {
            var b = new HeadersBuilder();
            foreach (var kv in _headers)
                if (!string.Equals(kv.Key, key, StringComparison.Ordinal)) b.Add(kv.Key, kv.Value);
            _headers = b.Add(key, value).Build();
        }
    }

    private sealed class ConsumeCtx : IConsumeContext<ConsumeTestEvent>
    {
        private Headers _headers;
        public ConsumeCtx(ConsumeTestEvent message, string endpointName)
        {
            Message = message;
            _headers = message.Headers;
            Endpoint = new EndpointSpec { Name = endpointName };
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }
        public ConsumeTestEvent Message { get; }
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
                if (!string.Equals(kv.Key, key, StringComparison.Ordinal)) b.Add(kv.Key, kv.Value);
            _headers = b.Add(key, value).Build();
        }
    }

    private sealed class DlqCtx : IConsumeContext<DlqTestEvent>
    {
        private Headers _headers;
        public DlqCtx(DlqTestEvent message, string endpointName)
        {
            Message = message;
            _headers = message.Headers;
            Endpoint = new EndpointSpec { Name = endpointName };
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }
        public DlqTestEvent Message { get; }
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
                if (!string.Equals(kv.Key, key, StringComparison.Ordinal)) b.Add(kv.Key, kv.Value);
            _headers = b.Add(key, value).Build();
        }
    }

    private sealed class RetryCtx : IConsumeContext<RetryTestEvent>
    {
        private Headers _headers;
        public RetryCtx(RetryTestEvent message, string endpointName)
        {
            Message = message;
            _headers = message.Headers;
            Endpoint = new EndpointSpec { Name = endpointName };
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }
        public RetryTestEvent Message { get; }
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
                if (!string.Equals(kv.Key, key, StringComparison.Ordinal)) b.Add(kv.Key, kv.Value);
            _headers = b.Add(key, value).Build();
        }
    }

    private sealed class DelegatePubFilter : IFilter<IPublishContext<PublishTestEvent>>
    {
        private readonly Func<IPublishContext<PublishTestEvent>, IFilter<IPublishContext<PublishTestEvent>>, CancellationToken, Task> _h;
        public DelegatePubFilter(Func<IPublishContext<PublishTestEvent>, IFilter<IPublishContext<PublishTestEvent>>, CancellationToken, Task> h) => _h = h;
        public Task Send(IPublishContext<PublishTestEvent> c, IFilter<IPublishContext<PublishTestEvent>> n, CancellationToken ct) => _h(c, n, ct);
    }

    private sealed class DelegateConsumeFilter : IFilter<IConsumeContext<ConsumeTestEvent>>
    {
        private readonly Func<IConsumeContext<ConsumeTestEvent>, IFilter<IConsumeContext<ConsumeTestEvent>>, CancellationToken, Task> _h;
        public DelegateConsumeFilter(Func<IConsumeContext<ConsumeTestEvent>, IFilter<IConsumeContext<ConsumeTestEvent>>, CancellationToken, Task> h) => _h = h;
        public Task Send(IConsumeContext<ConsumeTestEvent> c, IFilter<IConsumeContext<ConsumeTestEvent>> n, CancellationToken ct) => _h(c, n, ct);
    }

    private sealed class DelegateDlqFilter : IFilter<IConsumeContext<DlqTestEvent>>
    {
        private readonly Func<IConsumeContext<DlqTestEvent>, IFilter<IConsumeContext<DlqTestEvent>>, CancellationToken, Task> _h;
        public DelegateDlqFilter(Func<IConsumeContext<DlqTestEvent>, IFilter<IConsumeContext<DlqTestEvent>>, CancellationToken, Task> h) => _h = h;
        public Task Send(IConsumeContext<DlqTestEvent> c, IFilter<IConsumeContext<DlqTestEvent>> n, CancellationToken ct) => _h(c, n, ct);
    }

    private sealed class DelegateRetryFilter : IFilter<IConsumeContext<RetryTestEvent>>
    {
        private readonly Func<IConsumeContext<RetryTestEvent>, IFilter<IConsumeContext<RetryTestEvent>>, CancellationToken, Task> _h;
        public DelegateRetryFilter(Func<IConsumeContext<RetryTestEvent>, IFilter<IConsumeContext<RetryTestEvent>>, CancellationToken, Task> h) => _h = h;
        public Task Send(IConsumeContext<RetryTestEvent> c, IFilter<IConsumeContext<RetryTestEvent>> n, CancellationToken ct) => _h(c, n, ct);
    }

    private sealed class DlqRouter : IDlqRouter
    {
        public Task RouteToDlqAsync<T>(IConsumeContext<T> context, Exception exception, CancellationToken cancellationToken) where T : Message
            => Task.CompletedTask;
    }
}
