using CorePulse.Transports.AzureServiceBus;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Transports.AzureServiceBus;

public class AzureSbUnitSpecs
{
    [Fact]
    public void NamingConvention_gera_nomes_corretos()
    {
        var naming = new NamingConvention("test");
        naming.TopicName("order-created").Should().Be("test.order-created");
        naming.QueueName("order-command").Should().Be("test.order-command");
        naming.SubscriptionName("order-created", "main").Should().Be("test.order-created.main");
    }

    [Fact]
    public void AzureSbOptions_valores_padrao()
    {
        var options = new AzureSbOptions();
        options.ConnectionString.Should().Contain("UseDevelopmentEmulator=true");
        options.MaxConcurrentCalls.Should().Be(10);
        options.SubscriptionSuffix.Should().Be("default");
    }
}
