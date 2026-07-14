using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Primitives;

namespace CorePulse.Diagnostics
{
    /// <summary>
    /// Scheduler virtual determinístico: agendamentos são postergados até que AdvanceBy/AdvanceTo
    /// avance o tempo. Permite testar retry/timeout/redelivery sem esperar wall-clock.
    /// </summary>
    public sealed class VirtualScheduler
    {
        private readonly object _lock = new object();
        private DateTimeOffset _now;
        private readonly SortedList<DateTimeOffset, List<ScheduledTask>> _pending = new SortedList<DateTimeOffset, List<ScheduledTask>>();
        private int _nextId;

        public VirtualScheduler(DateTimeOffset initialNow) { _now = initialNow; }

        public DateTimeOffset Now
        {
            get { lock (_lock) return _now; }
        }

        /// <summary>Agenda uma ação para disparar em <paramref name="fireAt"/>.</summary>
        public ScheduledTask ScheduleAt(DateTimeOffset fireAt, Action action)
        {
            if (action is null) throw new ArgumentNullException(nameof(action));
            var task = new ScheduledTask(Interlocked.Increment(ref _nextId), fireAt, action);
            lock (_lock)
            {
                if (!_pending.TryGetValue(fireAt, out var list))
                {
                    list = new List<ScheduledTask>();
                    _pending.Add(fireAt, list);
                }
                list.Add(task);
            }
            return task;
        }

        /// <summary>Agenda para daqui a <paramref name="delta"/>.</summary>
        public ScheduledTask ScheduleAfter(TimeSpan delta, Action action)
        {
            lock (_lock) return ScheduleAt(_now + delta, action);
        }

        /// <summary>Avança o tempo, disparando agendamentos cujo instante já passou.</summary>
        public void AdvanceBy(TimeSpan delta)
        {
            DateTimeOffset target;
            lock (_lock) target = _now + delta;
            AdvanceTo(target);
        }

        /// <summary>Avança para um instante absoluto.</summary>
        public void AdvanceTo(DateTimeOffset target)
        {
            List<ScheduledTask> toFire;
            lock (_lock)
            {
                if (target < _now) target = _now;

                toFire = new List<ScheduledTask>();
                while (_pending.Count > 0)
                {
                    var head = _pending.Keys[0];
                    if (head > target) break;
                    var list = _pending.Values[0];
                    _pending.RemoveAt(0);
                    toFire.AddRange(list);
                }
                _now = target;
            }

            foreach (var t in toFire)
            {
                t.Execute();
            }
        }

        /// <summary>Número de agendamentos pendentes (para inspect em testes).</summary>
        public int PendingCount
        {
            get { lock (_lock) return _pending.Count; }
        }

        /// <summary>Limpa todos os agendamentos pendentes (helper de reset).</summary>
        public void Clear()
        {
            lock (_lock) _pending.Clear();
        }
    }

    /// <summary>Tarefa agendada no <see cref="VirtualScheduler"/> — sem await (executa síncrono).</summary>
    public sealed class ScheduledTask
    {
        public int Id { get; }
        public DateTimeOffset FireAt { get; }
        private readonly Action _action;
        public bool HasExecuted { get; private set; }

        internal ScheduledTask(int id, DateTimeOffset fireAt, Action action)
        {
            Id = id;
            FireAt = fireAt;
            _action = action;
        }

        internal void Execute()
        {
            HasExecuted = true;
            _action();
        }
    }

    /// <summary>
    /// Strap static method to satisfy suppress unused variable warnings in doc-only samples.
    /// </summary>
    internal static class ScheduledTaskUsage
    {
#pragma warning disable CA1823
        internal static readonly Headers _placeholder = Headers.Empty;
#pragma warning restore CA1823
    }
}