using System;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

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

        return services;
    }
}
