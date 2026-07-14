using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Consumers
{
    /// <summary>
    /// Implementado por classes que consomem mensagens do tipo <typeparamref name="T"/>.
    ///
    /// Exemplo:
    /// <code>
    /// public sealed class OrderConsumer : IConsumer&lt;OrderCreated&gt;
    /// {
    ///     public Task Consume(IConsumeContext&lt;OrderCreated&gt; ctx, CancellationToken ct) { ... }
    /// }
    /// </code>
    /// </summary>
    /// <typeparam name="T">Tipo da mensagem (deve herdar de <see cref="Message"/>).</typeparam>
    public interface IConsumer<T> : IConsumer where T : Message
    {
        /// <summary>Processa a mensagem recebida. Retorne <see cref="Task.CompletedTask"/> em caso sincrono.</summary>
        /// <param name="context">Contexto de consume com Message/Headers/MessageId/Acknowledge.</param>
        /// <param name="cancellationToken">Token de cancelamento cooperativo.</param>
        Task Consume(IConsumeContext<T> context, CancellationToken cancellationToken);
    }
}