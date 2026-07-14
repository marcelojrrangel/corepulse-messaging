using System.Collections.Generic;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Transports
{
    /// <summary>
    /// Argumentos de entrega proveniente do transporte (broker).
    /// Disparado por <see cref="IConsumerChannel.OnMessage"/> para filtros/consumidores.
    /// </summary>
    public sealed class DeliveredMessage
    {
        /// <summary>Corpo binário da mensagem (payload serializado).</summary>
        public IReadOnlyList<byte> Body { get; }

        /// <summary>Cabeçalhos associados (W3C traceparent, CorePulse message-id, etc.).</summary>
        public Headers Headers { get; }

        /// <summary>Etiqueta de entrega atribuída pelo broker.</summary>
        public DeliveryTag Tag { get; }

        /// <summary>Endpoint de onde a mensagem foi entregue.</summary>
        public EndpointSpec Endpoint { get; }

        /// <summary>Quantidade de tentativas de entrega (incluindo a atual).</summary>
        public int RedeliveryCount { get; }

        /// <summary>Instante em que a mensagem foi recebida (UTC).</summary>
        public System.DateTimeOffset ReceivedAt { get; }

        public DeliveredMessage(
            IReadOnlyList<byte> body,
            Headers headers,
            DeliveryTag tag,
            EndpointSpec endpoint,
            int redeliveryCount = 0,
            System.DateTimeOffset? receivedAt = null)
        {
            Body = body ?? System.Array.Empty<byte>();
            Headers = headers ?? Headers.Empty;
            Tag = tag;
            Endpoint = endpoint;
            RedeliveryCount = redeliveryCount;
            ReceivedAt = receivedAt ?? System.DateTimeOffset.UtcNow;
        }
    }
}