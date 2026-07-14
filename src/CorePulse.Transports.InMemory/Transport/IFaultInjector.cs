using System;
using CorePulse.Transports;

namespace CorePulse.Transports.InMemory
{
    /// <summary>
    /// Injetor de falhas — usado pelo TestHarness para simular transient/poison em
    /// mensagens de um tipo. Implementações comuns: <c>TransientThrower</c>, <c>PoisonThrower</c>.
    /// </summary>
    public interface IFaultInjector
    {
        /// <summary>Verifica se a falha deve ser lançada para esta mensagem/endpoint.</summary>
        bool ShouldFault(EndpointSpec endpoint, Type messageType);

        /// <summary>Exceção a ser lançada (ou null p/ não falhar).</summary>
        Exception? GetException(EndpointSpec endpoint, Type messageType);

        /// <summary>Quantas tentativas ainda restam — decrementando a cada ShouldFault=true.</summary>
        int RemainingFaults { get; }
    }
}