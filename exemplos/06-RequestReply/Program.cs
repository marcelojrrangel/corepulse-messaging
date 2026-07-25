using CorePulse;
using CorePulse.Samples.RequestReply.Consumers;
using CorePulse.Samples.RequestReply.Messages;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

builder.Services.AddCorePulse(cfg => cfg
    .UseRabbitMqTransport(rmq =>
    {
        rmq.Connections[0].Host = builder.Configuration.GetValue<string>("RabbitMQ:Host") ?? "localhost";
        rmq.PrefetchCount = 16;
    })
    .AddConsumer<GetOrderPriceConsumer, GetOrderPrice>("get-order-price"));

var app = builder.Build();

app.MapPost("/orders/price/{orderId:guid}", async (Guid orderId, IMessageBus bus, CancellationToken ct) =>
{
    var request = new GetOrderPrice(orderId);
    await bus.Send(request, ct);
    return Results.Accepted($$"""{"orderId":"{{orderId}}","status":"request sent"}""");
});

app.MapGet("/health", () => Results.Ok(new { status = "healthy", time = DateTimeOffset.UtcNow }));

app.Run();