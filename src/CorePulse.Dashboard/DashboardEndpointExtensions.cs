using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CorePulse;
using CorePulse.Outbox;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CorePulse.Dashboard
{
    public static class DashboardEndpointExtensions
    {
        public static IEndpointConventionBuilder MapCorePulseDashboard(this IEndpointRouteBuilder endpoints)
        {
            var group = endpoints.MapGroup("/corepulse");

            // Apply API key auth with env var override
            var authEnabledEnv = Environment.GetEnvironmentVariable("COREPULSE_DASHBOARD_AUTH");
            group.AddEndpointFilter(async (context, next) =>
            {
                var options = context.HttpContext.RequestServices.GetService(typeof(DashboardOptions)) as DashboardOptions;
                if (options is null) return await next(context);

                var effectiveAuthRequired = options.RequireAuthentication;
                if (string.Equals(authEnabledEnv, "false", StringComparison.OrdinalIgnoreCase))
                    effectiveAuthRequired = false;

                if (!effectiveAuthRequired)
                    return await next(context);

                // Allow local development without auth
                if (options.AllowLocalWithoutAuth &&
                    context.HttpContext.Connection.RemoteIpAddress is { } addr &&
                    (System.Net.IPAddress.IsLoopback(addr) || addr.ToString() == "::1"))
                {
                    return await next(context);
                }

                // Fail-closed: RequireAuthentication=true requires an ApiKey
                if (string.IsNullOrEmpty(options.ApiKey))
                {
                    context.HttpContext.Response.StatusCode = 503;
                    await context.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        error = "Dashboard authentication is enabled but no API key is configured. " +
                                "Set DashboardOptions.ApiKey or COREPULSE_DASHBOARD_AUTH=false to disable."
                    });
                    return Results.Empty;
                }

                if (!context.HttpContext.Request.Headers.TryGetValue("X-CorePulse-Key", out var key) ||
                    key != options.ApiKey)
                {
                    context.HttpContext.Response.StatusCode = 401;
                    await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Unauthorized — provide X-CorePulse-Key header" });
                    return Results.Empty;
                }

                return await next(context);
            });

            group.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = _ => true });
            group.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = check => check.Name == "self" });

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
                var health = context.RequestServices.GetService(typeof(HealthCheckService)) as HealthCheckService;
                var pendingCount = 0;
                if (storage is not null)
                {
                    var pending = await storage.LeaseAsync(1, context.RequestAborted);
                    pendingCount = pending.Count;
                }

                var healthResult = health is not null ? await health.CheckHealthAsync() : null;

                var html = new StringBuilder();
                html.AppendLine("""
                <!DOCTYPE html>
                <html><head><title>CorePulse Dashboard</title>
                <meta http-equiv="refresh" content="10">
                <style>body{font-family:sans-serif;margin:2em;background:#f5f5f5}
                .card{background:#fff;border-radius:8px;padding:1.5em;margin:1em 0;box-shadow:0 1px 3px rgba(0,0,0,.1)}
                .card-header{font-size:1.2em;font-weight:bold;margin-bottom:1em}
                h1{color:#333}h2{color:#555;font-size:1.1em}
                table{width:100%;border-collapse:collapse}
                td,th{padding:.5em;text-align:left;border-bottom:1px solid #ddd}
                .healthy{color:green}.degraded{color:orange}.unhealthy{color:red}
                .badge{display:inline-block;padding:.2em .6em;border-radius:4px;color:#fff;font-size:.85em}
                .badge-green{background:#28a745}.badge-red{background:#dc3545}.badge-orange{background:#fd7e14}
                </style></head><body>
                <h1>CorePulse Dashboard <small style="font-size:.5em;color:#999">auto-refresh 10s</small></h1>
                """);

                html.AppendLine("<div class='card'>");
                html.AppendLine("<div class='card-header'>System Status</div><table>");
                html.AppendLine($"<tr><td>Service</td><td>CorePulse</td></tr>");
                html.AppendLine($"<tr><td>Version</td><td>1.0.0-preview.1</td></tr>");
                html.AppendLine($"<tr><td>Transport</td><td>{(config?.TransportType.ToString() ?? "unknown")}</td></tr>");
                html.AppendLine($"<tr><td>Outbox</td><td>{(config?.IsOutboxEnabled == true ? $"<span class='badge badge-green'>enabled</span> ({pendingCount} pending)" : "<span class='badge badge-orange'>disabled</span>")}</td></tr>");
                html.AppendLine($"<tr><td>Inbox</td><td>{(config?.IsInboxEnabled == true ? "<span class='badge badge-green'>enabled</span>" : "<span class='badge badge-orange'>disabled</span>")}</td></tr>");
                html.AppendLine("</table></div>");

                if (healthResult is not null)
                {
                    html.AppendLine("<div class='card'>");
                    html.AppendLine($"<div class='card-header'>Health <span class='{healthResult.Status.ToString().ToLowerInvariant()}'>({healthResult.Status})</span></div><table>");
                    foreach (var entry in healthResult.Entries)
                    {
                        var statusClass = entry.Value.Status.ToString().ToLowerInvariant();
                        html.AppendLine($"<tr><td>{entry.Key}</td><td><span class='{statusClass}'>{entry.Value.Status}</span></td><td>{entry.Value.Description ?? string.Empty}</td></tr>");
                    }
                    html.AppendLine("</table></div>");
                }

                html.AppendLine("</body></html>");
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.WriteAsync(html.ToString());
            });

            return group;
        }
    }
}