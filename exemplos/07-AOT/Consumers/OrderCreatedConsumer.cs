using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Consumers;
using CorePulse.Samples.Aot.Messages;
using Microsoft.Extensions.Logging;

namespace CorePulse.Samples.Aot.Consumers;

public sealed class OrderCreatedConsumer : IConsumer<OrderCreated>
{
    private readonly ILogger<OrderCreatedConsumer> _logger;

    public OrderCreatedConsumer(ILogger<OrderCreatedConsumer> logger)
    {
        _logger = logger;
    }

    public Task Consume(IConsumeContext<OrderCreated> context, CancellationToken cancellationToken)
    {
        Log.OrderReceived(_logger, context.Message.OrderId);
        return Task.CompletedTask;
    }

    private static class Log
    {
        private static readonly Action<ILogger, Guid, Exception?> _orderReceived =
            LoggerMessage.Define<Guid>(
                LogLevel.Information,
                new EventId(1, "OrderReceived"),
                "Order {OrderId} from AOT consumer");

        internal static void OrderReceived(ILogger logger, Guid orderId)
            => _orderReceived(logger, orderId, null);
    }
}