namespace CorePulse.Transports
{
    /// <summary>
    /// Capacidades declaradas pelo provedor de transporte concreto.
    /// O Core consulta estas flags para decidir fallback de features
    /// (ex.: sem <see cref="SupportsDeferredDelivery"/> → outbox-scheduled).
    /// </summary>
    public interface ITransportCapabilities
    {
        /// <summary>Suporta publisher confirms/acks (entrega garantida ao broker).</summary>
        bool SupportsPublisherConfirms { get; }

        /// <summary>Suporta entrega adiada nativa (delayed/scheduled delivery).</summary>
        bool SupportsDeferredDelivery { get; }

        /// <summary>Suporta prioridades entre mensagens.</summary>
        bool SupportsPriorities { get; }

        /// <summary>Suporta transações distribuídas ou em duas fases pelo próprio broker.</summary>
        bool SupportsTransactions { get; }

        /// <summary>Suporta pub/sub nativo (consumer groups/fanout/topic).</summary>
        bool SupportsPubSub { get; }

        /// <summary>Suporta partições (Kafka-style log partitioning).</summary>
        bool SupportsPartitions { get; }

        /// <summary>Suporta sessões/consumer exclusivo (Azure Service Bus Sessions).</summary>
        bool SupportsSessions { get; }

        /// <summary>Tamanho máximo (bytes) de uma mensagem neste transporte.</summary>
        long MaxMessageSizeBytes { get; }
    }
}