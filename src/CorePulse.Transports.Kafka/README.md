# CorePulse.Transports.Kafka

Apache Kafka transport implementation for CorePulse.

## Features
- Topic-based pub/sub messaging
- Consumer group coordination
- Idempotent producer support
- Dead-letter topic (DLQ)

## Usage

```csharp
builder.AddCorePulseKafkaTransport(options =>
{
    options.BootstrapServers = "localhost:9092";
});
```
