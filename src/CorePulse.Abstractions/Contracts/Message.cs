using System;
using CorePulse.Primitives;

namespace CorePulse.Contracts
{
    /// <summary>
    /// Envelope base de qualquer mensagem CorePulse. Fornece identidade, correlação,
    /// cabeçalhos imutáveis, timestamp de criação e identificador opcional de origem.
    /// Herdeiros por convenção são <c>record</c> C# 9+ (imutabilidade + structural equality),
    /// implementando <see cref="ICommand"/>/<see cref="IEvent"/>/<see cref="IRequest{TReply}"/>/<see cref="IReply"/>.
    /// </summary>
    public abstract record Message
    {
        /// <summary>Identidade única da mensagem — gerada automaticamente quando não fornecida.</summary>
        public MessageId MessageId { get; init; } = MessageId.NewGuid();

        /// <summary>Correlação distribuída entre operações relacionadas — gerada automaticamente quando ausente.</summary>
        public CorrelationId CorrelationId { get; init; } = CorrelationId.New();

        /// <summary>Cabeçalhos imutáveis e case-sensitive. Nunca nulo — <see cref="Headers.Empty"/> por default.</summary>
        public Headers Headers { get; init; } = Headers.Empty;

        /// <summary>Instante de criação da mensagem (UTC).</summary>
        public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

        /// <summary>
        /// Identificador livre da fonte da mensagem (ex.: endpoint que originou).
        /// Opcional — null quando não explicitamente setado.
        /// </summary>
        public string? SourceId { get; init; }

        /// <summary>Factory idiomático para gerar <see cref="MessageId"/> associado a um tipo concreto.</summary>
        public static MessageId NewId<T>() where T : Message => MessageId.NewGuid();
    }
}