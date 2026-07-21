#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Core.Serialization;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;
using CorePulse.Transports.RabbitMQ;
using CorePulse.UnitTests.Transports.Kafka;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.RabbitMq;
using Xunit;

namespace CorePulse.UnitTests.Transports.RabbitMQ;

public sealed record RabbitTestEvent(string Data) : Message, IEvent;
public sealed record RabbitTestCommand(string Data) : Message, ICommand;

public sealed class RabbitMqTransportSpecs : IAsyncLifetime
{
    private readonly RabbitMqContainer _container = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-management")
        .WithUsername("corepulse")
        .WithPassword("corepulse123")
        .Build();

    private RabbitMqTransport? _transport;
    private RabbitMqOptions? _options;
    private RabbitMqConnectionManager? _connectionManager;
    private readonly ISerializer _serializer = new SystemTextJsonSerializer();
    private readonly NamingConvention _naming = NamingConvention.KebabCase;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        _options = new RabbitMqOptions
        {
            Connections = new()
            {
                new RabbitMqOptions.ConnectionEntry
                {
                    Host = _container.Hostname,
                    Port = _container.GetMappedPublicPort(5672)
                }
            },
            Username = "corepulse",
            Password = "corepulse123",
            PublisherConfirms = true,
            Mandatory = true
        };

        _connectionManager = new RabbitMqConnectionManager(_options, NullLogger<RabbitMqConnectionManager>.Instance);

        _transport = new RabbitMqTransport(
            _connectionManager,
            _options,
            _naming,
            _serializer,
            NullLogger<RabbitMqTransport>.Instance,
            NullLoggerFactory.Instance);

        await _transport.StartAsync();
    }

    [RequiresDockerFact]
    public async Task Publisher_confirm_receives_ack()
    {
        var planner = await _transport!.CreateTopologyPlannerAsync();
        var endpoint = new EndpointSpec { Name = "confirm-test", Kind = EndpointKind.Event };
        await planner.DeclareEndpointAsync(endpoint);

        var producer = await _transport.CreateProducerAsync();

        var evt = new RabbitTestEvent("hello-confirm");
        var headers = new HeadersBuilder()
            .WithMessageId(MessageId.NewGuid())
            .WithCorrelationId(CorrelationId.New())
            .Build();
        var ctx = new TestPublishCtx<RabbitTestEvent>(evt, headers, endpoint);

        var receipt = await producer.PublishAsync(ctx, CancellationToken.None);

        receipt.Should().NotBeNull();
        receipt.Confirmed.Should().BeTrue();
    }

    [RequiresDockerFact]
    public async Task Topology_creates_exchange_and_queue()
    {
        var planner = await _transport!.CreateTopologyPlannerAsync();
        var eventEndpoint = new EndpointSpec { Name = "order-created", Kind = EndpointKind.Event };
        var commandEndpoint = new EndpointSpec { Name = "create-order", Kind = EndpointKind.Command };

        await planner.DeclareEndpointAsync(eventEndpoint);
        await planner.DeclareEndpointAsync(commandEndpoint);
        await planner.DeclareDlqAsync(eventEndpoint);

        await planner.DeleteEndpointAsync(eventEndpoint);
        await planner.DeleteEndpointAsync(commandEndpoint);
    }

    [RequiresDockerFact]
    public async Task Topology_mismatch_throws_TopologyConflictException()
    {
        var planner = await _transport!.CreateTopologyPlannerAsync();

        // Declara como Event (topic) primeiro
        var endpoint = new EndpointSpec { Name = "conflict-test", Kind = EndpointKind.Event };
        await planner.DeclareEndpointAsync(endpoint);

        // Declara com mesmo nome mas tipo diferente (Command = direct) -> conflito
        var mismatchedEndpoint = new EndpointSpec { Name = "conflict-test", Kind = EndpointKind.Command };

        Func<Task> act = () => planner.DeclareEndpointAsync(mismatchedEndpoint, CancellationToken.None);
        await act.Should().ThrowAsync<TopologyConflictException>();
    }

    [RequiresDockerFact]
    public async Task Producer_publishes_and_consumer_receives()
    {
        var planner = await _transport!.CreateTopologyPlannerAsync();
        var endpoint = new EndpointSpec { Name = "pubsub-test", Kind = EndpointKind.Event };
        await planner.DeclareEndpointAsync(endpoint);

        var producer = await _transport.CreateProducerAsync();
        var channel = (RabbitMqConsumerChannel)await _transport.CreateConsumerAsync(endpoint);
        await channel.StartAsync();

        var received = new TaskCompletionSource<DeliveredMessage>();
        channel.OnMessage.AddHandler(msg =>
        {
            received.TrySetResult(msg);
            return Task.CompletedTask;
        });

        var evt = new RabbitTestEvent("hello-rmq");
        var headers = new HeadersBuilder()
            .WithMessageId(MessageId.NewGuid())
            .WithCorrelationId(CorrelationId.New())
            .Build();
        var ctx = new TestPublishCtx<RabbitTestEvent>(evt, headers, endpoint);

        await producer.PublishAsync(ctx, CancellationToken.None);

        var delivered = await received.Task.WaitAsync(TimeSpan.FromSeconds(30));
        delivered.Should().NotBeNull();
        var bodyBytes = delivered.Body is byte[] b ? b : [.. delivered.Body];
        var body = _serializer.Deserialize(bodyBytes, typeof(RabbitTestEvent));
        body.Should().BeOfType<RabbitTestEvent>();
        ((RabbitTestEvent)body!).Data.Should().Be("hello-rmq");
    }

    public async Task DisposeAsync()
    {
        if (_transport is not null) await _transport.StopAsync();
        await _container.DisposeAsync();
    }
}
