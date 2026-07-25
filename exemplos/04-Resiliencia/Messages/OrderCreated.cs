using CorePulse.Contracts;

namespace CorePulse.Samples.Resiliencia.Messages;

public sealed record OrderCreated(
    Guid OrderId,
    string CustomerName,
    decimal Total,
    bool ShouldFail = false
) : Message, IEvent;