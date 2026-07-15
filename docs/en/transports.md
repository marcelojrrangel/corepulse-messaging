# Transports

CorePulse supports multiple transport backends through the `ITransport` SPI.

## InMemory

For development and testing. No external dependencies.

```csharp
builder.Services.AddCorePulse(cfg => cfg.UseInMemoryTransport());
```

## RabbitMQ

Production-ready transport with topology planning, consumer channels, and DLX/DLQ support.

```csharp
builder.Services.AddCorePulse(cfg => cfg.UseRabbitMqTransport(host =>
{
    host.Host = "localhost";
    host.Port = 5672;
    host.Username = "guest";
    host.Password = "guest";
}));
```

### Topology

The RabbitMQ transport automatically plans exchanges and queues using kebab-case naming conventions:

| Message Type | Exchange | Queue |
|-------------|----------|-------|
| `OrderSubmitted` (IEvent) | `order-submitted` (fanout) | `order-submitted` |
| `SendEmail` (ICommand) | `send-email` (direct) | `send-email` |

### Dead Letter Queue

DLQ is enabled by default. Failed messages are routed to `{queue}.dlx` exchange and consumed from `{queue}_error` queue.
