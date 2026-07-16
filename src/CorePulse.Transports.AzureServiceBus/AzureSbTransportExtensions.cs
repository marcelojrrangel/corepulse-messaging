using CorePulse.Transports;
using CorePulse.Transports.AzureServiceBus;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public static class AzureSbTransportExtensions
    {
        public static ICorePulseConfig UseAzureServiceBusTransport(this ICorePulseConfig config, Action<AzureSbOptions>? configure = null)
        {
            var options = new AzureSbOptions();
            configure?.Invoke(options);
            config.Services.AddSingleton(options);
            config.Services.AddSingleton<NamingConvention>();
            config.Services.AddSingleton<ITransport, AzureSbTransport>();
            config.TransportType = TransportType.AzureServiceBus;
            return config;
        }
    }
}
