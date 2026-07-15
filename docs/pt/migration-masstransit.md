# Migração do MassTransit

## Mapeamento de funcionalidades

| MassTransit | CorePulse |
|-------------|-----------|
| `IPublishEndpoint` | `IMessageBus.Publish()` |
| `ISendEndpoint` | `IMessageBus.Send()` |
| `IConsumer<T>` | `IConsumer<T>` |
| `ConsumeContext<T>` | `IConsumeContext<T>` |
| `Outbox` | `IOutboxStorage` + `OutboxDispatcherService` |
| `RetryPolicy` | `RetryPolicyBuilder` |
| `CircuitBreaker` | `CircuitBreakerFilter` |
| `RabbitMqTransport` | `UseRabbitMqTransport()` |
| `AddOpenTelemetry` | `AddCorePulseTelemetry()` |
