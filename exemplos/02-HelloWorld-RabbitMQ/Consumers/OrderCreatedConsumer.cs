using System;
using CorePulse.Context;
using CorePulse.Consumers;
using CorePulse.Samples.HelloWorldRabbitMQ.Messages;
using Microsoft.Extensions.Logging;

namespace CorePulse.Samples.HelloWorldRabbitMQ.Consumers;

public sealed class OrderCreatedConsumer : IConsumer<OrderCreated>
{
    private readonly ILogger<OrderCreatedConsumer> _logger;
    private readonly MessageCounter _counter;

    public OrderCreatedConsumer(ILogger<OrderCreatedConsumer> logger, MessageCounter counter)
    {
        _logger = logger;
        _counter = counter;
    }

    public Task Consume(IConsumeContext<OrderCreated> context, CancellationToken cancellationToken)
    {
        _counter.IncrementConsumed();
        Log.OrderReceived(_logger, context.Message.OrderId, context.Message.CustomerName, context.Message.Total);
        return Task.CompletedTask;
    }

    private static class Log
    {
        private static readonly Action<ILogger, Guid, string, decimal, Exception?> _orderReceived =
            LoggerMessage.Define<Guid, string, decimal>(
                LogLevel.Information,
                new EventId(1, "OrderReceived"),
                "Order {OrderId} from {CustomerName} for {Total:C} received via RabbitMQ");

        internal static void OrderReceived(ILogger logger, Guid orderId, string customerName, decimal total)
            => _orderReceived(logger, orderId, customerName, total, null);
    }
}
