using CorePulse.Bus;
using CorePulse.Consumers;
using CorePulse.Core.Serialization;
using CorePulse.Outbox;
using CorePulse.Pipeline;
using CorePulse.Primitives;
using CorePulse.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CorePulse
{
    public static class CorePulseBuilderExtensions
    {
        public static IServiceCollection AddCorePulse(
            this IServiceCollection services,
            Action<CorePulseConfig> configure)
        {
            if (configure is null)
                throw new ArgumentNullException(nameof(configure));

            var config = new CorePulseConfig(services);
            configure(config);

            if (config.TransportType == TransportType.None)

                throw new InvalidOperationException(
                    "No transport configured. Call UseInMemoryTransport() or UseRabbitMqTransport() on the config.");

            services.AddSingleton(config);
            services.AddSingleton<IMessageIdGenerator, DefaultMessageIdGenerator>();
            services.AddSingleton<ISerializer, SystemTextJsonSerializer>();
            services.AddSingleton<IMessageBus, MessageBus>();
            services.AddSingleton(new ConsumerRegistry(config.ConsumerRegistrations));
            services.AddSingleton<ConsumePipelineFactory>();
            services.AddHostedService<ConsumerHost>();

            if (config.IsOutboxEnabled)
            {
                services.AddHostedService<OutboxDispatcherService>();
                services.AddHostedService<OutboxRetentionService>();
            }

            return services;
        }

        public static ICorePulseConfig AddConsumer<TConsumer, TMessage>(
            this ICorePulseConfig config,
            string endpoint)
            where TConsumer : class, IConsumer<TMessage>
            where TMessage : Contracts.Message
        {
            config.Services.AddScoped<TConsumer>();
            config.Services.AddScoped<IConsumer<TMessage>>(sp => sp.GetRequiredService<TConsumer>());
            if (config is CorePulseConfig cfg)
                cfg.ConsumerRegistrations.Add((endpoint, typeof(TMessage), typeof(TConsumer)));
            return config;
        }
    }
}
