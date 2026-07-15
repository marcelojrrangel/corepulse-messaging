using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Inbox;
using CorePulse.Pipeline;
using CorePulse.Primitives;
using CorePulse.Serialization;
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

        private static readonly Action<ILogger, string, string, int, Exception?> _retrying =
            LoggerMessage.Define<string, string, int>(
                LogLevel.Warning, 0,
                "ConsumerHost: retrying {MessageType} on {Endpoint} (attempt {Attempt})");

        private static readonly Action<ILogger, string, string, Exception?> _dead =
            LoggerMessage.Define<string, string>(
                LogLevel.Error, 0,
                "ConsumerHost: moved {MessageType} on {Endpoint} to DLQ (max attempts exceeded)");

        private static readonly Action<ILogger, Exception?> _stopping =
            LoggerMessage.Define(
                LogLevel.Information, 0,
                "ConsumerHost stopping");

        private readonly ITransport _transport;
        private readonly ConsumerRegistry _registry;
        private readonly ISerializer _serializer;
        private readonly IInboxStorage? _inboxStorage;
        private readonly ConsumePipelineFactory? _pipelineFactory;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ConsumerHost> _logger;
        private readonly List<IConsumerChannel> _channels = new();
        private readonly int _maxDeliveryAttempts;

        public ConsumerHost(
            ITransport transport,
            ConsumerRegistry registry,
            ISerializer serializer,
            IServiceScopeFactory scopeFactory,
            ILogger<ConsumerHost> logger,
            IInboxStorage? inboxStorage = null,
            ConsumePipelineFactory? pipelineFactory = null,
            int maxDeliveryAttempts = 3)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _inboxStorage = inboxStorage;
            _pipelineFactory = pipelineFactory;
            _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _maxDeliveryAttempts = maxDeliveryAttempts;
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
                var message = _serializer.Deserialize(
                    delivered.Body is byte[] arr ? arr : new List<byte>(delivered.Body).ToArray(),
                    messageType);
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
                    delivered.RedeliveryCount + 1,
                    delivered.RedeliveryCount,
                    stoppingToken
                })!;

                if (_pipelineFactory is not null)
                {
                    var pipelineType = typeof(Pipeline<>).MakeGenericType(contextType);
                    var getPipelineMethod = typeof(ConsumePipelineFactory).GetMethod("GetOrCreate")?.MakeGenericMethod(messageType);
                    var pipeline = getPipelineMethod?.Invoke(_pipelineFactory, null);
                    var sendAsyncMethod = pipelineType.GetMethod("SendAsync");
                    if (sendAsyncMethod is not null)
                        await (Task)sendAsyncMethod.Invoke(pipeline, new object?[] { context, stoppingToken })!;
                }
                else
                {
                    if (_inboxStorage is not null)
                    {
                        var endpointName = delivered.Endpoint.Name;
                        var msgIdStr = messageId.ToString();
                        if (await _inboxStorage.AlreadyHandledAsync(msgIdStr, endpointName, cancellationToken: stoppingToken))
                        {
                            await channel.AcknowledgeAsync(delivered.Tag, stoppingToken);
                            return;
                        }
                    }

                    var consumeContextType = typeof(IConsumeContext<>).MakeGenericType(messageType);
                    var consumeMethod = consumerInterfaceType.GetMethod("Consume",
                        new[] { consumeContextType, typeof(CancellationToken) });
                    if (consumeMethod is not null)
                    {
                        await (Task)consumeMethod.Invoke(consumer, new object?[] { context, stoppingToken })!;
                    }

                    if (_inboxStorage is not null)
                    {
                        var endpointName = delivered.Endpoint.Name;
                        var msgIdStr = messageId.ToString();
                        await _inboxStorage.MarkHandledAsync(msgIdStr, endpointName, cancellationToken: stoppingToken);
                    }
                }

                var isSettled = (bool)contextType.GetProperty("IsSettled")!.GetValue(context)!;
                if (isSettled)
                {
                    await channel.AcknowledgeAsync(delivered.Tag, stoppingToken);
                    _processed(_logger, messageType.Name, delivered.Endpoint.Name, null);
                }
                else
                {
                    await channel.NackAsync(delivered.Tag, requeue: false, reason: "Consumer negated message", cancellationToken: stoppingToken);
                }
            }
            catch (Exception ex)
            {
                var attempt = delivered.RedeliveryCount + 1;
                if (attempt < _maxDeliveryAttempts)
                {
                    _retrying(_logger, messageType.Name, delivered.Endpoint.Name, attempt, ex);
                    await channel.NackAsync(delivered.Tag, requeue: true,
                        reason: ex.Message, cancellationToken: stoppingToken);
                }
                else
                {
                    _dead(_logger, messageType.Name, delivered.Endpoint.Name, ex);
                    await channel.NackAsync(delivered.Tag, requeue: false,
                        reason: $"Max attempts ({_maxDeliveryAttempts}) exceeded: {ex.Message}",
                        cancellationToken: stoppingToken);
                }
            }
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
