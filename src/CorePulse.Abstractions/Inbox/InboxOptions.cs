using System;

namespace CorePulse.Inbox
{
    public sealed class InboxOptions
    {
        /// <summary>Connection string do banco de dados para armazenamento inbox.</summary>
        public string? ConnectionString { get; set; }

        /// <summary>Tempo de retenção antes de purge (default 7 dias).</summary>
        public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);
    }
}
