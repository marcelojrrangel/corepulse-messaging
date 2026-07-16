using System;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;

namespace CorePulse.Transports.Kafka
{
    public sealed class KafkaConnectionManager : IDisposable
    {
        private readonly KafkaOptions _options;
        private readonly ILogger<KafkaConnectionManager> _logger;
        private readonly Lazy<IAdminClient> _adminClient;

        public KafkaConnectionManager(KafkaOptions options, ILogger<KafkaConnectionManager> logger)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _adminClient = new Lazy<IAdminClient>(() =>
            {
                var config = new AdminClientConfig { BootstrapServers = _options.BootstrapServers };
                return new AdminClientBuilder(config).Build();
            });
        }

        public IAdminClient AdminClient => _adminClient.Value;

        public ProducerConfig CreateProducerConfig()
        {
            return new ProducerConfig
            {
                BootstrapServers = _options.BootstrapServers,
                EnableIdempotence = _options.EnableIdempotence,
                Acks = (Acks)_options.Acks,
                MessageTimeoutMs = _options.MessageTimeoutMs,
                StatisticsIntervalMs = _options.StatisticsIntervalMs,
            };
        }

        public ConsumerConfig CreateConsumerConfig(string groupId)
        {
            return new ConsumerConfig
            {
                BootstrapServers = _options.BootstrapServers,
                GroupId = groupId,
                EnableAutoCommit = _options.EnableAutoCommit,
                AutoOffsetReset = (AutoOffsetReset)_options.AutoOffsetReset,
                MaxPollIntervalMs = _options.MaxPollIntervalMs,
                SessionTimeoutMs = _options.SessionTimeoutMs,
            };
        }

        public void Dispose()
        {
            if (_adminClient.IsValueCreated)
                _adminClient.Value.Dispose();
        }
    }
}
