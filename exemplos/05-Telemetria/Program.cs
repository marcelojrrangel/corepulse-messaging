using CorePulse;
using CorePulse.Dashboard;
using CorePulse.Diagnostics;
using CorePulse.Samples.Telemetria.Consumers;
using CorePulse.Samples.Telemetria.Messages;
using OpenTelemetry.Exporter;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

builder.Services.AddCorePulse(cfg => cfg
    .UseRabbitMqTransport(rmq =>
    {
        rmq.Connections[0].Host = builder.Configuration.GetValue<string>("RabbitMQ:Host") ?? "localhost";
        rmq.PublisherConfirms = true;
        rmq.PrefetchCount = 32;
    })
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created"));

builder.Services.AddCorePulseDashboard();

builder.Services.AddCorePulseTelemetry(telemetry =>
{
    telemetry.OtlpEndpoint = builder.Configuration.GetValue<string>("OTEL_EXPORTER_OTLP_ENDPOINT");
    telemetry.PrometheusEndpoint = "/metrics";
});

var app = builder.Build();

app.MapCorePulseDashboard();

app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus, CancellationToken ct) =>
{
    await bus.Publish(cmd, ct);
    return Results.Accepted($$"""{"orderId":"{{cmd.OrderId}}","status":"traced"}""");
});

app.MapGet("/health", () => Results.Ok(new { status = "healthy", time = DateTimeOffset.UtcNow }));

app.Run();