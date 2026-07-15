using CorePulse;
using CorePulse.Dashboard;
using CorePulse.Diagnostics;
using CorePulse.Samples.HelloWorld;
using CorePulse.Samples.HelloWorld.Consumers;
using CorePulse.Samples.HelloWorld.Messages;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

var counter = new MessageCounter();
builder.Services.AddSingleton(counter);

builder.Services.AddCorePulse(cfg => cfg
    .UseInMemoryTransport()
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created"));

builder.Services.AddCorePulseDashboard();

var app = builder.Build();

// app.MapCorePulseDashboard(); // TODO: implementar em E9-02

app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus) =>
{
    await bus.Publish(cmd);
    counter.IncrementPublished();
    return Results.Accepted();
});

app.MapGet("/stats", (MessageCounter c) => Results.Ok(new
{
    published = c.Published,
    time = DateTimeOffset.UtcNow
}));

app.MapPost("/test", async (IMessageBus bus) =>
{
    var results = new List<string>();
    for (var i = 0; i < 5; i++)
    {
        var cmd = new OrderCreated(
            Guid.NewGuid(),
            $"Test User {i}",
            (decimal)Math.Round(Random.Shared.NextDouble() * 500 + 10, 2));
        await bus.Publish(cmd);
        counter.IncrementPublished();
        results.Add($"Order {cmd.OrderId} from {cmd.CustomerName} for {cmd.Total:C}");
    }
    return Results.Ok(new { sent = results.Count, orders = results });
});

app.Run();


