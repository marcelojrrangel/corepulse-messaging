using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using CorePulse.Events;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;
using CKafkaHeaders = Confluent.Kafka.Headers;

namespace CorePulse.Transports.Kafka
{
    public sealed class KafkaConsumerChannel : IConsumerChannel, IAsyncDisposable
    {
        public EndpointSpec Endpoint { get; }
        public AsyncEvent<DeliveredMessage> OnMessage { get; } = new();

        private readonly IConsumer<Ignore, byte[]> _consumer;
        private readonly string _topic;
        private readonly ILogger<KafkaConsumerChannel> _logger;
        private bool _running;
        private Task? _consumeLoop;
        private CancellationTokenSource? _cts;

        private readonly KafkaOptions _options;
        private readonly KafkaConnectionManager _connectionManager;

        public KafkaConsumerChannel(
            KafkaConnectionManager connectionManager,
            EndpointSpec endpoint,
            NamingConvention naming,
            KafkaOptions options,
            ILogger<KafkaConsumerChannel> logger)
        {
            _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _topic = naming.TopicName(endpoint.Name);

            var consumerConfig = connectionManager.CreateConsumerConfig(options.ConsumerGroupId);
            _consumer = new ConsumerBuilder<Ignore, byte[]>(consumerConfig).Build();
        }

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            if (_running) return;
            await EnsureTopicAsync(cancellationToken);
            _consumer.Subscribe(_topic);
            _running = true;
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _consumeLoop = Task.Run(() => ConsumeLoopAsync(_cts.Token), cancellationToken);
        }

        private async Task EnsureTopicAsync(CancellationToken ct)
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    using var admin = _connectionManager.CreateAdminClient();
                    await admin.CreateTopicsAsync(new[]
                    {
                        new TopicSpecification
                        {
                            Name = _topic,
                            NumPartitions = _options.TopicNumPartitions ?? 1,
                            ReplicationFactor = _options.TopicReplicationFactor ?? 1,
                        }
                    }, new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });
                    _logger.LogInformation("Created/verified topic {Topic}", _topic);
                    return;
                }
                catch (CreateTopicsException ex) when (ex.Results.Any(r => r.Error.Code == ErrorCode.TopicAlreadyExists))
                {
                    _logger.LogDebug("Topic {Topic} already exists", _topic);
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to create topic {Topic}, attempt {Attempt}/5", _topic, attempt + 1);
                    await Task.Delay(TimeSpan.FromSeconds(2), ct);
                }
            }
        }

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            _running = false;
            _cts?.Cancel();
            if (_consumeLoop is not null)
            {
                try { await _consumeLoop; } catch (OperationCanceledException) { }
            }
            try { _consumer.Close(); } catch { }
        }

        public async Task AcknowledgeAsync(DeliveryTag tag, CancellationToken cancellationToken = default)
        {
            if (tag.Sequence.HasValue)
            {
                _consumer.Commit();
                _logger.LogDebug("Committed offset for tag {Tag}", tag.Value);
            }
            await Task.CompletedTask;
        }

        public async Task NackAsync(DeliveryTag tag, bool requeue, string? reason = null, CancellationToken cancellationToken = default)
        {
            if (!requeue)
            {
                _logger.LogWarning("Nacking (DLQ) delivery {Tag}: {Reason}", tag.Value, reason);
            }
            await Task.CompletedTask;
        }

        public Task DeliverOnceAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        private async Task ConsumeLoopAsync(CancellationToken ct)
        {
            var retryDelay = TimeSpan.FromSeconds(5);
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var result = _consumer.Consume(ct);
                    if (result is null) continue;

                    var headers = FromKafkaHeaders(result.Message.Headers);
                    var tag = new DeliveryTag(
                        $"{result.Topic}:{result.Partition.Value}:{result.Offset.Value}",
                        result.Offset.Value);

                    var endpoint = new EndpointSpec
                    {
                        Name = result.Topic,
                        Kind = EndpointKind.Event,
                        Persistent = true
                    };

                    var delivered = new DeliveredMessage(
                        body: result.Message.Value,
                        headers: headers,
                        tag: tag,
                        endpoint: endpoint);

                    await OnMessage.InvokeAsync(delivered);
                    retryDelay = TimeSpan.FromSeconds(1);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (ConsumeException ex)
                {
                    _logger.LogError(ex, "Kafka consume error on topic {Topic}, retrying in {Delay}s", _topic, retryDelay.TotalSeconds);
                    try { await Task.Delay(retryDelay, ct); } catch { break; }
                }
            }
        }

        private static CorePulse.Primitives.Headers FromKafkaHeaders(CKafkaHeaders? kafkaHeaders)
        {
            if (kafkaHeaders is null || kafkaHeaders.Count == 0)
                return CorePulse.Primitives.Headers.Empty;

            var builder = new CorePulse.Primitives.HeadersBuilder();
            foreach (var header in kafkaHeaders)
            {
                var val = header.GetValueBytes();
                if (val is not null)
                    builder.Add(header.Key, Encoding.UTF8.GetString(val));
            }
            return builder.Build();
        }

        public void Dispose()
        {
            _consumer?.Dispose();
            _cts?.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
            Dispose();
        }
    }
}
