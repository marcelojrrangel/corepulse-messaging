# Migration from MassTransit

## Feature mapping

| MassTransit | CorePulse |
|-------------|-----------|
| `IPublishEndpoint` | `IMessageBus.Publish()` |
| `ISendEndpoint` | `IMessageBus.Send()` |
| `IConsumer<T>` | `IConsumer<T>` |
| `ConsumeContext<T>` | `IConsumeContext<T>` |
| `IRequestClient<TRequest, TResponse>` | `IMessageBus.CreateRequestClient()` |
| `Outbox` | `IOutboxStorage` + `OutboxDispatcherService` |
| `InMemoryOutbox` | `AddEfCoreInbox()` / `AddMartenInbox()` |
| `RetryPolicy` | `RetryPolicyBuilder` |
| `CircuitBreaker` | `CircuitBreakerFilter` |
| `RateLimiter` | `RateLimiterFilter` |
| `DelayedRedelivery` | `RedeliveryFilter` |
| `ConfigureEndpoints` | Topology planner (auto) |
| `RabbitMqTransport` | `UseRabbitMqTransport()` |
| `AddOpenTelemetry` | `AddCorePulseTelemetry()` |
| `Health checks` | `dotnet corepulse doctor` |
| `Diagnostics` | Dashboard RCL |

## Example: Publish

**MassTransit:**
```csharp
await publishEndpoint.Publish(new OrderSubmitted { OrderId = id });
```

**CorePulse:**
```csharp
await bus.Publish(new OrderSubmitted { OrderId = id });
```

## Example: Consumer

**MassTransit:**
```csharp
public class OrderConsumer : IConsumer<OrderSubmitted>
{
    public async Task Consume(ConsumeContext<OrderSubmitted> ctx) { }
}
```

**CorePulse:**
```csharp
public class OrderConsumer : IConsumer<OrderSubmitted>
{
    public Task Consume(IConsumeContext<OrderSubmitted> ctx, CancellationToken ct) { }
}
```
