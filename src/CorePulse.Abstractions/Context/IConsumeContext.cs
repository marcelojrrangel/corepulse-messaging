using System;
using System.Threading;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Context
{
    /// <summary>
    /// Contexto de consumo (handler). Headers são imutáveis — CF conservados do transporte.
    /// </summary>
    /// <typeparam name="T">Tipo da mensagem consumida.</typeparam>
    public interface IConsumeContext<out T> : IContextBase where T : Message
    {
        /// <summary>Mensagem recebida.</summary>
        T Message { get; }

        /// <summary>Instante em que a mensagem foi recebida (UTC).</summary>
        DateTimeOffset ReceiveTimestamp { get; }

        /// <summary>Quantidade de tentativas de entrega até agora (incluindo a atual).</summary>
        int DeliveryAttempt { get; }

        /// <summary>Quantidade de redeliveries já ocorridas (0 = primeira entrega).</summary>
        int RedeliveryCount { get; }

        /// <summary>Indica se a mensagem já foi processada com sucesso (settled).</summary>
        bool IsSettled { get; }

        /// <summary>Marca a consume como settled com sucesso (ack).</summary>
        void Acknowledge();

        /// <summary>Nega a consume e devolve ao broker (nack) com motivo.</summary>
        void Negate(string reason);

        /// <summary>Notifica falha para routing de DLQ (DLQ filter decide destino).</summary>
        void Fault(Exception exception);

        /// <summary>Adiciona ou sobrescreve um cabeçalho neste contexto (uso interno de filtros como Retry/DLQ).</summary>
        void SetHeader(string key, string value);
    }
}