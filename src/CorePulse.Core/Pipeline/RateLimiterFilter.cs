using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Pipeline
{
    public sealed class RateLimiterFilter<T> : IConsumeFilter<T> where T : Message
    {
        private readonly TokenBucket _bucket;

        public RateLimiterFilter(RateLimiterOptions options)
        {
            if (options is null) throw new ArgumentNullException(nameof(options));
            _bucket = new TokenBucket(options.Rate, options.Burst);
        }

        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            await _bucket.WaitAsync(cancellationToken);
            await next.Send(context, next, cancellationToken);
        }

        private sealed class TokenBucket
        {
            private readonly double _tokensPerMs;
            private readonly int _maxBurst;
            private double _tokens;
            private DateTime _lastRefill;
            private readonly object _lock = new object();
            private TaskCompletionSource<bool>? _waitSource;

            public TokenBucket(double ratePerSecond, int maxBurst)
            {
                _tokensPerMs = ratePerSecond / 1000.0;
                _maxBurst = maxBurst;
                _tokens = maxBurst;
                _lastRefill = DateTime.UtcNow;
            }

            public async Task WaitAsync(CancellationToken ct)
            {
                while (true)
                {
                    TaskCompletionSource<bool>? tcs;
                    lock (_lock)
                    {
                        Refill();
                        if (_tokens >= 1)
                        {
                            _tokens -= 1;
                            return;
                        }
                        tcs = _waitSource ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    }

                    using (ct.Register(() => tcs.TrySetCanceled(ct)))
                    {
                        await tcs.Task;
                    }
                }
            }

            private void Refill()
            {
                var now = DateTime.UtcNow;
                var elapsed = (now - _lastRefill).TotalMilliseconds;
                if (elapsed <= 0) return;
                _tokens = Math.Min(_maxBurst, _tokens + elapsed * _tokensPerMs);
                _lastRefill = now;

                if (_tokens >= 1 && _waitSource is not null)
                {
                    _waitSource.TrySetResult(true);
                    _waitSource = null;
                }
            }
        }
    }
}
