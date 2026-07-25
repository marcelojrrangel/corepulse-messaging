using CorePulse.Contracts;

namespace CorePulse.Samples.RequestReply.Messages;

public sealed record GetOrderPrice(
    Guid OrderId
) : Message, ICommand;

public sealed record OrderPriceReply(
    Guid OrderId,
    decimal Price
) : Message, IEvent;