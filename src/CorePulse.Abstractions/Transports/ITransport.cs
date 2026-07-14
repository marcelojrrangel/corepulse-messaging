using System.Threading;
using System.Threading.Tasks;

namespace CorePulse.Transports
{
    /// <summary>
    /// SPI: raiz de todo provedor de transporte CorePulse (RabbitMQ, InMemory, Kafka, ASB).
    /// Implementado pela camada "Adapter" de cada transporte — registrado em DI pelo builder.
    /// </summary>
    public interface ITransport
    {
        /// <summary>Identificador canônico do transporte (ex.: "rabbitmq", "in-memory").</summary>
        string Name { get; }

        /// <summary>Capacidades declaradas.</summary>
        ITransportCapabilities Capabilities { get; }

        /// <summary>Inicializa o transporte (ex.: abrir conexões/pools).</summary>
        Task StartAsync(CancellationToken cancellationToken = default);

        /// <summary>Encerra o transporte graciosamente.</summary>
        Task StopAsync(CancellationToken cancellationToken = default);

        /// <summary>Cria um produtor para publicar eventos/commands.</summary>
        Task<IProducer> CreateProducerAsync(CancellationToken cancellationToken = default);

        /// <summary>Cria um canal de consume para o endpoint fornecido.</summary>
        Task<IConsumerChannel> CreateConsumerAsync(EndpointSpec endpoint, CancellationToken cancellationToken = default);

        /// <summary>Cria o planejador de topologia deste transporte.</summary>
        Task<ITopologyPlanner> CreateTopologyPlannerAsync(CancellationToken cancellationToken = default);
    }
}