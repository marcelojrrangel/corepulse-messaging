using System;
using System.Threading;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Consumers
{
    public sealed class ConsumeContext<T> : IConsumeContext<T>
        where T : Message
    {
        private bool _settled;

        public T Message { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers { get; }
        public EndpointSpec Endpoint { get; }
        public DateTimeOffset ReceiveTimestamp { get; }
        public int DeliveryAttempt { get; }
        public int RedeliveryCount { get; }
        public bool IsSettled => _settled;
        public CancellationToken CancellationToken { get; }

        public ConsumeContext(
            T message,
            MessageId messageId,
            CorrelationId correlationId,
            Headers headers,
            EndpointSpec endpoint,
            DateTimeOffset receiveTimestamp,
            int deliveryAttempt = 1,
            int redeliveryCount = 0,
            CancellationToken cancellationToken = default)
        {
            Message = message ?? throw new ArgumentNullException(nameof(message));
            MessageId = messageId;
            CorrelationId = correlationId;
            Headers = headers ?? Headers.Empty;
            Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            ReceiveTimestamp = receiveTimestamp;
            DeliveryAttempt = deliveryAttempt;
            RedeliveryCount = redeliveryCount;
            CancellationToken = cancellationToken;
        }

        public void Acknowledge()
        {
            _settled = true;
        }

        public void Negate(string reason)
        {
            _settled = false;
        }

        public void Fault(Exception exception)
        {
            _settled = false;
        }

        public void SetHeader(string key, string value)
        {
        }
    }
}
