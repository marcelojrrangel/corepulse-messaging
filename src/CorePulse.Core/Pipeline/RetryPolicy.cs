using System;

namespace CorePulse.Pipeline
{
    public enum RetryMode
    {
        Constant,
        Exponential
    }

    public sealed class RetryPolicy
    {
        public RetryMode Mode { get; }
        public TimeSpan BaseDelay { get; }
        public TimeSpan MaxDelay { get; }
        public int MaxAttempts { get; }
        public double JitterFactor { get; }

        internal RetryPolicy(RetryMode mode, TimeSpan baseDelay, TimeSpan maxDelay, int maxAttempts, double jitterFactor)
        {
            Mode = mode;
            BaseDelay = baseDelay;
            MaxDelay = maxDelay;
            MaxAttempts = maxAttempts;
            JitterFactor = jitterFactor;
        }

        public TimeSpan GetDelay(int attempt)
        {
            if (attempt <= 1) return TimeSpan.Zero;

            var retryIndex = attempt - 1;
            var delayMs = Mode switch
            {
                RetryMode.Constant => BaseDelay.TotalMilliseconds,
                RetryMode.Exponential => Math.Min(
                    BaseDelay.TotalMilliseconds * Math.Pow(2, retryIndex - 1),
                    MaxDelay.TotalMilliseconds),
                _ => 0
            };

            if (JitterFactor > 0 && delayMs > 0)
            {
                var range = delayMs * JitterFactor;
                var offset = (Random.Shared.NextDouble() * 2 - 1) * range;
                delayMs += offset;
            }

            if (delayMs < 0) delayMs = 0;
            return TimeSpan.FromMilliseconds(delayMs);
        }
    }

    public sealed class RetryPolicyBuilder
    {
        private RetryMode _mode;
        private TimeSpan _baseDelay = TimeSpan.FromMilliseconds(100);
        private TimeSpan _maxDelay = TimeSpan.FromSeconds(30);
        private int _maxAttempts = 3;
        private double _jitterFactor;

        public RetryPolicyBuilder(RetryMode mode, TimeSpan baseDelay)
        {
            _mode = mode;
            _baseDelay = baseDelay;
        }

        public RetryPolicyBuilder WithMaxDelay(TimeSpan maxDelay)
        {
            _maxDelay = maxDelay;
            return this;
        }

        public RetryPolicyBuilder WithMaxAttempts(int maxAttempts)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
            _maxAttempts = maxAttempts;
            return this;
        }

        public RetryPolicyBuilder WithJitter(double factor)
        {
            if (factor < 0 || factor > 1)
                throw new ArgumentOutOfRangeException(nameof(factor), "Jitter factor must be between 0 and 1.");
            _jitterFactor = factor;
            return this;
        }

        public RetryPolicy Build() => new RetryPolicy(_mode, _baseDelay, _maxDelay, _maxAttempts, _jitterFactor);
    }
}
