using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public interface ICorePulseConfig
    {
        IServiceCollection Services { get; }
        TransportType TransportType { get; set; }
        bool IsOutboxEnabled { get; set; }
        bool IsInboxEnabled { get; set; }
    }

    public enum TransportType
    {
        None,
        InMemory,
        RabbitMQ,
        Kafka,
        AzureServiceBus,
    }
}
