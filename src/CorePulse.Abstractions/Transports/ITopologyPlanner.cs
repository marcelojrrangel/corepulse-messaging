using System.Threading;
using System.Threading.Tasks;

namespace CorePulse.Transports
{
    /// <summary>SPI: Planejador de topologia (declara queues/exchanges/topics no broker).</summary>
    public interface ITopologyPlanner
    {
        /// <summary>
        /// Declara um endpoint de forma idempotente. Se já existir com a mesma semântica,
        /// não deve lançar; se houver conflito de tipo, lança <see cref="TopologyConflictException"/>.
        /// </summary>
        Task DeclareEndpointAsync(EndpointSpec spec, CancellationToken cancellationToken = default);

        /// <summary>Declara a fila de DLQ associada ao endpoint (idempotente).</summary>
        Task DeclareDlqAsync(EndpointSpec spec, CancellationToken cancellationToken = default);

        /// <summary>Remove o endpoint (e sua DLQ, opcional) do broker.</summary>
        Task DeleteEndpointAsync(EndpointSpec spec, bool includeDlq = true, CancellationToken cancellationToken = default);
    }
}