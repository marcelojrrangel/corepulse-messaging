using System;

namespace CorePulse.Diagnostics
{
    /// <summary>
    /// Clock injetável — abstrai o tempo para que testes sejam determinísticos.
    /// Implementação default usa <see cref="DateTimeOffset.UtcNow"/>; a virtual (testes)
    /// avança o tempo manualmente via <see cref="AdvanceTo"/>/<see cref="Advance"/>.
    /// </summary>
    public interface ITestClock
    {
        /// <summary>Instante atual (UTC).</summary>
        DateTimeOffset Now { get; }

        /// <summary>Cria uma tarefa aguardando até o instante dado (usa scheduler virtual se aplicável).</summary>
        System.Threading.Tasks.Task DelayUntil(DateTimeOffset target);

        /// <summary>Avança o clock para um instante absoluto.</summary>
        void AdvanceTo(DateTimeOffset instant);

        /// <summary>Avança o clock por uma duração relativa.</summary>
        void Advance(TimeSpan delta);
    }
}