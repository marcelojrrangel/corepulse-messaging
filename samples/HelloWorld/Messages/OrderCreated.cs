using CorePulse.Contracts;

namespace CorePulse.Samples.HelloWorld.Messages;

public sealed record OrderCreated(
    Guid OrderId,
    string CustomerName,
    decimal Total
) : Message, IEvent;
