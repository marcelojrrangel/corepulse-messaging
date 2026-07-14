using System;
using System.Collections.Generic;

namespace CorePulse.Primitives
{
    /// <summary>
    /// Construtor fluente e mutável de <see cref="Headers"/>. Após <see cref="Build"/> fica fechado ( Snapshot imutável).
    /// Chaves duplicadas lançam <see cref="ArgumentException"/>.
    /// </summary>
    public sealed class HeadersBuilder
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _frozen;

        public HeadersBuilder Add(string key, string value)
        {
            EnsureNotFrozen();
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (value is null) throw new ArgumentNullException(nameof(value));
            if (_values.ContainsKey(key))
            {
                throw new ArgumentException($"Header duplicado: '{key}' já existe (case-sensitive).", nameof(key));
            }
            _values.Add(key, value);
            return this;
        }

        public HeadersBuilder WithTraceparent(string traceparent)
            => Add(HeaderNames.Traceparent, traceparent);

        public HeadersBuilder WithMessageId(MessageId id)
            => Add(HeaderNames.MessageId, id.ToString());

        public HeadersBuilder WithCorrelationId(CorrelationId correlationId)
            => Add(HeaderNames.CorrelationId, correlationId.ToString());

        public HeadersBuilder WithTenant(string tenant)
            => Add(HeaderNames.Tenant, tenant);

        public HeadersBuilder WithPartitionKey(string partitionKey)
            => Add(HeaderNames.PartitionKey, partitionKey);

        public Headers Build()
        {
            _frozen = true;
            return new Headers(_values);
        }

        private void EnsureNotFrozen()
        {
            if (_frozen) throw new InvalidOperationException("HeadersBuilder já foi congelado por Build().");
        }
    }
}