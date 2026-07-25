using CorePulse;
using CorePulse.Dashboard;
using CorePulse.Pipeline;
using CorePulse.Samples.Resiliencia.Consumers;
using CorePulse.Samples.Resiliencia.Messages;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

// Configurar RetryPolicy com backoff exponencial
var retryPolicy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(200))
    .WithMaxDelay(TimeSpan.FromSeconds(5))
    .WithMaxAttempts(3)
    .WithJitter(0.2)
    .Build();

builder.Services.AddSingleton(retryPolicy);
builder.Services.AddSingleton(new CircuitBreakerOptions
{
    Threshold = 5,
    Cooldown = TimeSpan.FromSeconds(15)
});

builder.Services.AddCorePulse(cfg => cfg
    .UseRabbitMqTransport(rmq =>
    {
        rmq.Connections[0].Host = builder.Configuration.GetValue<string>("RabbitMQ:Host") ?? "localhost";
        rmq.PrefetchCount = 16;
    })
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created"));

builder.Services.AddCorePulseDashboard();

var app = builder.Build();

app.MapCorePulseDashboard();

// Enviar pedido normal (sucesso)
app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus, CancellationToken ct) =>
{
    await bus.Publish(cmd, ct);
    return Results.Accepted($"{{\"orderId\":\"{cmd.OrderId}\",\"status\":\"queued\"}}");
});

// Enviar pedido que vai falhar (demonstra retry → DLQ)
app.MapPost("/orders/fail", async (IMessageBus bus, CancellationToken ct) =>
{
    var cmd = new OrderCreated(Guid.NewGuid(), "Fail Test", 1.99m, ShouldFail: true);
    await bus.Publish(cmd, ct);
    return Results.Accepted($"{{\"orderId\":\"{cmd.OrderId}\",\"status\":\"queued-will-fail\"}}");
});

app.MapGet("/health", () => Results.Ok(new { status = "healthy", time = DateTimeOffset.UtcNow }));

app.Run();