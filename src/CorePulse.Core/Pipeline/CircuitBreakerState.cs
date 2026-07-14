using System;

namespace CorePulse.Pipeline
{
    public enum CircuitState
    {
        Closed,
        Open,
        HalfOpen
    }

    public interface ICircuitBreakerState
    {
        CircuitState State { get; }
        int FailureCount { get; }
        DateTimeOffset? LastFailureAt { get; }
        DateTimeOffset? OpenedAt { get; }
        bool TryCall();
        void RecordSuccess();
        void RecordFailure();
    }

    public sealed class CircuitBreakerState : ICircuitBreakerState
    {
        private readonly object _lock = new object();
        private readonly int _threshold;
        private readonly TimeSpan _cooldown;
        private CircuitState _state;
        private int _failureCount;
        private DateTimeOffset? _lastFailureAt;
        private DateTimeOffset? _openedAt;
        private bool _halfOpenProbeUsed;

        public CircuitState State { get { lock (_lock) return _state; } }
        public int FailureCount { get { lock (_lock) return _failureCount; } }
        public DateTimeOffset? LastFailureAt { get { lock (_lock) return _lastFailureAt; } }
        public DateTimeOffset? OpenedAt { get { lock (_lock) return _openedAt; } }

        public CircuitBreakerState(int threshold, TimeSpan cooldown)
        {
            _threshold = threshold;
            _cooldown = cooldown;
            _state = CircuitState.Closed;
        }

        public bool TryCall()
        {
            lock (_lock)
            {
                if (_state == CircuitState.Closed)
                    return true;

                if (_state == CircuitState.Open)
                {
                    if (_openedAt.HasValue && (DateTimeOffset.UtcNow - _openedAt.Value) >= _cooldown)
                    {
                        _state = CircuitState.HalfOpen;
                        _halfOpenProbeUsed = true;
                        return true;
                    }
                    return false;
                }

                if (_state == CircuitState.HalfOpen && !_halfOpenProbeUsed)
                {
                    _halfOpenProbeUsed = true;
                    return true;
                }

                return false;
            }
        }

        public void RecordSuccess()
        {
            lock (_lock)
            {
                if (_state == CircuitState.HalfOpen)
                {
                    _state = CircuitState.Closed;
                    _failureCount = 0;
                    _openedAt = null;
                    _halfOpenProbeUsed = false;
                }
                else if (_state == CircuitState.Closed)
                {
                    _failureCount = 0;
                }
            }
        }

        public void RecordFailure()
        {
            lock (_lock)
            {
                _failureCount++;
                _lastFailureAt = DateTimeOffset.UtcNow;

                if (_state == CircuitState.HalfOpen)
                {
                    _state = CircuitState.Open;
                    _openedAt = DateTimeOffset.UtcNow;
                    _halfOpenProbeUsed = false;
                }
                else if (_state == CircuitState.Closed && _failureCount >= _threshold)
                {
                    _state = CircuitState.Open;
                    _openedAt = DateTimeOffset.UtcNow;
                }
            }
        }
    }
}
