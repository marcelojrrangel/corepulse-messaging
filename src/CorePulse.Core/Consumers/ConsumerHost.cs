using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Diagnostics;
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

        private static readonly ConcurrentDictionary<Type, ConsumerReflectionCache> ReflectionCache = new();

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
                await channel.StartAsync(stoppingToken);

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
                var bodyBytes = delivered.Body is byte[] arr
                    ? arr
                    : ToByteArray(delivered.Body);
                var message = _serializer.Deserialize(bodyBytes, messageType);
                if (message is null) return;

                var messageId = Guid.TryParse(
                    delivered.Headers.GetOrNull(HeaderNames.MessageId), out var parsedMid)
                    ? MessageId.FromGuid(parsedMid) : MessageId.NewGuid();
                var correlationId = Guid.TryParse(
                    delivered.Headers.GetOrNull(HeaderNames.CorrelationId), out var parsedCid)
                    ? CorrelationId.FromGuid(parsedCid) : CorrelationId.New();

                using var scope = _scopeFactory.CreateScope();
                var cache = ReflectionCache.GetOrAdd(messageType, t => new ConsumerReflectionCache(t));
                var consumer = scope.ServiceProvider.GetRequiredService(cache.ConsumerInterfaceType);

                var context = Activator.CreateInstance(cache.ContextType, new object?[]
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
                    var pipeline = cache.GetPipelineMethod?.Invoke(_pipelineFactory, null);
                    if (cache.SendAsyncMethod is not null)
                        await (Task)cache.SendAsyncMethod.Invoke(pipeline, new object?[] { context, stoppingToken })!;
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

                    if (cache.ConsumeMethod is not null)
                    {
                        await (Task)cache.ConsumeMethod.Invoke(consumer, new object?[] { context, stoppingToken })!;
                    }

                    if (_inboxStorage is not null)
                    {
                        var endpointName = delivered.Endpoint.Name;
                        var msgIdStr = messageId.ToString();
                        await _inboxStorage.MarkHandledAsync(msgIdStr, endpointName, cancellationToken: stoppingToken);
                    }
                }

                var isSettled = (bool)cache.ContextType.GetProperty("IsSettled")!.GetValue(context)!;
                if (isSettled)
                {
                    using var ackActivity = CorePulseDiagnostics.Messaging.StartActivity($"{delivered.Endpoint.Name} settle");
                    ackActivity?.SetTag("messaging.settlement.kind", "ack");
                    ackActivity?.SetTag("messaging.destination.name", delivered.Endpoint.Name);
                    ackActivity?.SetTag("messaging.message.id", messageId.ToString());

                    await channel.AcknowledgeAsync(delivered.Tag, stoppingToken);
                    _processed(_logger, messageType.Name, delivered.Endpoint.Name, null);
                }
                else
                {
                    using var nackActivity = CorePulseDiagnostics.Messaging.StartActivity($"{delivered.Endpoint.Name} settle");
                    nackActivity?.SetTag("messaging.settlement.kind", "nack");
                    nackActivity?.SetTag("messaging.destination.name", delivered.Endpoint.Name);
                    nackActivity?.SetTag("messaging.message.id", messageId.ToString());

                    await channel.NackAsync(delivered.Tag, requeue: false, reason: "Consumer negated message", cancellationToken: stoppingToken);
                }
            }
            catch (Exception ex)
            {
                var attempt = delivered.RedeliveryCount + 1;

                if (attempt < _maxDeliveryAttempts)
                {
                    _retrying(_logger, messageType.Name, delivered.Endpoint.Name, attempt, ex);
                    using var retryActivity = CorePulseDiagnostics.Messaging.StartActivity($"{delivered.Endpoint.Name} settle");
                    retryActivity?.SetTag("messaging.settlement.kind", "nack");
                    retryActivity?.SetTag("messaging.destination.name", delivered.Endpoint.Name);
                    retryActivity?.SetTag("messaging.message.id", delivered.Tag.Value);
                    retryActivity?.SetTag("messaging.retry.attempt", attempt);

                    await channel.NackAsync(delivered.Tag, requeue: true,
                        reason: ExceptionSanitizer.ToSafeReason(ex), cancellationToken: stoppingToken);
                }
                else
                {
                    _dead(_logger, messageType.Name, delivered.Endpoint.Name, ex);
                    using var deadActivity = CorePulseDiagnostics.Messaging.StartActivity($"{delivered.Endpoint.Name} settle");
                    deadActivity?.SetTag("messaging.settlement.kind", "nack");
                    deadActivity?.SetTag("messaging.destination.name", delivered.Endpoint.Name);
                    deadActivity?.SetTag("messaging.message.id", delivered.Tag.Value);
                    deadActivity?.SetTag("messaging.dlq.reason", ex.GetType().Name);

                    await channel.NackAsync(delivered.Tag, requeue: false,
                        reason: $"Max attempts ({_maxDeliveryAttempts}) exceeded: {ExceptionSanitizer.ToSafeReason(ex)}",
                        cancellationToken: stoppingToken);
                }
            }
        }

        private static byte[] ToByteArray(IReadOnlyList<byte> source)
        {
            var count = source.Count;
            var result = new byte[count];
            for (var i = 0; i < count; i++)
                result[i] = source[i];
            return result;
        }

        private sealed record ConsumerReflectionCache(Type MessageType)
        {
            public Type ConsumerInterfaceType { get; } = typeof(IConsumer<>).MakeGenericType(MessageType);
            public Type ContextType { get; } = typeof(ConsumeContext<>).MakeGenericType(MessageType);
            public MethodInfo? ConsumeMethod { get; } = typeof(IConsumer<>).MakeGenericType(MessageType)
                .GetMethod("Consume", new[] { typeof(IConsumeContext<>).MakeGenericType(MessageType), typeof(CancellationToken) });

            public MethodInfo? GetPipelineMethod { get; } = typeof(ConsumePipelineFactory)
                .GetMethod("GetOrCreate")?.MakeGenericMethod(MessageType);
            public MethodInfo? SendAsyncMethod { get; } = typeof(Pipeline<>)
                .MakeGenericType(typeof(IConsumeContext<>).MakeGenericType(MessageType))
                .GetMethod("SendAsync", new[] { typeof(IConsumeContext<>).MakeGenericType(MessageType), typeof(CancellationToken) });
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
