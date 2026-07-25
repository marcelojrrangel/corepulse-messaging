using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Consumers;
using CorePulse.Samples.OutboxInbox.Messages;
using Microsoft.Extensions.Logging;

namespace CorePulse.Samples.OutboxInbox.Consumers;

public sealed class OrderCreatedConsumer : IConsumer<OrderCreated>
{
    private readonly ILogger<OrderCreatedConsumer> _logger;

    public OrderCreatedConsumer(ILogger<OrderCreatedConsumer> logger)
    {
        _logger = logger;
    }

    public Task Consume(IConsumeContext<OrderCreated> context, CancellationToken cancellationToken)
    {
        Log.OrderReceived(_logger, context.Message.OrderId, context.Message.CustomerName, context.Message.Total);
        return Task.CompletedTask;
    }

    private static class Log
    {
        private static readonly Action<ILogger, Guid, string, decimal, Exception?> _orderReceived =
            LoggerMessage.Define<Guid, string, decimal>(
                LogLevel.Information,
                new EventId(1, "OrderReceived"),
                "Order {OrderId} from {CustomerName} for {Total:C} — processed with Inbox dedup");

        internal static void OrderReceived(ILogger logger, Guid orderId, string customerName, decimal total)
            => _orderReceived(logger, orderId, customerName, total, null);
    }
}