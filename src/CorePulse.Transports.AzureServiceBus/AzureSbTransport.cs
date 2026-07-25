using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using CorePulse.Serialization;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;

namespace CorePulse.Transports.AzureServiceBus
{
    public sealed class AzureSbTransport : ITransport, IAsyncDisposable
    {
        public string Name => "azure-service-bus";
        public ITransportCapabilities Capabilities { get; } = new AzureSbCapabilities();

        private readonly ServiceBusClient _client;
        private readonly ServiceBusAdministrationClient _admin;
        private readonly ISerializer _serializer;
        private readonly NamingConvention _naming;
        private readonly AzureSbOptions _options;
        private readonly ILogger<AzureSbTransport> _logger;
        private readonly ILoggerFactory _loggerFactory;
        private AzureSbProducer? _cachedProducer;

        public AzureSbTransport(
            AzureSbOptions options,
            ISerializer serializer,
            NamingConvention naming,
            ILogger<AzureSbTransport> logger,
            ILoggerFactory loggerFactory)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _naming = naming ?? throw new ArgumentNullException(nameof(naming));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));

            if (string.IsNullOrWhiteSpace(_options.ConnectionString))
                throw new InvalidOperationException(
                    "AzureSbOptions.ConnectionString must be configured. Set it via appsettings.json, environment variable, or Key Vault.");

            _client = new ServiceBusClient(_options.ConnectionString);
            _admin = new ServiceBusAdministrationClient(_options.ConnectionString);
        }

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Azure Service Bus transport started");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Azure Service Bus transport stopped");
            return Task.CompletedTask;
        }

        public Task<IProducer> CreateProducerAsync(CancellationToken cancellationToken = default)
        {
            if (_cachedProducer is null)
                _cachedProducer = new AzureSbProducer(_client, _serializer, _naming, _loggerFactory.CreateLogger<AzureSbProducer>());
            return Task.FromResult<IProducer>(_cachedProducer);
        }

        public Task<IConsumerChannel> CreateConsumerAsync(EndpointSpec endpoint, CancellationToken cancellationToken = default)
        {
            var channel = new AzureSbConsumerChannel(_client, endpoint, _naming, _options, _loggerFactory.CreateLogger<AzureSbConsumerChannel>());
            return Task.FromResult<IConsumerChannel>(channel);
        }

        public Task<ITopologyPlanner> CreateTopologyPlannerAsync(CancellationToken cancellationToken = default)
        {
            var planner = new AzureSbTopologyPlanner(_admin, _naming, _options, _loggerFactory.CreateLogger<AzureSbTopologyPlanner>());
            return Task.FromResult<ITopologyPlanner>(planner);
        }

        public async ValueTask DisposeAsync()
        {
            await _client.DisposeAsync();
        }
    }

    internal sealed class AzureSbCapabilities : TransportCapabilities
    {
        public override bool SupportsPublisherConfirms => true;
        public override bool SupportsPubSub => true;
        public override long MaxMessageSizeBytes => 256 * 1024;
    }
}