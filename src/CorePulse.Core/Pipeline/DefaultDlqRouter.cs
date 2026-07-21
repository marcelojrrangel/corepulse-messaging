using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Diagnostics;
using Microsoft.Extensions.Logging;

namespace CorePulse.Pipeline
{
    /// <summary>
    /// Roteador DLQ default — loga a exceção e delega para o broker DLX (RabbitMQ)
    /// ou simplesmente descarta (InMemory). Para cenários que precisam de roteamento
    /// explícito, implemente <see cref="IDlqRouter"/> customizado.
    /// </summary>
    public sealed class DefaultDlqRouter : IDlqRouter
    {
        private readonly ILogger<DefaultDlqRouter> _logger;

        public DefaultDlqRouter(ILogger<DefaultDlqRouter> logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public Task RouteToDlqAsync<T>(IConsumeContext<T> context, Exception exception, CancellationToken cancellationToken)
            where T : Message
        {
            var endpointName = context.Endpoint?.Name ?? "unknown";
            _logger.LogWarning(
                exception,
                "Message {MessageId} routed to DLQ from endpoint '{Endpoint}'. " +
                "Broker-level DLX (x-dead-letter-exchange) will handle actual routing.",
                context.MessageId, endpointName);

            CorePulseDiagnostics.DlqCount.Add(1,
                new KeyValuePair<string, object?>("messaging.destination.name", endpointName),
                new KeyValuePair<string, object?>("messaging.dlq.reason", exception.GetType().Name));

            return Task.CompletedTask;
        }
    }
}
