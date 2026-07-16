using CorePulse;
using CorePulse.Consumers;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Dashboard;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

builder.Services.AddCorePulse(cfg => cfg
    .UseKafkaTransport()
    .AddConsumer<OrderReceivedConsumer, OrderReceived>("order-received"));

builder.Services.AddCorePulseDashboard();

var app = builder.Build();

app.MapCorePulseDashboard();

app.MapPost("/orders", async (OrderReceived cmd, IMessageBus bus) =>
{
    await bus.Publish(cmd);
    return Results.Accepted();
});

app.Run();

public sealed record OrderReceived(Guid OrderId, string CustomerName, decimal Total) : Message, IEvent;

public sealed class OrderReceivedConsumer : IConsumer<OrderReceived>
{
    private readonly ILogger<OrderReceivedConsumer> _logger;

    public OrderReceivedConsumer(ILogger<OrderReceivedConsumer> logger) => _logger = logger;

    public Task Consume(IConsumeContext<OrderReceived> ctx, CancellationToken ct)
    {
        _logger.LogInformation("Order {OrderId} from {CustomerName} for {Total:C} received via Kafka",
            ctx.Message.OrderId, ctx.Message.CustomerName, ctx.Message.Total);
        return Task.CompletedTask;
    }
}
