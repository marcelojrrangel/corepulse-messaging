# CorePulse.Transports.RabbitMQ

RabbitMQ transport implementation for CorePulse.

## Features
- Exchange and queue topology management
- Publisher confirms
- DLX/DLQ support
- Consumer channel with auto-ack/nack

## Usage

```csharp
builder.AddCorePulseRabbitMqTransport(options =>
{
    options.Host = "localhost";
    options.VirtualHost = "/";
});
```
