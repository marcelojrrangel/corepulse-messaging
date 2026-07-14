using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Pipeline
{
    public sealed class DlqFilter<T> : IConsumeFilter<T> where T : Message
    {
        private readonly IDlqRouter _router;

        public DlqFilter(IDlqRouter router)
        {
            _router = router ?? throw new ArgumentNullException(nameof(router));
        }

        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            try
            {
                await next.Send(context, next, cancellationToken);
            }
            catch (Exception ex) when (!context.IsSettled)
            {
                context.Fault(ex);
                await _router.RouteToDlqAsync(context, ex, cancellationToken);
            }
        }
    }
}
