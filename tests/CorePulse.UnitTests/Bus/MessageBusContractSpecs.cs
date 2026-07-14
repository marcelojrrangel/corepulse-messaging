using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse;
using CorePulse.Clients;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Consumers;
using CorePulse.Exceptions;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Bus;

public sealed record SampleEvent(string OrderId) : Message, IEvent;
public sealed record SampleCommand(string OrderId) : Message, ICommand;
public sealed record SampleReply(int Available) : Message, IReply;
public sealed record SampleRequest(string Sku) : Message, IRequest<SampleReply>;

/// <summary>
/// Verifica que IMessageBus expõe Publish/Send/CreateRequestClient e que as constraints
/// de tipo só permitem IEvent em Publish e ICommand em Send. Os testes de "não compila" são
/// garantidos pelo compilador via generic constraints; abaixo exercitamos a API compilar + runtime.
/// </summary>
internal sealed class FakeMessageBus : IMessageBus
{
    public SampleEvent? Published { get; private set; }
    public SampleCommand? Sent { get; private set; }

    public Task Publish<TEvent>(TEvent message, CancellationToken cancellationToken = default) where TEvent : Message, IEvent
    {
        Published = (SampleEvent)(Message)message;
        return Task.CompletedTask;
    }

    public Task Send<TCommand>(TCommand message, CancellationToken cancellationToken = default) where TCommand : Message, ICommand
    {
        Sent = (SampleCommand)(Message)message;
        return Task.CompletedTask;
    }

    public IRequestClient<TRequest, TReply> CreateRequestClient<TRequest, TReply>(RequestClientOptions? options = null, CancellationToken cancellationToken = default)
        where TRequest : Message, IRequest<TReply>
        where TReply : Message, IReply
        => (IRequestClient<TRequest, TReply>)(object)new FakeRequestClient<TRequest, TReply>(options ?? new RequestClientOptions());

    public IRequestClient<TRequest> CreateRequestClient<TRequest>(RequestClientOptions? options = null, CancellationToken cancellationToken = default)
        where TRequest : Message
        => throw new NotImplementedException("Cliente não-tipado em resposta não suportado por este Fake.");
}

internal sealed class FakeRequestClient<TRequest, TReply> : IRequestClient<TRequest, TReply>
    where TRequest : Message, IRequest<TReply>
    where TReply : Message, IReply
{
    private readonly RequestClientOptions _opts;
    public TRequest? LastRequest { get; private set; }

    public FakeRequestClient(RequestClientOptions opts) { _opts = opts; }

    async Task<TReply> IRequestClient<TRequest, TReply>.RequestAsync(TRequest message, CancellationToken cancellationToken)
    {
        LastRequest = message;
        if (_opts.Timeout < TimeSpan.FromSeconds(6))
        {
            await Task.Delay(_opts.Timeout + TimeSpan.FromSeconds(1), cancellationToken);
            throw new RequestTimeoutException(_opts.Timeout);
        }
        return (TReply)(object)new SampleReply(42);
    }

    async Task IRequestClient<TRequest>.RequestAsync(TRequest message, CancellationToken cancellationToken)
    {
        await ((IRequestClient<TRequest, TReply>)this).RequestAsync(message, cancellationToken);
    }
}

internal sealed class OrderConsumer : IConsumer<SampleEvent>
{
    public SampleEvent? LastHandled { get; private set; }
    public Task Consume(IConsumeContext<SampleEvent> context, CancellationToken cancellationToken)
    {
        LastHandled = context.Message;
        return Task.CompletedTask;
    }
}

public class MessageBusContractSpecs
{
    [Fact]
    public async Task Publish_accepts_event_and_returns_completed_task()
    {
        var bus = new FakeMessageBus();
        var evt = new SampleEvent("42");

        var task = bus.Publish(evt);

        await task;
        task.IsCompletedSuccessfully.Should().BeTrue();
        bus.Published.Should().Be(evt);
    }

