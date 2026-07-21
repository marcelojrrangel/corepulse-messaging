using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Events;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Transports;

public sealed record EventForTransport(string Payload) : Message, IEvent;
public sealed record CommandForTransport(string Payload) : Message, ICommand;

internal sealed class FakeTransport : ITransport
{
    public string Name => "fake";
    public ITransportCapabilities Capabilities { get; } = new FakeCaps();
    public int Starts { get; private set; }
    public int Stops { get; private set; }
    public FakeProducer? LastProducer { get; private set; }
    public FakeConsumerChannel? LastConsumer { get; private set; }
    public FakeTopologyPlanner? LastTopology { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken = default) { Starts++; return Task.CompletedTask; }
    public Task StopAsync(CancellationToken cancellationToken = default) { Stops++; return Task.CompletedTask; }
    public Task<IProducer> CreateProducerAsync(CancellationToken cancellationToken = default)
    {
        LastProducer = new FakeProducer();
        return Task.FromResult<IProducer>(LastProducer);
    }
    public Task<IConsumerChannel> CreateConsumerAsync(EndpointSpec endpoint, CancellationToken cancellationToken = default)
    {
        LastConsumer = new FakeConsumerChannel(endpoint);
        return Task.FromResult<IConsumerChannel>(LastConsumer);
    }
    public Task<ITopologyPlanner> CreateTopologyPlannerAsync(CancellationToken cancellationToken = default)
    {
        LastTopology = new FakeTopologyPlanner();
        return Task.FromResult<ITopologyPlanner>(LastTopology);
    }
}

internal sealed class FakeCaps : TransportCapabilities
{
    public override bool SupportsPublisherConfirms => true;
    public override bool SupportsPubSub => true;
    public override long MaxMessageSizeBytes => 1024;
}

internal sealed class FakeProducer : IProducer
{
    public DeliveryReceipt? LastEventReceipt { get; private set; }
    public DeliveryReceipt? LastCommandReceipt { get; private set; }

    public Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken cancellationToken) where TEvent : Message, IEvent
    {
        var tag = new DeliveryTag($"evt-{Guid.NewGuid():N}", sequence: 1L);
        var receipt = new DeliveryReceipt(tag, confirmed: true);
        LastEventReceipt = receipt;
        return Task.FromResult(receipt);
    }

    public Task<DeliveryReceipt> SendAsync<TCommand>(ISendContext<TCommand> context, CancellationToken cancellationToken) where TCommand : Message, ICommand
    {
        var tag = new DeliveryTag($"cmd-{Guid.NewGuid():N}", sequence: 1L);
        var receipt = new DeliveryReceipt(tag, confirmed: false);
        LastCommandReceipt = receipt;
        return Task.FromResult(receipt);
    }

    public Task<DeliveryReceipt> PublishRawAsync(Type messageType, byte[] payload, CorePulse.Primitives.Headers headers, EndpointSpec destination, CancellationToken cancellationToken)
    {
        var tag = new DeliveryTag($"raw-{Guid.NewGuid():N}", sequence: 1L);
        return Task.FromResult(new DeliveryReceipt(tag, confirmed: true));
    }
}

internal sealed class FakeConsumerChannel : IConsumerChannel
{
    public EndpointSpec Endpoint { get; }
    public AsyncEvent<DeliveredMessage> OnMessage { get; } = new AsyncEvent<DeliveredMessage>();
    public bool Started { get; private set; }
    public bool Stopped { get; private set; }
    public (DeliveryTag tag, bool requeue, string? reason)? LastNack { get; private set; }
    public DeliveryTag? LastAck { get; private set; }

    public FakeConsumerChannel(EndpointSpec endpoint) { Endpoint = endpoint; }

    public Task StartAsync(CancellationToken cancellationToken = default) { Started = true; return Task.CompletedTask; }
    public Task StopAsync(CancellationToken cancellationToken = default) { Stopped = true; return Task.CompletedTask; }

    public Task AcknowledgeAsync(DeliveryTag tag, CancellationToken cancellationToken = default)
    {
        LastAck = tag;
        return Task.CompletedTask;
    }

    public Task NackAsync(DeliveryTag tag, bool requeue, string? reason = null, CancellationToken cancellationToken = default)
    {
        LastNack = (tag, requeue, reason);
        return Task.CompletedTask;
    }

    public async Task DeliverAsync(DeliveredMessage msg)
    {
        await OnMessage.InvokeAsync(msg);
    }

    public ValueTask DisposeAsync() { Stopped = true; return default; }

