using System;
using System.Collections.Generic;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Bus
{
    internal sealed class SendContext<T> : ISendContext<T>
        where T : Message
    {
        private readonly Dictionary<string, string> _extraHeaders = new();
        private Headers _headers;

        public T Message { get; }
        public EndpointSpec? ReplyTo { get; set; }
        public EndpointSpec Destination { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers => _headers;
        public EndpointSpec Endpoint { get; }
        public CancellationToken CancellationToken { get; }

        public SendContext(T message, MessageId messageId, CorrelationId correlationId, Headers headers, EndpointSpec endpoint, EndpointSpec destination)
        {
            Message = message;
            MessageId = messageId;
            CorrelationId = correlationId;
            _headers = headers;
            Endpoint = endpoint;
            Destination = destination;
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
