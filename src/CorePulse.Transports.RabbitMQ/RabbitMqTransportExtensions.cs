using CorePulse.Transports;
using CorePulse.Transports.RabbitMQ;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public static class RabbitMqTransportExtensions
    {
        public static ICorePulseConfig UseRabbitMqTransport(
            this ICorePulseConfig config,
            Action<RabbitMqOptions>? configure = null)
        {
            var options = new RabbitMqOptions();
            configure?.Invoke(options);
            config.Services.AddSingleton(options);
            config.Services.AddSingleton<NamingConvention>(_ => NamingConvention.KebabCase);
            config.Services.AddSingleton<RabbitMqConnectionManager>();
            config.Services.AddSingleton<ITransport, RabbitMqTransport>();
            config.TransportType = TransportType.RabbitMQ;
            return config;
        }
    }
}
