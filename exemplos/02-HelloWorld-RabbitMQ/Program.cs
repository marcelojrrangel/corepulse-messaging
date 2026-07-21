using CorePulse;
using CorePulse.Dashboard;
using CorePulse.Diagnostics;
using CorePulse.Samples.HelloWorldRabbitMQ;
using CorePulse.Samples.HelloWorldRabbitMQ.Consumers;
using CorePulse.Samples.HelloWorldRabbitMQ.Messages;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

var counter = new MessageCounter();
builder.Services.AddSingleton(counter);

builder.Services.AddCorePulse(cfg => cfg
    .UseRabbitMqTransport(rmq =>
    {
        rmq.Connections[0].Host = builder.Configuration.GetValue<string>("RabbitMQ:Host") ?? "localhost";
        rmq.PublisherConfirms = true;
        rmq.Mandatory = true;
        rmq.PrefetchCount = 64;
    })
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created"));

builder.Services.AddCorePulseDashboard();

builder.Services.AddCorePulseTelemetry(telemetry =>
{
    telemetry.OtlpEndpoint = builder.Configuration.GetValue<string>("OTEL_EXPORTER_OTLP_ENDPOINT");
});

var app = builder.Build();

app.MapCorePulseDashboard();

app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus) =>
{
    await bus.Publish(cmd);
    counter.IncrementPublished();
    return Results.Accepted();
});

app.MapGet("/stats", (MessageCounter c) => Results.Ok(new
{
    published = c.Published,
    consumed = c.Consumed,
    time = DateTimeOffset.UtcNow
}));

app.Run();
