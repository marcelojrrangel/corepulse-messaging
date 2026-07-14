namespace CorePulse.Primitives
{
    /// <summary>Nomes canônicos de cabeçalhos CorePulse (case-sensitive).</summary>
    public static class HeaderNames
    {
        /// <summary>W3C Trace Context — header canônico "traceparent".</summary>
        public const string Traceparent = "traceparent";

        /// <summary>W3C Trace Context — estado de trace distribuído.</summary>
        public const string Tracestate = "tracestate";

        /// <summary>W3C Baggage — contexto propagado (chaves/valores de negócio).</summary>
        public const string Baggage = "baggage";

        /// <summary>Identificador da mensagem (<see cref="MessageId"/> em formato "D").</summary>
        public const string MessageId = "corepulse-message-id";

        /// <summary>Correlação entre operações (<see cref="CorrelationId"/> em formato "D").</summary>
        public const string CorrelationId = "corepulse-correlation-id";

        /// <summary>Identificador de tenant (multitenancy).</summary>
        public const string Tenant = "corepulse-tenant";

        /// <summary>Chave de partição — roteia mensagens para a mesma partição/partition-key.</summary>
        public const string PartitionKey = "corepulse-partition-key";

        /// <summary>Contagem de tentativas de retry (incrementado pelo RetryFilter).</summary>
        public const string RetryAttempts = "x-cp-retry-attempts";

        /// <summary>Contagem de redeliveries (incrementado pelo RedeliveryFilter).</summary>
        public const string RedeliveryCount = "x-cp-redelivery-count";
    }
}