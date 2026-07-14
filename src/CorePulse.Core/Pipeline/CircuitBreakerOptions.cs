using System;

namespace CorePulse.Pipeline
{
    public sealed class CircuitBreakerOptions
    {
        public int Threshold { get; set; } = 5;
        public TimeSpan Cooldown { get; set; } = TimeSpan.FromSeconds(30);
    }
}
