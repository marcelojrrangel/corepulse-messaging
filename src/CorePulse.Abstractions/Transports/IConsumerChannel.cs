using System.Threading;
using System.Threading.Tasks;
using CorePulse.Events;

namespace CorePulse.Transports
{
    /// <summary>
    /// SPI: Canal de consume attachado a um endpoint.
    /// Implementadores devem disparar <see cref="OnMessage"/> e esperar Acknowledge/Negate
    /// explícitos — drain timeout (default 30s)_age Nack(requeue=true) automaticamente.
    /// </summary>
    public interface IConsumerChannel : System.IAsyncDisposable
    {
        /// <summary>Endpoint ao qual o canal está vinculado.</summary>
        EndpointSpec Endpoint { get; }

        /// <summary>Evento de entrega — handler deve chamar AcknowledgeAsync/NackAsync.</summary>
        AsyncEvent<DeliveredMessage> OnMessage { get; }

        /// <summary>Confirma o processamento (ack) para uma etiqueta de entrega.</summary>
        Task AcknowledgeAsync(DeliveryTag tag, CancellationToken cancellationToken = default);

        /// <summary>Nega a entrega com motivo — <paramref name="requeue"/> volta à fila (at-least-once).</summary>
        Task NackAsync(DeliveryTag tag, bool requeue, string? reason = null, CancellationToken cancellationToken = default);

        /// <summary>Inicia o canal de consume.</summary>
        Task StartAsync(CancellationToken cancellationToken = default);

        /// <summary>Para o canal de consume graciosamente.</summary>
        Task StopAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Entrega uma mensagem do backlog ao handler (chama OnMessage) se houver.
        /// Para transports baseados em polling (InMemory). Para transports event-driven
        /// (RabbitMQ) esta é uma operação vazia — mensagens chegam via OnMessage assíncrono.
        /// </summary>
        Task DeliverOnceAsync(CancellationToken cancellationToken = default);
    }
}