using CorePulse.Contracts;

namespace CorePulse.Samples.HelloWorldRabbitMQ.Messages;

public sealed record OrderCreated(
    Guid OrderId,
    string CustomerName,
    decimal Total
) : Message, IEvent;
