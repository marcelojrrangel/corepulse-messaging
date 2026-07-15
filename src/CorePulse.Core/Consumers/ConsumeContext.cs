using System;
using System.Collections.Generic;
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
        private readonly Dictionary<string, string> _extraHeaders = new();
        private bool _settled;
        private Headers _headers;

        public T Message { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers => _headers;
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
            _headers = headers ?? Headers.Empty;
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
            _extraHeaders[key] = value;
            if (_extraHeaders.Count > 0)
            {
                var all = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var k in _headers.Keys) all[k] = _headers.GetOrNull(k)!;
                foreach (var (k, v) in _extraHeaders) all[k] = v;
                _headers = Headers.FromDictionary(all);
            }
        }
    }
}
