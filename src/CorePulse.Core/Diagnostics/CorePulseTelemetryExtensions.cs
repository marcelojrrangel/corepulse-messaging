using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CorePulse.Diagnostics
{
    public static class CorePulseTelemetryExtensions
    {
        public static IServiceCollection AddCorePulseTelemetry(
            this IServiceCollection services,
            Action<TelemetryOptions>? configure = null)
        {
            var options = new TelemetryOptions();
            configure?.Invoke(options);

            services.TryAddSingleton<IMessageEnricher, DefaultMessageEnricher>();

            services.AddSingleton(options);

            return services;
        }
    }
}
