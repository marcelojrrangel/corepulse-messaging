using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Serialization;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace CorePulse.Transports.RabbitMQ;

internal sealed class RabbitMqCapabilities : TransportCapabilities
{
    public override bool SupportsPublisherConfirms => true;
    public override bool SupportsPubSub => true;
    public override bool SupportsTransactions => true;
    public override long MaxMessageSizeBytes => 512 * 1024 * 1024; // 512 MB (RabbitMQ limit)
}

public sealed class RabbitMqTransport : ITransport, IAsyncDisposable
{
    public string Name => "rabbitmq";
    public ITransportCapabilities Capabilities { get; } = new RabbitMqCapabilities();

    private readonly RabbitMqConnectionManager _connectionManager;
    private readonly RabbitMqOptions _options;
    private readonly NamingConvention _naming;
    private readonly ISerializer _serializer;
    private readonly ILogger<RabbitMqTransport> _logger;
    private readonly ILoggerFactory _loggerFactory;

    private IConnection? _connection;
    private IProducer? _cachedProducer;
    private bool _started;

    public RabbitMqTransport(
        RabbitMqConnectionManager connectionManager,
        RabbitMqOptions options,
        NamingConvention naming,
        ISerializer serializer,
        ILogger<RabbitMqTransport> logger,
        ILoggerFactory loggerFactory)
    {
        _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _naming = naming ?? throw new ArgumentNullException(nameof(naming));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _connection = await _connectionManager.GetConnectionAsync(cancellationToken);
        _started = true;
        _logger.LogInformation("RabbitMQ transport started");
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        _started = false;

        if (_connection is not null)
        {
            try
            {
                await _connection.CloseAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error closing RabbitMQ connection during stop");
            }
        }
    }

    public Task<IProducer> CreateProducerAsync(CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        if (_cachedProducer is null)
        {
            var producerLogger = _loggerFactory.CreateLogger<RabbitMqProducer>();
            _cachedProducer = new RabbitMqProducer(_connection!, _options, _naming, _serializer, producerLogger);
        }
        return Task.FromResult(_cachedProducer);
    }

    public Task<IConsumerChannel> CreateConsumerAsync(EndpointSpec endpoint, CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        var consumerLogger = _loggerFactory.CreateLogger<RabbitMqConsumerChannel>();
        var consumer = new RabbitMqConsumerChannel(_connection!, endpoint, _options, _naming, consumerLogger);
        return Task.FromResult<IConsumerChannel>(consumer);
    }

    public Task<ITopologyPlanner> CreateTopologyPlannerAsync(CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        var planner = new RabbitMqTopologyPlanner(_connection!, _naming);
        return Task.FromResult<ITopologyPlanner>(planner);
    }

    private void EnsureStarted()
    {
        if (!_started)
            throw new InvalidOperationException("Transport has not been started. Call StartAsync first.");
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }
}
