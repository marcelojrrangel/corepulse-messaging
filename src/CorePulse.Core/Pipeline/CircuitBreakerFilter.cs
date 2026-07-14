using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Exceptions;

namespace CorePulse.Pipeline
{
    public sealed class CircuitBreakerFilter<T> : IConsumeFilter<T> where T : Message
    {
        private readonly ICircuitBreakerState _state;

        public CircuitBreakerFilter(ICircuitBreakerState state)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
        }

        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            if (!_state.TryCall())
            {
                context.Negate("Circuit open");
                return;
            }

            try
            {
                await next.Send(context, next, cancellationToken);
                _state.RecordSuccess();
            }
            catch (Exception ex)
            {
                _state.RecordFailure();
                context.Fault(ex);
                throw;
            }
        }
    }
}
