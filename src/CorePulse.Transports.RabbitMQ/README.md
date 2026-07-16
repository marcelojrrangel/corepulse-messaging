# CorePulse.Transports.RabbitMQ

RabbitMQ transport for CorePulse. Uses RabbitMQ.Client driver.

## Usage

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .UseRabbitMqTransport()
    .AddConsumer<MyConsumer, MyMessage>("my-endpoint"));
```

## Features

- Publisher confirms
- Topology by convention
- DLX/DLQ
- Automatic reconnection
