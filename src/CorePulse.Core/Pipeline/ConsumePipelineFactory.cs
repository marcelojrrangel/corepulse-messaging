using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Inbox;
using CorePulse.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse.Pipeline
{
    public sealed class ConsumePipelineFactory
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ConcurrentDictionary<Type, object> _pipelineCache = new();

        public ConsumePipelineFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        public Pipeline<IConsumeContext<TMessage>> GetOrCreate<TMessage>()
            where TMessage : Message
        {
            return (Pipeline<IConsumeContext<TMessage>>)_pipelineCache.GetOrAdd(
                typeof(TMessage),
                _ => Build<TMessage>());
        }

        private Pipeline<IConsumeContext<TMessage>> Build<TMessage>()
            where TMessage : Message
        {
            var builder = new PipelineBuilder<IConsumeContext<TMessage>>();

            var inboxStorage = _serviceProvider.GetService<IInboxStorage>();
            if (inboxStorage is not null)
            {
                var inboxFilterType = typeof(InboxFilter<>).MakeGenericType(typeof(TMessage));
                var inboxFilter = (IFilter<IConsumeContext<TMessage>>)Activator.CreateInstance(inboxFilterType, inboxStorage)!;
                builder.Use(inboxFilter);
            }

            var retryFilter = _serviceProvider.GetService<RetryFilter<TMessage>>();
            if (retryFilter is not null) builder.Use(retryFilter);

            var cbFilter = _serviceProvider.GetService<CircuitBreakerFilter<TMessage>>();
            if (cbFilter is not null) builder.Use(cbFilter);

            var rlFilter = _serviceProvider.GetService<RateLimiterFilter<TMessage>>();
            if (rlFilter is not null) builder.Use(rlFilter);

            var dlqFilter = _serviceProvider.GetService<DlqFilter<TMessage>>();
            if (dlqFilter is not null) builder.Use(dlqFilter);

            // Terminal filter: invoca o IConsumer<TMessage>.Consume()
            var invokerFilter = new ConsumerInvokerFilter<TMessage>(_serviceProvider.GetRequiredService<IServiceScopeFactory>());
            builder.UseTerminal(invokerFilter);

            return builder.Build();
        }
    }
}
