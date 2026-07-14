using System.Threading;
using System.Threading.Tasks;
using CorePulse.Clients;
using CorePulse.Contracts;

namespace CorePulse
{
    /// <summary>
    /// Fachada principal de mensageria CorePulse — abstração agnóstica a transporte.
    ///
    /// Exemplos de uso:
    /// <code>
    /// await bus.Publish(new OrderCreated("42"), ct);
    /// await bus.Send(new CreateOrder("42"), ct);
    /// var client = bus.CreateRequestClient&lt;CheckInventory, InventoryReply&gt;();
    /// var reply = await client.RequestAsync(new CheckInventory("SKU-1"), ct);
    /// </code>
    /// </summary>
    public interface IMessageBus
    {
        /// <summary>Publica um evento (pub/sub) a múltiplos consumidores.</summary>
        /// <typeparam name="TEvent">Tipo da mensagem — deve herdar de <see cref="Message"/> e implementar <see cref="IEvent"/>.</typeparam>
        Task Publish<TEvent>(TEvent message, CancellationToken cancellationToken = default) where TEvent : Message, IEvent;

        /// <summary>Envia um comando (ponto-a-ponto) a um destinatário único.</summary>
        /// <typeparam name="TCommand">Tipo da mensagem — deve herdar de <see cref="Message"/> e implementar <see cref="ICommand"/>.</typeparam>
        Task Send<TCommand>(TCommand message, CancellationToken cancellationToken = default) where TCommand : Message, ICommand;

        /// <summary>Cria um cliente request/reply tipado para <typeparamref name="TRequest"/> + <typeparamref name="TReply"/>.</summary>
        IRequestClient<TRequest, TReply> CreateRequestClient<TRequest, TReply>(
            RequestClientOptions? options = null,
            CancellationToken cancellationToken = default)
            where TRequest : Message, IRequest<TReply>
            where TReply : Message, IReply;

        /// <summary>
        /// Cria um cliente request/reply não-tipado em resposta (usar quando a tipagem da resposta
        /// só pode ser resolvida no ponto de consume). A resposta será decodificada pelo transport provider.
        /// </summary>
        IRequestClient<TRequest> CreateRequestClient<TRequest>(
            RequestClientOptions? options = null,
            CancellationToken cancellationToken = default)
            where TRequest : Message;
    }
}