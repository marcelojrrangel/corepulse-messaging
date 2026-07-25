using CorePulse;
using CorePulse.Samples.Aot.Consumers;
using CorePulse.Samples.Aot.Messages;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

builder.Services.AddCorePulse(cfg => cfg
    .UseInMemoryTransport()
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created"));

var app = builder.Build();

app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus, CancellationToken ct) =>
{
    await bus.Publish(cmd, ct);
    return Results.Accepted($"Order {cmd.OrderId} published (AOT-safe)");
});

app.MapGet("/health", () => Results.Ok("healthy"));

app.Run();