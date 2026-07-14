using System;

namespace CorePulse.Exceptions
{
    /// <summary>
    /// Base para erros CorePulse — semântica de falha transitória (pode ser retentada).
    /// </summary>
    public class TransientMessagingException : Exception
    {
        public TransientMessagingException() { }
        public TransientMessagingException(string message) : base(message) { }
        public TransientMessagingException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>Falha transitória genérica — para uso por fault-injectors e testes.</summary>
    public sealed class TransientOperationException : TransientMessagingException
    {
        public TransientOperationException() { }
        public TransientOperationException(string message) : base(message) { }
        public TransientOperationException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>Falha de domínio de negócio (não transiente — não deve ser retentada automaticamente).</summary>
    public sealed class BusinessDomainException : Exception
    {
        public BusinessDomainException() { }
        public BusinessDomainException(string message) : base(message) { }
        public BusinessDomainException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>Mensagem não processável (poison) — excede retries ou semântica de erro conhecida.</summary>
    public sealed class PoisonMessageException : Exception
    {
        public PoisonMessageException() { }
        public PoisonMessageException(string message) : base(message) { }
        public PoisonMessageException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>
    /// Lançada quando <see cref="Clients.IRequestClient{T}.RequestAsync"/> excede o timeout configurado.
    /// </summary>
    public sealed class RequestTimeoutException : TransientMessagingException
    {
        /// <summary>Timeout aplicado quando a exceção foi gerada.</summary>
        public TimeSpan Timeout { get; }

        public RequestTimeoutException(TimeSpan timeout)
            : base($"Request/Reply excedeu o timeout de {timeout}.")
        {
            Timeout = timeout;
        }

        public RequestTimeoutException(TimeSpan timeout, string message)
            : base(message) { Timeout = timeout; }
    }
}