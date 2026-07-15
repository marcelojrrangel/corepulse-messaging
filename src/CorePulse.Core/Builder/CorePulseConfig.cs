using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public sealed class CorePulseConfig : ICorePulseConfig
    {
        public IServiceCollection Services { get; }
        public TransportType TransportType { get; set; } = TransportType.None;
        public bool IsOutboxEnabled { get; set; }
        public bool IsInboxEnabled { get; set; }

        public CorePulseConfig(IServiceCollection services)
        {
            Services = services ?? throw new ArgumentNullException(nameof(services));
        }
    }
}
