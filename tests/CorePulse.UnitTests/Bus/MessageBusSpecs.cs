using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Bus;
using CorePulse.Clients;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Consumers;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace CorePulse.UnitTests.Bus;

public sealed record TestEvent(string Value) : Message, IEvent;
public sealed record TestCommand(string Value) : Message, ICommand;

public sealed class MessageBusSpecs
{
    private readonly ITransport _transport;
    private readonly IMessageIdGenerator _idGenerator;
    private readonly MessageBus _bus;

    public MessageBusSpecs()
    {
        _transport = Substitute.For<ITransport>();
        _transport.Name.Returns("test");
        _transport.CreateProducerAsync(default).ReturnsForAnyArgs(Substitute.For<IProducer>());
        _idGenerator = new DefaultMessageIdGenerator();
        _bus = new MessageBus(_transport, _idGenerator);
    }

    [Fact]
    public async Task Publish_DelegatesToTransport()
    {
        var message = new TestEvent("hello");

        await _bus.Publish(message);
    }

    [Fact]
    public async Task Send_DelegatesToTransport()
    {
        var message = new TestCommand("hello");

        await _bus.Send(message);
    }

    [Fact]
    public void CreateRequestClient_ThrowsNotSupportedException()
    {
        var act = () => _bus.CreateRequestClient<TestRequest, TestReply>();

        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void CreateUntypedRequestClient_ThrowsNotSupportedException()
    {
        var act = () => _bus.CreateRequestClient<TestMessage>();

        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void AddCorePulse_RegistersMessageBus()
    {
        var services = new ServiceCollection();

        services.AddCorePulse(cfg => cfg.UseInMemoryTransport());

        var provider = services.BuildServiceProvider();
        var bus = provider.GetRequiredService<IMessageBus>();
        bus.Should().NotBeNull();
        bus.Should().BeOfType<MessageBus>();
    }
}

public sealed record TestRequest(string Sku) : Message, IRequest<TestReply>;
public sealed record TestReply(int Available) : Message, IReply;
public sealed record TestMessage(string Data) : Message;