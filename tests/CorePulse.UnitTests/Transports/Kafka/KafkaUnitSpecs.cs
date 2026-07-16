using CorePulse.Transports.Kafka;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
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
    }

    [Fact]
    public void KafkaOptions_valores_padrao()
    {
        var options = new KafkaOptions();
        options.BootstrapServers.Should().Be("localhost:9092");
        options.ConsumerGroupId.Should().Be("corepulse-consumer");
        options.EnableIdempotence.Should().BeTrue();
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
