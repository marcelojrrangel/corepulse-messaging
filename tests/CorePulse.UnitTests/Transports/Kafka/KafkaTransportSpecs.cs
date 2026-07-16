using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Core.Serialization;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;
using CorePulse.Transports.Kafka;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.Kafka;
using Xunit;

namespace CorePulse.UnitTests.Transports.Kafka;

public sealed class RequiresDockerFact : FactAttribute
{
    public RequiresDockerFact()
    {
        var isDockerRunning = IsDockerRunning();
        if (!isDockerRunning)
            Skip = "Docker is not running. Install Docker to run this test.";
    }

    private static bool IsDockerRunning()
    {
        try
        {
            using var process = new System.Diagnostics.Process();
            process.StartInfo.FileName = "docker";
            process.StartInfo.Arguments = "info";
            process.StartInfo.RedirectStandardOutput = true;
            process.StartInfo.RedirectStandardError = true;
            process.StartInfo.UseShellExecute = false;
            process.StartInfo.CreateNoWindow = true;
            process.Start();
            var exited = process.WaitForExit(3000);
            return exited && process.ExitCode == 0;
        }
        catch { return false; }
    }
}

public sealed record KafkaTestEvent(string Data) : Message, IEvent;

    public class KafkaTransportSpecs : IAsyncLifetime
{
    private readonly KafkaContainer _container = new KafkaBuilder()
        .WithImage("confluentinc/confluent-local:7.7.0")
        .Build();

    private KafkaTransport? _transport;
    private KafkaOptions? _options;
    private ISerializer _serializer = new SystemTextJsonSerializer();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        _options = new KafkaOptions
        {
            BootstrapServers = _container.GetBootstrapAddress(),
            ConsumerGroupId = $"test-{Guid.NewGuid():N}",
            EnableAutoCommit = false,
            TopicNumPartitions = 1,
            TopicReplicationFactor = 1,
        };
        var connectionManager = new KafkaConnectionManager(_options, NullLogger<KafkaConnectionManager>.Instance);
        var naming = new NamingConvention("test");
        _transport = new KafkaTransport(connectionManager, _serializer, naming, _options,
            NullLogger<KafkaTransport>.Instance, NullLoggerFactory.Instance);
        await _transport.StartAsync();
    }

    [RequiresDockerFact]
    public async Task Producer_publishes_and_consumer_receives()
    {
        var planner = await _transport!.CreateTopologyPlannerAsync();
        var endpoint = new EndpointSpec { Name = "test-event", Kind = EndpointKind.Event };
        await planner.DeclareEndpointAsync(endpoint);

        var producer = await _transport.CreateProducerAsync();
        var channel = (KafkaConsumerChannel)await _transport.CreateConsumerAsync(endpoint);
        await channel.StartAsync();

        var received = new TaskCompletionSource<DeliveredMessage>();
        channel.OnMessage.AddHandler(msg =>
        {
            received.TrySetResult(msg);
            return Task.CompletedTask;
        });

        var evt = new KafkaTestEvent("hello-kafka");
        var headers = new HeadersBuilder()
            .WithMessageId(MessageId.NewGuid())
            .WithCorrelationId(CorrelationId.New())
            .Build();
        var ctx = new TestPublishCtx<KafkaTestEvent>(evt, headers, endpoint);

        await producer.PublishAsync(ctx, CancellationToken.None);

        var delivered = await received.Task.WaitAsync(TimeSpan.FromSeconds(30));
        delivered.Should().NotBeNull();
        var body = _serializer.Deserialize(delivered.Body is byte[] b ? b : throw new Exception(), typeof(KafkaTestEvent));
        body.Should().BeOfType<KafkaTestEvent>();
        ((KafkaTestEvent)body).Data.Should().Be("hello-kafka");
    }

    [RequiresDockerFact]
    public async Task Topology_creates_topic_and_dlq()
    {
        var planner = await _transport!.CreateTopologyPlannerAsync();
        var endpoint = new EndpointSpec { Name = "topology-test", Kind = EndpointKind.Event };

        await planner.DeclareEndpointAsync(endpoint);
        await planner.DeclareDlqAsync(endpoint);

        await planner.DeleteEndpointAsync(endpoint);
    }

    public async Task DisposeAsync()
    {
        if (_transport is not null) await _transport.StopAsync();
        await _container.DisposeAsync();
    }
}

internal sealed class TestPublishCtx<T> : IPublishContext<T> where T : Message, IEvent
{
    public T Message { get; }
    public MessageId MessageId { get; }
    public CorrelationId CorrelationId { get; }
    public Headers Headers { get; private set; }
    public EndpointSpec Endpoint { get; }
    public EndpointSpec Destination { get; }
    public CancellationToken CancellationToken { get; }

    public TestPublishCtx(T message, Headers headers, EndpointSpec endpoint)
    {
        Message = message;
        Headers = headers;
        Endpoint = endpoint;
        Destination = endpoint;
        MessageId = MessageId.FromGuid(Guid.NewGuid());
        CorrelationId = CorrelationId.New();
    }

    public void SetHeader(string key, string value) { }
}
