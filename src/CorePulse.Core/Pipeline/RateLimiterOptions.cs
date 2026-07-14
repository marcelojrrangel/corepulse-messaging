using System;

namespace CorePulse.Pipeline
{
    public sealed class RateLimiterOptions
    {
        /// <summary>Mensagens por segundo (default 100).</summary>
        public double Rate { get; set; } = 100;

        /// <summary>Burst máximo permitido (default Rate * 2).</summary>
        public int Burst { get; set; } = 200;
    }
}
