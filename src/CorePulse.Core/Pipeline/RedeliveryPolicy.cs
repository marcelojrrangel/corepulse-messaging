using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CorePulse.Pipeline
{
    public sealed class RedeliveryPolicy
    {
        public IReadOnlyList<TimeSpan> Delays { get; }
        public int MaxRedeliveries => Delays.Count;

        public RedeliveryPolicy(IReadOnlyList<TimeSpan> delays)
        {
            Delays = delays ?? throw new ArgumentNullException(nameof(delays));
        }

        public TimeSpan? GetDelay(int redeliveryCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(redeliveryCount);
            var index = redeliveryCount;
            return index < Delays.Count ? Delays[index] : null;
        }
    }

    public sealed class RedeliveryPolicyBuilder
    {
        private readonly List<TimeSpan> _delays = new List<TimeSpan>();

        public RedeliveryPolicyBuilder AddDelay(TimeSpan delay)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
            _delays.Add(delay);
            return this;
        }

        public RedeliveryPolicyBuilder AddDelays(params TimeSpan[] delays)
        {
            foreach (var d in delays) AddDelay(d);
            return this;
        }

        public RedeliveryPolicy Build() => new RedeliveryPolicy(new ReadOnlyCollection<TimeSpan>(new List<TimeSpan>(_delays)));
    }
}
