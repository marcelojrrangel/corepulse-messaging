using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Consumers;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Pipeline;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse.Pipeline
{
    public sealed class ConsumerInvokerFilter<T> : IFilter<IConsumeContext<T>>
        where T : Message
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public ConsumerInvokerFilter(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        }

        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var consumer = scope.ServiceProvider.GetRequiredService<IConsumer<T>>();
            await consumer.Consume(context, cancellationToken);
        }
    }
}
