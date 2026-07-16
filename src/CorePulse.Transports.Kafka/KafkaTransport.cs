using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Serialization;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;

namespace CorePulse.Transports.Kafka
{
    public sealed class KafkaTransport : ITransport, IDisposable
    {
        public string Name => "kafka";
        public ITransportCapabilities Capabilities { get; } = new KafkaCapabilities();

        private readonly KafkaConnectionManager _connectionManager;
        private readonly ISerializer _serializer;
        private readonly NamingConvention _naming;
        private readonly KafkaOptions _options;
        private readonly ILogger<KafkaTransport> _logger;
        private readonly ILoggerFactory _loggerFactory;
        private IProducer? _producer;

        public KafkaTransport(
            KafkaConnectionManager connectionManager,
            ISerializer serializer,
            NamingConvention naming,
            KafkaOptions options,
            ILogger<KafkaTransport> logger,
            ILoggerFactory loggerFactory)
        {
            _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _naming = naming ?? throw new ArgumentNullException(nameof(naming));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        }

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Kafka transport started (bootstrap={Bootstrap})", _options.BootstrapServers);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Kafka transport stopped");
            return Task.CompletedTask;
        }

        public Task<IProducer> CreateProducerAsync(CancellationToken cancellationToken = default)
        {
            if (_producer is null)
            {
                _producer = new KafkaProducer(_connectionManager, _serializer, _naming, _loggerFactory.CreateLogger<KafkaProducer>());
            }
            return Task.FromResult(_producer);
        }

        public Task<IConsumerChannel> CreateConsumerAsync(EndpointSpec endpoint, CancellationToken cancellationToken = default)
        {
            var channel = new KafkaConsumerChannel(_connectionManager, endpoint, _naming, _options, _loggerFactory.CreateLogger<KafkaConsumerChannel>());
            return Task.FromResult<IConsumerChannel>(channel);
        }

        public Task<ITopologyPlanner> CreateTopologyPlannerAsync(CancellationToken cancellationToken = default)
        {
            var planner = new KafkaTopologyPlanner(_connectionManager, _naming, _options, _loggerFactory.CreateLogger<KafkaTopologyPlanner>());
            return Task.FromResult<ITopologyPlanner>(planner);
        }

        public void Dispose()
        {
            (_producer as IDisposable)?.Dispose();
        }
    }

    internal sealed class KafkaCapabilities : TransportCapabilities
    {
        public override bool SupportsPublisherConfirms => true;
        public override bool SupportsPubSub => true;
        public override long MaxMessageSizeBytes => 1_048_576;
    }
}
