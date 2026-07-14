using System.Threading;
using CorePulse.Primitives;

namespace CorePulse.Transports
{
    /// <summary>
    /// Especifica um endpoint de mensageria (destinação topológica de fila/exchange/topic).
    /// </summary>
    public sealed record EndpointSpec
    {
        /// <summary>Nome canônico (ex.: "order-created", "create-order").</summary>
        public required string Name { get; init; }

        /// <summary>Semântica do endpoint — usada na topologia e roteamento por convenção.</summary>
        public EndpointKind Kind { get; init; } = EndpointKind.Event;

        /// <summary>Se verdadeiro, topologia é persistente (sobrevive a restart do broker).</summary>
        public bool Persistent { get; init; } = true;

        /// <summary>Se verdadeiro, mensagens são efêmeras (ex.: filas temporárias para reply).</summary>
        public bool Temporary { get; init; }
    }

    /// <summary>Semântica de um <see cref="EndpointSpec"/>.</summary>
    public enum EndpointKind
    {
        /// <summary>Evento pub/sub (broadcast a múltiplos consumidores).</summary>
        Event = 0,

        /// <summary>Comando (um destinatário).</summary>
        Command = 1,

        /// <summary>Solicitação request/reply.</summary>
        Request = 2,

        /// <summary>Resposta de request/reply.</summary>
        Reply = 3,

        /// <summary>Fila de mensagens mortas (poison/DLQ).</summary>
        DeadLetter = 4
    }
}