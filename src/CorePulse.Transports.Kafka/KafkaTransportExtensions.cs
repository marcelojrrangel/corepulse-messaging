using CorePulse.Transports;
using CorePulse.Transports.Kafka;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public static class KafkaTransportExtensions
    {
        public static ICorePulseConfig UseKafkaTransport(this ICorePulseConfig config, Action<KafkaOptions>? configure = null)
        {
            var options = new KafkaOptions();
            configure?.Invoke(options);
            config.Services.AddSingleton(options);
            config.Services.AddSingleton<KafkaConnectionManager>();
            config.Services.AddSingleton<NamingConvention>();
            config.Services.AddSingleton<ITransport, KafkaTransport>();
            config.TransportType = TransportType.Kafka;
            return config;
        }
    }
}