    public Task DeliverOnceAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class FakeTopologyPlanner : ITopologyPlanner
{
    private readonly Dictionary<string, EndpointKind> _declared = new Dictionary<string, EndpointKind>(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, EndpointKind> Declared => _declared;
    public int DlqDeclared { get; private set; }
    public int Deletes { get; private set; }

    public Task DeclareEndpointAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
    {
        if (_declared.TryGetValue(spec.Name, out var existing) && existing != spec.Kind)
        {
            throw new TopologyConflictException(spec.Name, $"Endpoint '{spec.Name}' já declarado como {existing}, conflita com {spec.Kind}.");
        }
        _declared[spec.Name] = spec.Kind;
        return Task.CompletedTask;
    }

    public Task DeclareDlqAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
    {
        DlqDeclared++;
        return Task.CompletedTask;
    }

    public Task DeleteEndpointAsync(EndpointSpec spec, bool includeDlq = true, CancellationToken cancellationToken = default)
    {
        _declared.Remove(spec.Name);
        Deletes++;
        return Task.CompletedTask;
    }
}

public class TransportSpiSpecs
{
    [Fact]
    public async Task ITransport_exposes_lifecycle_and_factories()
    {
        var transport = new FakeTransport();

        await transport.StartAsync();
        var producer = await transport.CreateProducerAsync();
        var consumer = await transport.CreateConsumerAsync(new EndpointSpec { Name = "x", Kind = EndpointKind.Event });
        var topology = await transport.CreateTopologyPlannerAsync();

        producer.Should().NotBeNull();
        consumer.Should().NotBeNull();
        topology.Should().NotBeNull();
        transport.Capabilities.Should().NotBeNull();
        transport.Starts.Should().Be(1);
    }

    [Fact]
    public async Task IProducer_returns_DeliveryReceipt_with_non_empty_tag()
    {
        var transport = new FakeTransport();
        var producer = await transport.CreateProducerAsync();
        var evt = new EventForTransport("hello");
        var ctx = new FakePublishCtx<EventForTransport>(evt, new EndpointSpec { Name = "events", Kind = EndpointKind.Event });

        var receipt = await producer.PublishAsync(ctx, CancellationToken.None);

        receipt.Tag.Value.Should().NotBeNullOrEmpty();
        receipt.Confirmed.Should().BeTrue();
    }

    [Fact]
    public async Task IConsumerChannel_fires_OnMessage_and_calls_Ack()
    {
        var transport = new FakeTransport();
        var endpoint = new EndpointSpec { Name = "orders", Kind = EndpointKind.Event };
        var channel = (FakeConsumerChannel)await transport.CreateConsumerAsync(endpoint);
        await channel.StartAsync();

        DeliveryTag? ackedTag = null;
        channel.OnMessage.AddHandler(async msg =>
        {
            ackedTag = msg.Tag;
            await channel.AcknowledgeAsync(msg.Tag);
        });

        var msg = new DeliveredMessage(new byte[] { 1, 2, 3 }, Headers.Empty, new DeliveryTag("d-1", sequence: 1L), endpoint);
        await channel.DeliverAsync(msg);

        channel.Started.Should().BeTrue();
        ackedTag.Should().NotBeNull();
        ackedTag!.Value.Value.Should().Be("d-1");
        channel.LastAck.Should().Be(msg.Tag);
    }

    [Fact]
    public async Task IConsumerChannel_Nack_with_requeue_returns_to_queue()
    {
        var transport = new FakeTransport();
        var endpoint = new EndpointSpec { Name = "orders", Kind = EndpointKind.Event };
        var channel = (FakeConsumerChannel)await transport.CreateConsumerAsync(endpoint);
        var tag = new DeliveryTag("d-fail", sequence: 2L);

        channel.OnMessage.AddHandler(async msg =>
        {
            await channel.NackAsync(msg.Tag, requeue: true, reason: "timeout");
        });

        var msg = new DeliveredMessage(Array.Empty<byte>(), Headers.Empty, tag, endpoint);
        await channel.DeliverAsync(msg);

        channel.LastNack.Should().NotBeNull();
        channel.LastNack!.Value.requeue.Should().BeTrue();
        channel.LastNack.Value.reason.Should().Be("timeout");
    }

    [Fact]
    public async Task ITopologyPlanner_DeclareEndpoint_is_idempotent()
    {
        var topology = new FakeTopologyPlanner();
        var spec = new EndpointSpec { Name = "orders", Kind = EndpointKind.Event };

        await topology.DeclareEndpointAsync(spec);
        var act = async () => await topology.DeclareEndpointAsync(spec);

        await act.Should().NotThrowAsync();
        topology.Declared["orders"].Should().Be(EndpointKind.Event);
    }

    [Fact]
    public async Task ITopologyPlanner_declares_DLQ_associated()
    {
        var topology = new FakeTopologyPlanner();
        var spec = new EndpointSpec { Name = "orders", Kind = EndpointKind.Event };

        await topology.DeclareEndpointAsync(spec);
        await topology.DeclareDlqAsync(spec);

        topology.DlqDeclared.Should().Be(1);
    }

    [Fact]
    public async Task ITopologyPlanner_conflict_throws_TopologyConflictException()
    {
        var topology = new FakeTopologyPlanner();

        await topology.DeclareEndpointAsync(new EndpointSpec { Name = "orders", Kind = EndpointKind.Event });
        var act = async () => await topology.DeclareEndpointAsync(new EndpointSpec { Name = "orders", Kind = EndpointKind.Command });

        await act.Should().ThrowAsync<TopologyConflictException>()
            .WithMessage("*orders*");
    }

    private sealed class FakePublishCtx<T> : IPublishContext<T> where T : Message, IEvent
    {
        public FakePublishCtx(T message, EndpointSpec dest) { Message = message; Destination = dest; Endpoint = dest; MessageId = message.MessageId; CorrelationId = message.CorrelationId; Headers = message.Headers; }
        public T Message { get; }
        public EndpointSpec Destination { get; }
        public EndpointSpec Endpoint { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers { get; private set; }
        public CancellationToken CancellationToken { get; }
        public void SetHeader(string key, string value)
        {
            var b = new HeadersBuilder();
            foreach (var kv in Headers) b.Add(kv.Key, kv.Value);
            Headers = b.Add(key, value).Build();
        }
    }
}