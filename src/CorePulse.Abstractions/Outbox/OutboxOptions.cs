using System;

namespace CorePulse.Outbox
{
    public sealed class OutboxOptions
    {
        /// <summary>Connection string do banco de dados para armazenamento outbox.</summary>
        public string? ConnectionString { get; set; }

        /// <summary>Intervalo entre polls quando vazio (default 250ms).</summary>
        public TimeSpan PollInterval { get; set; } = TimeSpan.FromMilliseconds(250);

        /// <summary>Tamanho do batch de lease (default 100).</summary>
        public int BatchSize { get; set; } = 100;

        /// <summary>Máximo de dispatchs simultâneos (default 8).</summary>
        public int MaxConcurrency { get; set; } = 8;

        /// <summary>Tempo de retenção antes de purge (default 7 dias).</summary>
        public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);

        /// <summary>Máximo de tentativas de dispatch antes de MarkDead (default 5).</summary>
        public int MaxAttempts { get; set; } = 5;
    }
}
