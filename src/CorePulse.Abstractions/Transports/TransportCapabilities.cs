namespace CorePulse.Transports
{
    /// <summary>
    /// Implementação default de <see cref="ITransportCapabilities"/> — tudo desativado por default.
    /// Usada como ponto de partida por transportes concretos que sobrescrevem apenas as
    /// capacidades suportadas.
    /// </summary>
    public abstract class TransportCapabilities : ITransportCapabilities
    {
        public virtual bool SupportsPublisherConfirms => false;
        public virtual bool SupportsDeferredDelivery => false;
        public virtual bool SupportsPriorities => false;
        public virtual bool SupportsTransactions => false;
        public virtual bool SupportsPubSub => false;
        public virtual bool SupportsPartitions => false;
        public virtual bool SupportsSessions => false;
        public virtual long MaxMessageSizeBytes => 256 * 1024; // 256 KB default
    }
}