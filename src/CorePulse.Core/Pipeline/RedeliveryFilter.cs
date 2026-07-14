using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Pipeline
{
    public sealed class RedeliveryFilter<T> : IConsumeFilter<T> where T : Message
    {
        private readonly RedeliveryPolicy _policy;
        private readonly IRedeliveryScheduler _scheduler;

        public RedeliveryFilter(RedeliveryPolicy policy, IRedeliveryScheduler scheduler)
        {
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        }

        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            try
            {
                await next.Send(context, next, cancellationToken);
            }
            catch (Exception) when (!context.IsSettled)
            {
                var delay = _policy.GetDelay(context.RedeliveryCount);
                if (delay.HasValue)
                {
                    await _scheduler.ScheduleRedeliveryAsync(context, cancellationToken);
                    return;
                }
                throw;
            }
        }
    }
}
