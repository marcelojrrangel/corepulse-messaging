using System;
using System.Linq;
using System.Text;
using CorePulse;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CorePulse.Dashboard
{
    public static class DashboardEndpointExtensions
    {
        public static IEndpointConventionBuilder MapCorePulseDashboard(this IEndpointRouteBuilder endpoints)
        {
            var group = endpoints.MapGroup("/corepulse");

            group.MapGet("/health", async context =>
            {
                var config = context.RequestServices.GetService(typeof(CorePulseConfig)) as CorePulseConfig;
                await context.Response.WriteAsJsonAsync(new
                {
                    status = "healthy",
                    service = "CorePulse",
                    version = "1.0.0-preview.1",
                    transport = config?.TransportType.ToString() ?? "unknown",
                    outbox = config?.IsOutboxEnabled ?? false,
                    inbox = config?.IsInboxEnabled ?? false
                });
            });

            group.MapGet("/", async context =>
            {
                var config = context.RequestServices.GetService(typeof(CorePulseConfig)) as CorePulseConfig;
                var html = new StringBuilder();
                html.AppendLine("""
                <!DOCTYPE html>
                <html><head><title>CorePulse Dashboard</title>
                <style>body{font-family:sans-serif;margin:2em;background:#f5f5f5}
                .card{background:#fff;border-radius:8px;padding:1.5em;margin:1em 0;box-shadow:0 1px 3px rgba(0,0,0,.1)}
                h1{color:#333}table{width:100%;border-collapse:collapse}
                td,th{padding:.5em;text-align:left;border-bottom:1px solid #ddd}
                .ok{color:green}.warn{color:orange}</style></head><body>
                <h1>CorePulse Dashboard</h1>
                """);
                html.AppendLine("<div class='card'><h2>Status</h2><table>");
                html.AppendLine($"<tr><td>Service</td><td>CorePulse</td></tr>");
                html.AppendLine($"<tr><td>Version</td><td>1.0.0-preview.1</td></tr>");
                html.AppendLine($"<tr><td>Transport</td><td>{(config?.TransportType.ToString() ?? "unknown")}</td></tr>");
                html.AppendLine($"<tr><td>Outbox</td><td>{(config?.IsOutboxEnabled == true ? "<span class='ok'>enabled</span>" : "<span class='warn'>disabled</span>")}</td></tr>");
                html.AppendLine($"<tr><td>Inbox</td><td>{(config?.IsInboxEnabled == true ? "<span class='ok'>enabled</span>" : "<span class='warn'>disabled</span>")}</td></tr>");
                html.AppendLine("</table></div></body></html>");
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.WriteAsync(html.ToString());
            });

            return group;
        }
    }
}
