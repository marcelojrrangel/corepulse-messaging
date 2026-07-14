using System.Threading;
using System.Threading.Tasks;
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
    }
}