using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Consumers;
using CorePulse.Samples.RequestReply.Messages;
using Microsoft.Extensions.Logging;

namespace CorePulse.Samples.RequestReply.Consumers;

public sealed class GetOrderPriceConsumer : IConsumer<GetOrderPrice>
{
    private readonly ILogger<GetOrderPriceConsumer> _logger;

    public GetOrderPriceConsumer(ILogger<GetOrderPriceConsumer> logger)
    {
        _logger = logger;
    }

    public Task Consume(IConsumeContext<GetOrderPrice> context, CancellationToken cancellationToken)
    {
        Log.PriceRequestReceived(_logger, context.Message.OrderId);
        return Task.CompletedTask;
    }

    private static class Log
    {
        private static readonly Action<ILogger, Guid, Exception?> _priceRequestReceived =
            LoggerMessage.Define<Guid>(
                LogLevel.Information,
                new EventId(1, "PriceRequestReceived"),
                "Received price request for order {OrderId}");

        internal static void PriceRequestReceived(ILogger logger, Guid orderId)
            => _priceRequestReceived(logger, orderId, null);
    }
}