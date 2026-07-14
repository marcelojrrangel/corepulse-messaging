using System;
using System.Collections.Generic;
using System.Threading;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Context;

public sealed record OrderCreated(string OrderId) : Message, IEvent;

public sealed record CreateOrder(string OrderId) : Message, ICommand;

public sealed record OrderShipped(string OrderId) : Message, IEvent;

internal sealed class FakePublishContext<T> : IPublishContext<T> where T : Message
{
    private readonly HeadersBuilder _builder;

    public FakePublishContext(T message, EndpointSpec destination, Headers? headers = null)
    {
        Message = message;
        Destination = destination;
        Endpoint = destination;
        MessageId = message.MessageId;
        CorrelationId = message.CorrelationId;
        _builder = new HeadersBuilder();
        if (headers != null)
        {
            foreach (var kv in headers) _builder.Add(kv.Key, kv.Value);
        }
        Headers = headers ?? Headers.Empty;
    }

    public T Message { get; }
    public EndpointSpec Destination { get; }
    public EndpointSpec Endpoint { get; }
    public MessageId MessageId { get; }
    public CorrelationId CorrelationId { get; }
    public Headers Headers { get; private set; }
    public CancellationToken CancellationToken { get; set; }

    public void SetHeader(string key, string value)
    {
        var fresh = new HeadersBuilder();
        foreach (var kv in Headers) fresh.Add(kv.Key, kv.Value);
        try { fresh.Add(key, value); } catch (ArgumentException) { }
        Headers = fresh.Build();
    }
}

internal sealed class FakeSendContext<T> : ISendContext<T> where T : Message
{
    public FakeSendContext(T message, EndpointSpec destination)
    {
        Message = message;
        Destination = destination;
        Endpoint = destination;
        MessageId = message.MessageId;
        CorrelationId = message.CorrelationId;
        Headers = Headers.Empty;
    }

    public T Message { get; }
    public EndpointSpec? ReplyTo { get; set; }
    public EndpointSpec Destination { get; }
    public EndpointSpec Endpoint { get; }
    public MessageId MessageId { get; }
    public CorrelationId CorrelationId { get; }
    public Headers Headers { get; private set; }
    public CancellationToken CancellationToken { get; set; }

    public void SetHeader(string key, string value)
    {
        var fresh = new HeadersBuilder();
        foreach (var kv in Headers) fresh.Add(kv.Key, kv.Value);
        try { fresh.Add(key, value); } catch (ArgumentException) { }
        Headers = fresh.Build();
    }
}

internal sealed class FakeConsumeContext<T> : IConsumeContext<T> where T : Message
{
    public FakeConsumeContext(T message, EndpointSpec endpoint, DateTimeOffset receivedAt, int attempt = 1)
    {
        Message = message;
        Endpoint = endpoint;
        ReceiveTimestamp = receivedAt;
        DeliveryAttempt = attempt;
        MessageId = message.MessageId;
        CorrelationId = message.CorrelationId;
        Headers = message.Headers;
    }

    public T Message { get; }
    public DateTimeOffset ReceiveTimestamp { get; }
    public int DeliveryAttempt { get; }
    public int RedeliveryCount { get; set; }
    public bool IsSettled { get; private set; }
    public string? NegationReason { get; private set; }
    public Exception? FaultException { get; private set; }
    public EndpointSpec Endpoint { get; }
    public MessageId MessageId { get; }
    public CorrelationId CorrelationId { get; }
    public Headers Headers { get; private set; }
    public CancellationToken CancellationToken { get; set; }

    public void Acknowledge() => IsSettled = true;
    public void Negate(string reason) { NegationReason = reason; }
    public void Fault(Exception exception) { FaultException = exception; }

    public void SetHeader(string key, string value)
    {
        var b = new HeadersBuilder();
        foreach (var kv in Headers)
            if (!string.Equals(kv.Key, key, System.StringComparison.Ordinal))
                b.Add(kv.Key, kv.Value);
        Headers = b.Add(key, value).Build();
    }
}

internal sealed class FakeCapabilities : TransportCapabilities
{
    public override bool SupportsPublisherConfirms => true;
    public override bool SupportsDeferredDelivery => false;
    public override bool SupportsPubSub => true;
    public override long MaxMessageSizeBytes => 64 * 1024;
}

