using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using CorePulse.Contracts;

namespace CorePulse.Consumers
{
    public sealed class ConsumerRegistry
    {
        private readonly ConcurrentDictionary<string, ConsumerRegistration> _registrations = new ConcurrentDictionary<string, ConsumerRegistration>(StringComparer.OrdinalIgnoreCase);

        internal ConsumerRegistry() { }

        internal ConsumerRegistry(IEnumerable<(string Endpoint, Type MessageType, Type ConsumerType)> registrations)
        {
            foreach (var (endpoint, messageType, consumerType) in registrations)
                _registrations[endpoint] = new ConsumerRegistration(messageType, consumerType);
        }

        public bool TryGet(string endpoint, out ConsumerRegistration? registration)
            => _registrations.TryGetValue(endpoint, out registration);

        public IEnumerable<KeyValuePair<string, ConsumerRegistration>> GetAll()
            => _registrations;
    }

    public sealed record ConsumerRegistration(Type MessageType, Type ConsumerType);
}
