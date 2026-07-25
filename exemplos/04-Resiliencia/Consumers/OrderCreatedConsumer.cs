using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Consumers;
using CorePulse.Pipeline;
using CorePulse.Samples.Resiliencia.Messages;
using Microsoft.Extensions.Logging;

namespace CorePulse.Samples.Resiliencia.Consumers;

/// <summary>
/// Consumer que falha deliberadamente quando ShouldFail=true.
/// Demonstra retry com backoff exponencial, circuit breaker e DLQ.
/// </summary>
public sealed class OrderCreatedConsumer : IConsumer<OrderCreated>
{
    private readonly ILogger<OrderCreatedConsumer> _logger;

    public OrderCreatedConsumer(ILogger<OrderCreatedConsumer> logger)
    {
        _logger = logger;
    }

    public Task Consume(IConsumeContext<OrderCreated> context, CancellationToken cancellationToken)
    {
        var msg = context.Message;

        if (msg.ShouldFail)
        {
            Log.AttemptFailed(_logger, msg.OrderId, context.GetRetryAttempt());
            throw new InvalidOperationException($"Simulated failure for order {msg.OrderId}");
        }

        Log.OrderProcessed(_logger, msg.OrderId, msg.CustomerName, msg.Total, context.GetRetryAttempt());
        return Task.CompletedTask;
    }

    private static class Log
    {
        private static readonly Action<ILogger, Guid, string, decimal, int, Exception?> _orderProcessed =
            LoggerMessage.Define<Guid, string, decimal, int>(
                LogLevel.Information,
                new EventId(1, "OrderProcessed"),
                "Order {OrderId} from {CustomerName} for {Total:C} processed (attempt {Attempt})");

        internal static void OrderProcessed(ILogger logger, Guid orderId, string customerName, decimal total, int attempt)
            => _orderProcessed(logger, orderId, customerName, total, attempt, null);

        private static readonly Action<ILogger, Guid, int, Exception?> _attemptFailed =
            LoggerMessage.Define<Guid, int>(
                LogLevel.Warning,
                new EventId(2, "AttemptFailed"),
                "Order {OrderId} failed on attempt {Attempt} — will retry or go to DLQ");

        internal static void AttemptFailed(ILogger logger, Guid orderId, int attempt)
            => _attemptFailed(logger, orderId, attempt, null);
    }
}