using System.Threading;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Context
{
    /// <summary>
    /// Base comum a todos os contextos de operação CorePulse.
    /// Filters genéricos podem depender apenas deste contrato.
    /// </summary>
    public interface IContextBase
    {
        /// <summary>Identidade da mensagem operada.</summary>
        MessageId MessageId { get; }

        /// <summary>Correlação propagada entre operações.</summary>
        CorrelationId CorrelationId { get; }

        /// <summary>Cabeçalhos ativos desta operação.</summary>
        Headers Headers { get; }

        /// <summary>Endpoint assocDir à operação.</summary>
        EndpointSpec Endpoint { get; }

        /// <summary>Token de cancelamento cooperativo.</summary>
        CancellationToken CancellationToken { get; }
    }
}