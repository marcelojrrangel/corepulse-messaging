using CorePulse.Context;

namespace CorePulse.Diagnostics
{
    /// <summary>
    /// Permite enriquecer contextos CorePulse com atributos de domínio/telemetria.
    /// Implementações concretas serão providas em E7-03 (OpenTelemetry) — este é o ponto de extensão.
    /// </summary>
    public interface IMessageEnricher
    {
        /// <summary>Adiciona/enriquece atributos no contexto de publicação.</summary>
        void EnrichPublish<T>(IPublishContext<T> context) where T : Contracts.Message;

        /// <summary>Adiciona/enriquece atributos no contexto de consumo.</summary>
        void EnrichConsume<T>(IConsumeContext<T> context) where T : Contracts.Message;
    }
}