# Quickstart

Get a CorePulse app running in under 10 minutes using the InMemory transport (no external dependencies).

## 1. Create a new project

```bash
dotnet new console -n MyApp
cd MyApp
dotnet add package CorePulse.Core
dotnet add package CorePulse.Transports.InMemory
```

## 2. Define a message

```csharp
using CorePulse.Contracts;

public sealed record OrderSubmitted(
    Guid OrderId,
    string CustomerName
) : Message, IEvent;
```

## 3. Create a consumer

```csharp
using CorePulse.Consumers;
using CorePulse.Context;

public sealed class OrderSubmittedConsumer : IConsumer<OrderSubmitted>
{
    public Task Consume(IConsumeContext<OrderSubmitted> ctx, CancellationToken ct)
    {
        Console.WriteLine($"Order {ctx.Message.OrderId} received from {ctx.Message.CustomerName}");
        return Task.CompletedTask;
    }
}
```

## 4. Configure and run

```csharp
using CorePulse;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddCorePulse(cfg => cfg
    .UseInMemoryTransport()
    .AddConsumer<OrderSubmittedConsumer, OrderSubmitted>("orders"));

var app = builder.Build();

app.MapPost("/orders", async (OrderSubmitted cmd, IMessageBus bus) =>
{
    await bus.Publish(cmd);
    return Results.Accepted();
});

app.Run();
```

## 5. Test it

```bash
curl -X POST http://localhost:5000/orders \
  -H "Content-Type: application/json" \
  -d '{"orderId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","customerName":"Alice"}'
```

## Next steps

- Add [RabbitMQ transport](transports.md) for production
- Add [Outbox](outbox.md) for exactly-once delivery
- Enable [OpenTelemetry](telemetry.md) for tracing and metrics
