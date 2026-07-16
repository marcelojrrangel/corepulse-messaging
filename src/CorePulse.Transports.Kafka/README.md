# CorePulse.Transports.Kafka

Apache Kafka transport for CorePulse. Uses Confluent.Kafka driver.

## Usage

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .UseKafkaTransport()
    .AddConsumer<MyConsumer, MyMessage>("my-endpoint"));
```

## Configuration

Set `KafkaOptions.BootstrapServers` (default: `localhost:9092`).

## Topics

- Endpoint `"my-endpoint"` → topic `cp.my-endpoint`
- DLQ → topic `cp.my-endpoint.dead`
