using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CorePulse.Dashboard
{
    public static class DashboardEndpointExtensions
    {
        public static IEndpointConventionBuilder MapCorePulseDashboard(this IEndpointRouteBuilder endpoints)
        {
            return endpoints.MapGet("/corepulse/health", async context =>
            {
                await context.Response.WriteAsJsonAsync(new
                {
                    status = "healthy",
                    service = "CorePulse",
                    version = "1.0.0-preview.1"
                });
            });
        }
    }
}
