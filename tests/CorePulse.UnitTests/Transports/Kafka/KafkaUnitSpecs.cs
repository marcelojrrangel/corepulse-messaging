using CorePulse.Transports;
using CorePulse.Transports.Kafka;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace CorePulse.UnitTests.Transports.Kafka;

public class KafkaUnitSpecs
{
    [Fact]
    public void NamingConvention_gera_nomes_corretos()
    {
        var naming = new NamingConvention("test");
        naming.TopicName("order-created").Should().Be("test.order-created");
        naming.DlqTopicName("order-created").Should().Be("test.order-created.dead");
        naming.ConsumerGroup("order-created").Should().Be("test.order-created.default");
    }

    [Fact]
    public void NamingConvention_com_prefixo_padrao()
    {
        var naming = new NamingConvention();
        naming.TopicName("order-created").Should().Be("cp.order-created");
        naming.DlqTopicName("order-created").Should().Be("cp.order-created.dead");
    }

    [Fact]
    public void KafkaOptions_valores_padrao()
    {
        var options = new KafkaOptions();
        options.BootstrapServers.Should().Be("localhost:9092");
        options.ConsumerGroupId.Should().Be("corepulse-consumer");
        options.EnableIdempotence.Should().BeTrue();
        options.Acks.Should().Be(-1);
        options.MessageTimeoutMs.Should().Be(5000);
        options.EnableAutoCommit.Should().BeFalse();
    }

    [Fact]
    public void KafkaTransport_capabilities()
    {
        var serializer = Substitute.For<CorePulse.Serialization.ISerializer>();
        var transport = new KafkaTransport(
            new KafkaConnectionManager(new KafkaOptions(), NullLogger<KafkaConnectionManager>.Instance),
            serializer, new NamingConvention(), new KafkaOptions(),
            NullLogger<KafkaTransport>.Instance, NullLoggerFactory.Instance);

        transport.Name.Should().Be("kafka");
        transport.Capabilities.SupportsPublisherConfirms.Should().BeTrue();
        transport.Capabilities.SupportsPubSub.Should().BeTrue();
        transport.Capabilities.MaxMessageSizeBytes.Should().Be(1_048_576);
    }

    [Fact]
    public void ConnectionManager_cria_configs()
    {
        var options = new KafkaOptions { BootstrapServers = "kafka:9092" };
        var manager = new KafkaConnectionManager(options, NullLogger<KafkaConnectionManager>.Instance);

        var producerConfig = manager.CreateProducerConfig();
        producerConfig.BootstrapServers.Should().Be("kafka:9092");
        producerConfig.EnableIdempotence.Should().BeTrue();

        var consumerConfig = manager.CreateConsumerConfig("test-group");
        consumerConfig.BootstrapServers.Should().Be("kafka:9092");
        consumerConfig.GroupId.Should().Be("test-group");
    }
}
