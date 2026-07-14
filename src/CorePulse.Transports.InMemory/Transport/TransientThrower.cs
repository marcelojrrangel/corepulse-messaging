using System;
using CorePulse.Exceptions;
using CorePulse.Transports;

namespace CorePulse.Transports.InMemory
{
    /// <summary>
    /// Injeta <see cref="TransientOperationException"/> nas primeiras <c>maxTimes</c> mensagens
    /// de um tipo específico. Reseta após esgotado.
    /// </summary>
    public sealed class TransientThrower : IFaultInjector
    {
        private readonly Type _messageType;
        private readonly string? _endpointName;
        public int RemainingFaults { get; private set; }

        public TransientThrower(Type messageType, int maxTimes, string? endpointName = null)
        {
            _messageType = messageType ?? throw new ArgumentNullException(nameof(messageType));
            RemainingFaults = maxTimes;
            _endpointName = endpointName;
        }

        public bool ShouldFault(EndpointSpec endpoint, Type messageType)
        {
            if (RemainingFaults <= 0) return false;
            if (messageType != _messageType) return false;
            if (_endpointName is not null && !string.Equals(endpoint.Name, _endpointName, StringComparison.Ordinal)) return false;
            return true;
        }

        public Exception? GetException(EndpointSpec endpoint, Type messageType)
        {
            if (!ShouldFault(endpoint, messageType)) return null;
            RemainingFaults--;
            return new TransientOperationException($"Transient fault injected by TransientThrower for {messageType.Name} on {endpoint.Name}");
        }
    }
}