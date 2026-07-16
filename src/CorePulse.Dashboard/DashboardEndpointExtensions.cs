using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CorePulse;
using CorePulse.Outbox;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CorePulse.Dashboard
{
    public static class DashboardEndpointExtensions
    {
        public static IEndpointConventionBuilder MapCorePulseDashboard(this IEndpointRouteBuilder endpoints)
        {
            var group = endpoints.MapGroup("/corepulse");

            group.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
            {
                Predicate = _ => true
            });

            group.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
            {
                Predicate = check => check.Name == "self"
            });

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

            group.MapGet("/outbox", async context =>
            {
                var storage = context.RequestServices.GetService(typeof(IOutboxStorage)) as IOutboxStorage;
                if (storage is null)
                {
                    context.Response.StatusCode = 404;
                    await context.Response.WriteAsJsonAsync(new { error = "Outbox not configured" });
                    return;
                }
                var pending = await storage.LeaseAsync(100, context.RequestAborted);
                await context.Response.WriteAsJsonAsync(new
                {
                    count = pending.Count,
                    messages = pending.Select(m => new
                    {
                        m.Id, m.MessageId, m.Endpoint, m.Type,
                        m.State, m.DispatchAttempts, m.CreatedAt
                    })
                });
            });

            group.MapPost("/outbox/replay/{id:guid}", async (Guid id, HttpContext context) =>
            {
                var storage = context.RequestServices.GetService(typeof(IOutboxStorage)) as IOutboxStorage;
                if (storage is null)
                {
                    context.Response.StatusCode = 404;
                    await context.Response.WriteAsJsonAsync(new { error = "Outbox not configured" });
                    return;
                }
                await storage.MarkDeadAsync(id, context.RequestAborted);
                await context.Response.WriteAsJsonAsync(new { replayed = true, id });
            });

            group.MapGet("/", async context =>
            {
                var config = context.RequestServices.GetService(typeof(CorePulseConfig)) as CorePulseConfig;
                var storage = context.RequestServices.GetService(typeof(IOutboxStorage)) as IOutboxStorage;
                var pendingCount = 0;
                if (storage is not null)
                {
                    var pending = await storage.LeaseAsync(1, context.RequestAborted);
                    pendingCount = pending.Count;
                }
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
                html.AppendLine($"<tr><td>Outbox</td><td>{(config?.IsOutboxEnabled == true ? $"<span class='ok'>enabled</span> ({pendingCount} pending)" : "<span class='warn'>disabled</span>")}</td></tr>");
                html.AppendLine($"<tr><td>Inbox</td><td>{(config?.IsInboxEnabled == true ? "<span class='ok'>enabled</span>" : "<span class='warn'>disabled</span>")}</td></tr>");
                html.AppendLine("</table></div></body></html>");
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.WriteAsync(html.ToString());
            });

            return group;
        }
    }
}
