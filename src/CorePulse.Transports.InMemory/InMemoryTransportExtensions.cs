using CorePulse.Transports;
using CorePulse.Transports.InMemory;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public static class InMemoryTransportExtensions
    {
        public static ICorePulseConfig UseInMemoryTransport(this ICorePulseConfig config)
        {
            config.Services.AddSingleton<ITransport, InMemoryTransport>();
            config.TransportType = TransportType.InMemory;
            return config;
        }
    }
}
