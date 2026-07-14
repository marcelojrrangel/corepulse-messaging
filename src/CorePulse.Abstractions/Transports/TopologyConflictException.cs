using System;

namespace CorePulse.Transports
{
    /// <summary>
    /// Lançada quando <see cref="ITopologyPlanner.DeclareEndpointAsync"/> detecta conflito
    /// de tipo/kind para um endpoint já declarado (ex.: declarar "orders" como Event depois de Command).
    /// </summary>
    public sealed class TopologyConflictException : Exception
    {
        /// <summary>Nome do endpoint em conflito.</summary>
        public string EndpointName { get; }

        public TopologyConflictException(string endpointName, string message)
            : base(message)
        {
            EndpointName = endpointName ?? throw new ArgumentNullException(nameof(endpointName));
        }

        public TopologyConflictException(string endpointName, string message, Exception innerException)
            : base(message, innerException)
        {
            EndpointName = endpointName ?? throw new ArgumentNullException(nameof(endpointName));
        }
    }
}