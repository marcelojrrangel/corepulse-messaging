using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CorePulse.Consumers
{
    public sealed class ConsumerHost : BackgroundService
    {
        private static readonly Action<ILogger, string, string, string, Exception?> _listening =
            LoggerMessage.Define<string, string, string>(
                LogLevel.Information, 0,
                "ConsumerHost listening on endpoint {Endpoint} -> {MessageType} handled by {ConsumerType}");

        private static readonly Action<ILogger, int, Exception?> _started =
            LoggerMessage.Define<int>(
                LogLevel.Information, 0,
                "ConsumerHost started with {Count} consumer(s)");

        private static readonly Action<ILogger, string, string, Exception?> _processed =
            LoggerMessage.Define<string, string>(
                LogLevel.Information, 0,
                "ConsumerHost: processed {MessageType} on {Endpoint}");

        private static readonly Action<ILogger, string, string, Exception?> _failed =
            LoggerMessage.Define<string, string>(
                LogLevel.Error, 0,
                "ConsumerHost: failed to process {MessageType} on {Endpoint}");

        private static readonly Action<ILogger, Exception?> _stopping =
            LoggerMessage.Define(
                LogLevel.Information, 0,
                "ConsumerHost stopping");

        private readonly ITransport _transport;
        private readonly ConsumerRegistry _registry;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ConsumerHost> _logger;
        private readonly List<IConsumerChannel> _channels = new();

        public ConsumerHost(
            ITransport transport,
            ConsumerRegistry registry,
            IServiceScopeFactory scopeFactory,
            ILogger<ConsumerHost> logger)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var registrations = new List<KeyValuePair<string, ConsumerRegistration>>(_registry.GetAll());
            foreach (var (endpoint, reg) in registrations)
            {
                var spec = new EndpointSpec
                {
                    Name = endpoint,
                    Kind = EndpointKind.Event,
                    Persistent = true,
                };

                var channel = await _transport.CreateConsumerAsync(spec, stoppingToken);

                channel.OnMessage.AddHandler(delivered =>
                    HandleMessageAsync(delivered, reg.MessageType, channel, stoppingToken));

                _channels.Add(channel);
                _listening(_logger, endpoint, reg.MessageType.Name, reg.ConsumerType.Name, null);
            }

            _started(_logger, registrations.Count, null);

            while (!stoppingToken.IsCancellationRequested)
            {
                for (var i = 0; i < _channels.Count; i++)
                {
                    await _channels[i].DeliverOnceAsync(stoppingToken);
                }

                await Task.Delay(10, stoppingToken);
            }
        }

        private async Task HandleMessageAsync(
            DeliveredMessage delivered,
            Type messageType,
            IConsumerChannel channel,
            CancellationToken stoppingToken)
        {
            try
            {
                var message = Deserialize(delivered.Body, messageType);
                if (message is null) return;

                var messageId = Guid.TryParse(
                    delivered.Headers.GetOrNull(HeaderNames.MessageId), out var parsedMid)
                    ? MessageId.FromGuid(parsedMid) : MessageId.NewGuid();
                var correlationId = Guid.TryParse(
                    delivered.Headers.GetOrNull(HeaderNames.CorrelationId), out var parsedCid)
                    ? CorrelationId.FromGuid(parsedCid) : CorrelationId.New();

                using var scope = _scopeFactory.CreateScope();
                var consumerInterfaceType = typeof(IConsumer<>).MakeGenericType(messageType);
                var consumer = scope.ServiceProvider.GetRequiredService(consumerInterfaceType);

                var contextType = typeof(ConsumeContext<>).MakeGenericType(messageType);
                var context = Activator.CreateInstance(contextType, new object?[]
                {
                    message,
                    messageId,
                    correlationId,
                    delivered.Headers,
                    delivered.Endpoint,
                    delivered.ReceivedAt,
                    1,
                    delivered.RedeliveryCount,
                    stoppingToken
                })!;

                var consumeContextType = typeof(IConsumeContext<>).MakeGenericType(messageType);
                var consumeMethod = consumerInterfaceType.GetMethod("Consume",
                    new[] { consumeContextType, typeof(CancellationToken) });
                if (consumeMethod is not null)
                {
                    await (Task)consumeMethod.Invoke(consumer, new object?[] { context, stoppingToken })!;
                }

                await channel.AcknowledgeAsync(delivered.Tag, stoppingToken);
                _processed(_logger, messageType.Name, delivered.Endpoint.Name, null);
            }
            catch (Exception ex)
            {
                _failed(_logger, messageType.Name, delivered.Endpoint.Name, ex);
                await channel.NackAsync(delivered.Tag, requeue: true, reason: ex.Message, cancellationToken: stoppingToken);
            }
        }

        private static Message? Deserialize(IReadOnlyList<byte> body, Type messageType)
        {
            var json = Encoding.UTF8.GetString(body is byte[] arr ? arr : new List<byte>(body).ToArray());
            return (Message?)JsonSerializer.Deserialize(json, messageType);
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            _stopping(_logger, null);
            foreach (var ch in _channels)
            {
                await ch.StopAsync(cancellationToken);
                await ch.DisposeAsync();
            }
            _channels.Clear();
            await base.StopAsync(cancellationToken);
        }
    }
}
