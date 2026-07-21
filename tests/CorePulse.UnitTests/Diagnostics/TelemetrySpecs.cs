using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Diagnostics;
using CorePulse.Pipeline;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Diagnostics;

public sealed record TelemetryEvent(string Payload) : Message, IEvent;
public sealed record TelemetryCommand(string Payload) : Message, ICommand;
public sealed record TelemetryConsumed(string Payload) : Message, IEvent;

[Collection("Diagnostics")]
public class TelemetrySpecs : IDisposable
{
    private readonly List<Activity> _activities = new List<Activity>();
    private readonly ActivityListener _listener;

    public TelemetrySpecs()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == CorePulseDiagnostics.MessagingSourceName,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllData,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStarted = a => _activities.Add(a),
            ActivityStopped = a => { }
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose()
    {
        _listener.Dispose();
    }

    [Fact]
    public async Task Publish_filter_creates_span_with_semconv()
    {
        var filter = new TelemetryPublishFilter<TelemetryEvent>();
        var ctx = new PubCtx(new TelemetryEvent("test"), "orders");
        var next = new DelegatePubFilter((c, n, ct) => Task.CompletedTask);

        await filter.Send(ctx, next, CancellationToken.None);

        var span = _activities.SingleOrDefault(a => a.DisplayName == "orders publish");
        span.Should().NotBeNull();
        span!.Tags.Should().Contain(t => t.Key == "messaging.operation.type" && t.Value!.ToString() == "publish");
        span.Tags.Should().Contain(t => t.Key == "messaging.destination.name" && t.Value!.ToString() == "orders");
    }

    [Fact]
    public async Task Send_filter_creates_span_with_send_operation()
    {
        var filter = new TelemetrySendFilter<TelemetryCommand>();
        var ctx = new SendCtx(new TelemetryCommand("cmd"), "cmd-queue");
        var next = new DelegateSendFilter((c, n, ct) => Task.CompletedTask);

        await filter.Send(ctx, next, CancellationToken.None);

        var span = _activities.SingleOrDefault(a => a.DisplayName == "cmd-queue send");
        span.Should().NotBeNull();
        span!.Tags.Should().Contain(t => t.Key == "messaging.operation.type" && t.Value!.ToString() == "send");
    }

    [Fact]
    public async Task Consume_filter_creates_process_span()
    {
        var filter = new TelemetryConsumeFilter<TelemetryConsumed>();
        var ctx = new ConsumeCtx(new TelemetryConsumed("msg"), "my-endpoint");
        var next = new DelegateConsumeFilter((c, n, ct) => Task.CompletedTask);

        await filter.Send(ctx, next, CancellationToken.None);

        var span = _activities.SingleOrDefault(a => a.DisplayName == "my-endpoint process");
        span.Should().NotBeNull();
    }

    [Fact]
    public async Task Consume_filter_records_exception_on_error()
    {
        var filter = new TelemetryConsumeFilter<TelemetryConsumed>();
        var ctx = new ConsumeCtx(new TelemetryConsumed("fail"), "failing");
        var next = new DelegateConsumeFilter((c, n, ct) => throw new InvalidOperationException("boom"));

        var act = () => filter.Send(ctx, next, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        var span = _activities.SingleOrDefault(a => a.DisplayName == "failing process");
        span.Should().NotBeNull();
        span!.Status.Should().Be(ActivityStatusCode.Error);
    }

    [Fact]
    public async Task Publish_filter_sets_traceparent_header()
    {
        var filter = new TelemetryPublishFilter<TelemetryEvent>();
        var ctx = new PubCtx(new TelemetryEvent("trace"), "traced");
        var next = new DelegatePubFilter((c, n, ct) => Task.CompletedTask);

        await filter.Send(ctx, next, CancellationToken.None);

        ctx.Headers.GetOrNull("traceparent").Should().NotBeNull();
    }

    private sealed class PubCtx : IPublishContext<TelemetryEvent>
    {
        private Headers _headers;
        public PubCtx(TelemetryEvent message, string dest)
        {
            Message = message;
            _headers = message.Headers;
            Destination = new EndpointSpec { Name = dest };
            Endpoint = Destination;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }
        public TelemetryEvent Message { get; }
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

    private sealed class SendCtx : ISendContext<TelemetryCommand>
    {
        private Headers _headers;
        public SendCtx(TelemetryCommand message, string dest)
        {
            Message = message;
            _headers = message.Headers;
            Destination = new EndpointSpec { Name = dest };
            Endpoint = Destination;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }
        public TelemetryCommand Message { get; }
        public EndpointSpec? ReplyTo { get; set; }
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

    private sealed class ConsumeCtx : IConsumeContext<TelemetryConsumed>
    {
        private Headers _headers;
        public ConsumeCtx(TelemetryConsumed message, string endpointName)
        {
            Message = message;
            _headers = message.Headers;
            Endpoint = new EndpointSpec { Name = endpointName };
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
        }
        public TelemetryConsumed Message { get; }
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

    private sealed class DelegatePubFilter : IFilter<IPublishContext<TelemetryEvent>>
    {
        private readonly Func<IPublishContext<TelemetryEvent>, IFilter<IPublishContext<TelemetryEvent>>, CancellationToken, Task> _h;
        public DelegatePubFilter(Func<IPublishContext<TelemetryEvent>, IFilter<IPublishContext<TelemetryEvent>>, CancellationToken, Task> h) => _h = h;
        public Task Send(IPublishContext<TelemetryEvent> c, IFilter<IPublishContext<TelemetryEvent>> n, CancellationToken ct) => _h(c, n, ct);
    }

    private sealed class DelegateSendFilter : IFilter<ISendContext<TelemetryCommand>>
    {
        private readonly Func<ISendContext<TelemetryCommand>, IFilter<ISendContext<TelemetryCommand>>, CancellationToken, Task> _h;
        public DelegateSendFilter(Func<ISendContext<TelemetryCommand>, IFilter<ISendContext<TelemetryCommand>>, CancellationToken, Task> h) => _h = h;
        public Task Send(ISendContext<TelemetryCommand> c, IFilter<ISendContext<TelemetryCommand>> n, CancellationToken ct) => _h(c, n, ct);
    }

    private sealed class DelegateConsumeFilter : IFilter<IConsumeContext<TelemetryConsumed>>
    {
        private readonly Func<IConsumeContext<TelemetryConsumed>, IFilter<IConsumeContext<TelemetryConsumed>>, CancellationToken, Task> _h;
        public DelegateConsumeFilter(Func<IConsumeContext<TelemetryConsumed>, IFilter<IConsumeContext<TelemetryConsumed>>, CancellationToken, Task> h) => _h = h;
        public Task Send(IConsumeContext<TelemetryConsumed> c, IFilter<IConsumeContext<TelemetryConsumed>> n, CancellationToken ct) => _h(c, n, ct);
    }
}
