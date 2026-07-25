using CorePulse.Contracts;

namespace CorePulse.Samples.Telemetria.Messages;

public sealed record OrderCreated(
    Guid OrderId,
    string CustomerName,
    decimal Total
) : Message, IEvent;