    [Fact]
    public async Task Send_accepts_command_and_returns_completed_task()
    {
        var bus = new FakeMessageBus();
        var cmd = new SampleCommand("42");

        var task = bus.Send(cmd);

        await task;
        task.IsCompletedSuccessfully.Should().BeTrue();
        bus.Sent.Should().Be(cmd);
    }

    [Fact]
    public void CreateRequestClient_returns_typed_IRequestClient()
    {
        var bus = new FakeMessageBus();

        var client = bus.CreateRequestClient<SampleRequest, SampleReply>();

        client.Should().NotBeNull();
        client.Should().BeAssignableTo<IRequestClient<SampleRequest, SampleReply>>();
        client.Should().BeAssignableTo<IRequestClient<SampleRequest>>();
    }

[Fact]
    public async Task RequestClient_timeout_throws_RequestTimeoutException_inheriting_Transient()
    {
        var bus = new FakeMessageBus();
        var opts = new RequestClientOptions { Timeout = TimeSpan.FromSeconds(5) };
        var client = bus.CreateRequestClient<SampleRequest, SampleReply>(opts);

        var act = async () => await client.RequestAsync(new SampleRequest("SKU-1"), CancellationToken.None);

        (await act.Should().ThrowAsync<RequestTimeoutException>())
            .Which.Should().BeAssignableTo<TransientMessagingException>();
    }

    [Fact]
    public void Consumer_interface_exposes_only_Consume_method()
    {
        var iface = typeof(IConsumer<SampleEvent>);
        var methods = iface.GetMethods();
        methods.Length.Should().Be(1);
        methods[0].Name.Should().Be("Consume");
        var parms = methods[0].GetParameters();
        parms.Length.Should().Be(2);
        parms[0].ParameterType.Should().Be(typeof(IConsumeContext<SampleEvent>));
        parms[1].ParameterType.Should().Be(typeof(CancellationToken));
        typeof(IConsumer).IsAssignableFrom(typeof(IConsumer<SampleEvent>)).Should().BeTrue();
    }

    [Fact]
    public async Task Consumer_consume_invokes_method_with_context()
    {
        var consumer = new OrderConsumer();
        var evt = new SampleEvent("evt-1");
        var endpoint = new CorePulse.Transports.EndpointSpec { Name = "sample-event", Kind = CorePulse.Transports.EndpointKind.Event };
        var headers = evt.Headers;

        // use the FakeConsumeContext defined in Context\ContextsSpecs via reflection is not possible;
        // re-implement a minimal one here:
        var ctx = new MinimalConsumeContext(evt, endpoint);
        await consumer.Consume(ctx, CancellationToken.None);

        consumer.LastHandled.Should().Be(evt);
    }

    private sealed class MinimalConsumeContext : IConsumeContext<SampleEvent>
    {
        public MinimalConsumeContext(SampleEvent message, CorePulse.Transports.EndpointSpec endpoint)
        {
            Message = message;
            Endpoint = endpoint;
            MessageId = message.MessageId;
            CorrelationId = message.CorrelationId;
            Headers = message.Headers;
            ReceiveTimestamp = DateTimeOffset.UtcNow;
        }

        public SampleEvent Message { get; }
        public DateTimeOffset ReceiveTimestamp { get; }
        public int DeliveryAttempt => 1;
        public int RedeliveryCount => 0;
        public bool IsSettled { get; private set; }
        public void Acknowledge() => IsSettled = true;
        public void Negate(string reason) { }
        public void Fault(Exception exception) { }
        public CorePulse.Transports.EndpointSpec Endpoint { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers { get; private set; }
        public CancellationToken CancellationToken { get; }

        public void SetHeader(string key, string value)
        {
            var b = new HeadersBuilder();
            foreach (var kv in Headers)
                if (!string.Equals(kv.Key, key, System.StringComparison.Ordinal))
                    b.Add(kv.Key, kv.Value);
            Headers = b.Add(key, value).Build();
        }
    }
}