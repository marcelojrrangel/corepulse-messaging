using System;
using System.Linq;
using CorePulse;
using CorePulse.Consumers;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Inbox;
using CorePulse.Outbox;
using CorePulse.Transports;
using CorePulse.Transports.RabbitMQ;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CorePulse.UnitTests.Builder;

public sealed class CorePulseBuilderSpecs
{
    [Fact]
    public void AddCorePulse_WithoutTransport_ThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();

        var act = () => services.AddCorePulse(_ => { });

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*No transport configured*");
    }

    [Fact]
    public void AddCorePulse_WithNullConfigure_ThrowsArgumentNullException()
    {
        var services = new ServiceCollection();

        var act = () => services.AddCorePulse(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AddCorePulse_WithInMemoryTransport_RegistersTransport()
    {
        var services = new ServiceCollection();

        services.AddCorePulse(cfg => cfg.UseInMemoryTransport());

        var provider = services.BuildServiceProvider();
        var transport = provider.GetRequiredService<ITransport>();
        transport.Name.Should().Be("in-memory");
    }

    [Fact]
    public void AddCorePulse_WithRabbitMqTransport_RegistersTransport()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        RabbitMqOptions? captured = null;

        services.AddCorePulse(cfg => cfg.UseRabbitMqTransport(o =>
        {
            o.Connections[0].Host = "test-host";
            captured = o;
        }));

        var provider = services.BuildServiceProvider();
        var transport = provider.GetRequiredService<ITransport>();
        transport.Name.Should().Be("rabbitmq");
        captured.Should().NotBeNull();
        captured!.Connections[0].Host.Should().Be("test-host");
    }

    [Fact]
    public void AddConsumer_RegistersConsumerInDi()
    {
        var services = new ServiceCollection();

        services.AddCorePulse(cfg => cfg
            .UseInMemoryTransport()
            .AddConsumer<TestConsumer, TestMessage>("test-endpoint"));

        var provider = services.BuildServiceProvider();
        var consumer = provider.GetRequiredService<IConsumer<TestMessage>>();
        consumer.Should().BeOfType<TestConsumer>();
    }

    [Fact]
    public void AddCorePulse_WithOutboxEnabled_RegistersHostedServices()
    {
        var services = new ServiceCollection();

        services.AddCorePulse(cfg => cfg
            .UseInMemoryTransport()
            .AddEfCoreOutbox(o => o.ConnectionString = "Host=localhost;Database=test"));

        var hostedServices = services
            .Where(s => s.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService))
            .ToList();

        hostedServices.Should().Contain(s => s.ImplementationType == typeof(OutboxDispatcherService));
        hostedServices.Should().Contain(s => s.ImplementationType == typeof(OutboxRetentionService));
    }

    [Fact]
    public void AddEfCoreOutbox_RegistersStorage()
    {
        var services = new ServiceCollection();

        services.AddCorePulse(cfg => cfg
            .UseInMemoryTransport()
            .AddEfCoreOutbox(o => o.ConnectionString = "Host=localhost;Database=test"));

        var provider = services.BuildServiceProvider();
        var storage = provider.GetRequiredService<IOutboxStorage>();
        storage.Should().NotBeNull();
        var config = provider.GetRequiredService<CorePulseConfig>();
        config.IsOutboxEnabled.Should().BeTrue();
    }

    [Fact]
    public void AddEfCoreOutbox_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();

        var act = () => services.AddCorePulse(cfg => cfg
            .UseInMemoryTransport()
            .AddEfCoreOutbox());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ConnectionString*");
    }

    [Fact]
    public void AddEfCoreInbox_RegistersStorage()
    {
        var services = new ServiceCollection();

        services.AddCorePulse(cfg => cfg
            .UseInMemoryTransport()
            .AddEfCoreInbox(o => o.ConnectionString = "Host=localhost;Database=test"));

        var provider = services.BuildServiceProvider();
        var storage = provider.GetRequiredService<IInboxStorage>();
        storage.Should().NotBeNull();
        var config = provider.GetRequiredService<CorePulseConfig>();
        config.IsInboxEnabled.Should().BeTrue();
    }

    [Fact]
    public void AddEfCoreInbox_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();

        var act = () => services.AddCorePulse(cfg => cfg
            .UseInMemoryTransport()
            .AddEfCoreInbox());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ConnectionString*");
    }

    private sealed record TestMessage(string Value) : Message, IEvent;
    private sealed class TestConsumer : IConsumer<TestMessage>
    {
        public Task Consume(IConsumeContext<TestMessage> context, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }
}
