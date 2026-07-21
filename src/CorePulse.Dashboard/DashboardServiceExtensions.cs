using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Dashboard.Services;
using CorePulse.Outbox;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CorePulse.Dashboard;

public static class DashboardServiceExtensions
{
    public static IServiceCollection AddCorePulseDashboard(
        this IServiceCollection services,
        Action<DashboardOptions>? configure = null)
    {
        var options = new DashboardOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);

        services.AddRazorComponents()
            .AddInteractiveServerComponents();

        services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy("App is running"))
            .AddTypeActivatedCheck<OutboxHealthCheck>("outbox");

        services.AddSingleton<IMetricsCollector, DefaultMetricsCollector>();
        services.AddSingleton<IOutboxInspector, DefaultOutboxInspector>();

        return services;
    }

    private sealed class OutboxHealthCheck : IHealthCheck
    {
        private readonly IOutboxStorage? _storage;

        public OutboxHealthCheck(IOutboxStorage? storage = null)
        {
            _storage = storage;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct)
        {
            if (_storage is null)
                return HealthCheckResult.Healthy("Outbox not configured");

            try
            {
                var pending = await _storage.LeaseAsync(1, ct);
                return HealthCheckResult.Healthy($"Outbox OK (pending: {pending.Count})");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Outbox check failed", ex);
            }
        }
    }
}
