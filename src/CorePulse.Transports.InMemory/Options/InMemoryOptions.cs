using System;
using System.Threading;

namespace CorePulse.Transports.InMemory
{
    /// <summary>Opções do transporte InMemory CorePulse.</summary>
    public sealed class InMemoryOptions
    {
        /// <summary>
        /// Latência simulada para cada entrega (default = <see cref="TimeSpan.Zero"/>).
        /// Em testes usar <see cref="TimeSpan.Zero"/>; use valor positivo para validar reamp.
        /// </summary>
        public TimeSpan Latency { get; set; } = TimeSpan.Zero;

        /// <summary>
        /// Máximo de mensagens entregues (em processamento) simultaneamente por canal.
        /// Default 4.
        /// </summary>
        public int PrefetchCount { get; set; } = 4;

        /// <summary>Limite simultâneo de handlers (consumers paralelos).</summary>
        public int MaxConcurrentConsumers { get; set; } = 1;

        /// <summary>
        /// Se verdadeiro, mantém a ordem por PartitionKey dentro do endpoint (default = true).
        /// </summary>
        public bool PreserveOrderPerPartition { get; set; } = true;

        /// <summary>
        /// Se verdadeiro, falhas do fault-injector são registradas como redelivery (default = true).
        /// </summary>
        public bool TrackRedeliveries { get; set; } = true;

        /// <summary>
        /// Token de cancelamento global — aplicado a todas as operações internas.
        /// (Não expor em Builders; apenas para test harness.)
        /// </summary>
        public CancellationToken ShutdownToken { get; set; }
    }
}