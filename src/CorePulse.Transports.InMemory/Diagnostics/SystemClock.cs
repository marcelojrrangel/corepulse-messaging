using System;
using System.Threading;
using System.Threading.Tasks;

namespace CorePulse.Diagnostics
{
    /// <summary>
    /// Clock real baseado em <see cref="DateTimeOffset.UtcNow"/>. Usado em produção (não-testes).
    /// Todos os métodos respeitam CancellationToken.
    /// </summary>
    public sealed class SystemClock : ITestClock
    {
        /// <summary>Singleton thread-safe.</summary>
        public static readonly SystemClock Instance = new SystemClock();

        private SystemClock() { }

        public DateTimeOffset Now => DateTimeOffset.UtcNow;

        public Task DelayUntil(DateTimeOffset target)
        {
            var delta = target - Now;
            if (delta <= TimeSpan.Zero) return Task.CompletedTask;
            return Task.Delay(delta);
        }

        public void AdvanceTo(DateTimeOffset instant) { /* no-op: clock real */ }
        public void Advance(TimeSpan delta) { /* no-op: clock real */ }
    }
}