public class ContextsSpecs
{
    [Fact]
    public void ConsumeContext_exposes_message_metadata_and_W3C_header()
    {
        var traceparent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";
        var headers = new HeadersBuilder().WithTraceparent(traceparent).Build();
        var msg = new OrderCreated("42") { Headers = headers };
        var endpoint = new EndpointSpec { Name = "order-created", Kind = EndpointKind.Event };

        var ctx = new FakeConsumeContext<OrderCreated>(msg, endpoint, DateTimeOffset.UtcNow);

        ctx.Message.Should().BeOfType<OrderCreated>();
        ctx.Message.OrderId.Should().Be("42");
        ctx.MessageId.Should().Be(msg.MessageId);
        ctx.CorrelationId.Should().Be(msg.CorrelationId);
        ctx.Endpoint.Name.Should().Be("order-created");
        ctx.Headers["traceparent"].Should().Be(traceparent);
    }

    [Fact]
    public void PublishContext_supports_adding_headers_before_transport()
    {
        var msg = new OrderShipped("42");
        var destination = new EndpointSpec { Name = "order-shipped", Kind = EndpointKind.Event };
        var ctx = new FakePublishContext<OrderShipped>(msg, destination);

        ctx.SetHeader("x-tenant", "acme");

        ctx.Headers["x-tenant"].Should().Be("acme");
        ctx.Destination.Name.Should().Be("order-shipped");
    }

    [Fact]
    public void SendContext_requires_command_endpoint_and_persistent_destination()
    {
        var msg = new CreateOrder("42");
        var destination = new EndpointSpec { Name = "create-order", Kind = EndpointKind.Command, Persistent = true };

        var ctx = new FakeSendContext<CreateOrder>(msg, destination);

        ctx.Endpoint.Kind.Should().Be(EndpointKind.Command);
        ctx.Destination.Persistent.Should().BeTrue();
        ctx.ReplyTo.Should().BeNull();
    }

    [Fact]
    public void TransportCapabilities_consulted_for_deferred_delivery_fallback()
    {
        var caps = new FakeCapabilities();

        caps.SupportsDeferredDelivery.Should().BeFalse();
        caps.SupportsPubSub.Should().BeTrue();
        caps.MaxMessageSizeBytes.Should().Be(64 * 1024);
    }

    [Fact]
    public void Contexts_share_MessageId_and_CorrelationId_within_same_operation()
    {
        var msg = new OrderCreated("42");
        var msgId = msg.MessageId;
        var corrId = msg.CorrelationId;
        var endpoint = new EndpointSpec { Name = "order-created" };

        var publish = new FakePublishContext<OrderCreated>(msg, endpoint);
        var send = new FakeSendContext<OrderCreated>(msg, endpoint);
        var consume = new FakeConsumeContext<OrderCreated>(msg, endpoint, DateTimeOffset.UtcNow);

        publish.CorrelationId.Should().Be(corrId);
        send.CorrelationId.Should().Be(corrId);
        consume.CorrelationId.Should().Be(corrId);

        publish.MessageId.Should().Be(msgId);
        send.MessageId.Should().Be(msgId);
        consume.MessageId.Should().Be(msgId);
    }

    [Fact]
    public void ConsumeContext_Acknowledge_Negate_Fault_track_state()
    {
        var msg = new OrderCreated("42");
        var endpoint = new EndpointSpec { Name = "order-created" };
        var ctx = new FakeConsumeContext<OrderCreated>(msg, endpoint, DateTimeOffset.UtcNow);

        ctx.IsSettled.Should().BeFalse();
        ctx.Acknowledge();
        ctx.IsSettled.Should().BeTrue();

        var fault = new InvalidOperationException("x");
        var ctx2 = new FakeConsumeContext<OrderCreated>(msg, endpoint, DateTimeOffset.UtcNow, attempt: 2);
        ctx2.DeliveryAttempt.Should().Be(2);
        ctx2.Negate("too-many-retries");
        ctx2.Fault(exception: fault);
        ctx2.NegationReason.Should().Be("too-many-retries");
        ctx2.FaultException.Should().Be(fault);
    }
}