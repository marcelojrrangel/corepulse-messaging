using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Primitives;

namespace CorePulse.Diagnostics
{
    /// <summary>
    /// Implementação virtual de <see cref="ITestClock"/> — avança o tempo manualmente.
    /// Pending delays são completados quando <see cref="Advance(TimeSpan)"/> atinge o instante
    /// agendado.
    /// </summary>
    public sealed class VirtualClock : ITestClock
    {
        private readonly VirtualScheduler _scheduler;
        private readonly object _lock = new object();
        private DateTimeOffset _now;

        public VirtualClock(DateTimeOffset? initial = null)
        {
            _now = initial ?? DateTimeOffset.UtcNow;
            _scheduler = new VirtualScheduler(_now);
        }

        public DateTimeOffset Now
        {
            get { lock (_lock) return _now; }
        }

        public VirtualScheduler Scheduler => _scheduler;

        public Task DelayUntil(DateTimeOffset target)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (target <= Now)
            {
                tcs.SetResult(true);
                return tcs.Task;
            }
            _scheduler.ScheduleAt(target, () => tcs.TrySetResult(true));
            return tcs.Task;
        }

        public void AdvanceTo(DateTimeOffset instant)
        {
            lock (_lock)
            {
                if (instant < _now) instant = _now;
                _now = instant;
            }
            _scheduler.AdvanceTo(instant);
        }

        public void Advance(TimeSpan delta)
        {
            DateTimeOffset target;
            lock (_lock) target = _now + delta;
            AdvanceTo(target);
        }

        /// <summary>Número de tarefas pendentes no scheduler (helper p/ testes).</summary>
        public int PendingCount => _scheduler.PendingCount;
    }
}