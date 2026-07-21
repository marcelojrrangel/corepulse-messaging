using System.Threading;
using System.Threading.Tasks;
using CorePulse.Primitives;
using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Transports
{
    /// <summary>
    /// SPI (Service Provider Interface): Produtor concreto para um transporte CorePulse.
    /// Implementadores pertencem ao pacote do transporte (RabbitMQ, InMemory, ...).
    /// </summary>
    public interface IProducer
    {
        /// <summary>Publica um evento (<see cref="IEvent"/>) no broker.</summary>
        Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken cancellationToken) where TEvent : Message, Contracts.IEvent;

        /// <summary>Envia um comando (<see cref="ICommand"/>) no broker.</summary>
        Task<DeliveryReceipt> SendAsync<TCommand>(ISendContext<TCommand> context, CancellationToken cancellationToken) where TCommand : Message, Contracts.ICommand;

        /// <summary>
        /// Publica mensagem já serializada — AOT-friendly, sem genéricos.
        /// Usado pelo OutboxDispatcher para re-publicação de mensagens dead.
        /// Implementação default invoca <see cref="PublishAsync{TEvent}"/> via reflection;
        /// transports AOT-friendly devem sobrescrever.
        /// </summary>
        Task<DeliveryReceipt> PublishRawAsync(Type messageType, byte[] payload, Headers headers, EndpointSpec destination, CancellationToken cancellationToken);
    }
}