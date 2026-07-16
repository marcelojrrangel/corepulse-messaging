using BenchmarkDotNet.Attributes;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Core.Serialization;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;
using CorePulse.Transports.InMemory;

namespace CorePulse.Benchmarks;

[SimpleJob(iterationCount: 5, warmupCount: 2)]
[MemoryDiagnoser]
public class TransportBenchmarks
{
    private ITransport _transport = null!;
    private IProducer _producer = null!;
    private EndpointSpec _endpoint = null!;

    [GlobalSetup]
    public void Setup()
    {
        var serializer = new SystemTextJsonSerializer();
        _transport = new InMemoryTransport(serializer);
        _transport.StartAsync().GetAwaiter().GetResult();
        _producer = _transport.CreateProducerAsync().GetAwaiter().GetResult();
        _endpoint = new EndpointSpec { Name = "benchmark", Kind = EndpointKind.Event, Persistent = true };
        var consumer = _transport.CreateConsumerAsync(_endpoint).GetAwaiter().GetResult();
        consumer.StartAsync().GetAwaiter().GetResult();
    }

    [Benchmark]
    public async Task PublishInMemory()
    {
        var msg = new BenchEvent("data-" + Guid.NewGuid());
        var headers = new HeadersBuilder()
            .WithMessageId(MessageId.NewGuid())
            .WithCorrelationId(CorrelationId.New())
            .Build();
        var ctx = new BenchPublishCtx<BenchEvent>(msg, headers, _endpoint);
        await _producer.PublishAsync(ctx, CancellationToken.None);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _transport.StopAsync().GetAwaiter().GetResult();
    }
}

public sealed record BenchEvent(string Data) : Message, IEvent;

internal sealed class BenchPublishCtx<T> : IPublishContext<T> where T : Message, IEvent
{
    public T Message { get; }
    public MessageId MessageId { get; }
    public CorrelationId CorrelationId { get; }
    public Headers Headers { get; private set; }
    public EndpointSpec Endpoint { get; }
    public EndpointSpec Destination { get; }
    public CancellationToken CancellationToken { get; }

    public BenchPublishCtx(T message, Headers headers, EndpointSpec endpoint)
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
