using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Contracts;

namespace CorePulse.Clients
{
    /// <summary>
    /// Cliente request/response tipado para <typeparamref name="TRequest"/>.
    /// <typeparamref name="TRequest"/> deve herdar de <see cref="Message"/> e implementar
    /// <see cref="IRequest{TReply}"/>.
    /// </summary>
    /// <typeparam name="TRequest">Tipo da mensagem de solicitação.</typeparam>
    public interface IRequestClient<TRequest> where TRequest : Message
    {
        /// <summary>
        /// Envia a solicitação e aguarda a resposta tipada.
        /// Lança <see cref="Exceptions.RequestTimeoutException"/> se exceder o timeout configurado.
        /// </summary>
        Task RequestAsync(TRequest message, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Cliente request/response tipado com resposta fortemente tipada.
    /// </summary>
    /// <typeparam name="TRequest">Tipo de solicitação (Message + IRequest&lt;TReply&gt;).</typeparam>
    /// <typeparam name="TReply">Tipo de resposta (Message + IReply).</typeparam>
    public interface IRequestClient<TRequest, TReply> : IRequestClient<TRequest>
        where TRequest : Message, IRequest<TReply>
        where TReply : Message, IReply
    {
        /// <summary>Envia a solicitação e aguarda a resposta tipada <typeparamref name="TReply"/>.</summary>
        new Task<TReply> RequestAsync(TRequest message, CancellationToken cancellationToken = default);
    }

    /// <summary>Opções para <see cref="IRequestClient{TRequest}"/>.</summary>
    public sealed record RequestClientOptions
    {
        /// <summary>Tempo máximo de espera pela resposta (default = 30s).</summary>
        public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Se verdadeiro, cria uma fila/temporária exclusiva para a resposta.
        /// Caso contrário, usa canal compartilhado com correlação por CorrelationId.
        /// </summary>
        public bool ExclusiveReplyQueue { get; init; }

        /// <summary>Tamanho do cache de respostas em memória (para replies duplicados).</summary>
        public int ResponseCacheSize { get; init; } = 128;
    }
}