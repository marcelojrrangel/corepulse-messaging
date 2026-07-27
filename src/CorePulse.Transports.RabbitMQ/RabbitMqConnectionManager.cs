using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CorePulse.Transports.RabbitMQ;

public sealed class RabbitMqConnectionManager : IAsyncDisposable
{
    private readonly RabbitMqOptions _options;
    private readonly ILogger<RabbitMqConnectionManager> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqConnectionManager(RabbitMqOptions options, ILogger<RabbitMqConnectionManager> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_connection is { IsOpen: true })
            return _connection;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
                return _connection;

            _connection = await CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IConnection> CreateConnectionAsync(CancellationToken cancellationToken)
    {
        var firstHost = _options.Connections.FirstOrDefault()?.Host ?? "localhost";
        var validationError = _options.ValidateForEndpoint(firstHost);
        if (validationError is not null)
        {
            throw new InvalidOperationException(
                $"RabbitMQ credential validation failed: {validationError}");
        }

        var factory = new ConnectionFactory
        {
            UserName = _options.Username,
            Password = _options.Password,
            VirtualHost = _options.VirtualHost,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(_options.AutomaticRecoveryIntervalSeconds),
            RequestedConnectionTimeout = TimeSpan.FromSeconds(_options.ConnectionTimeoutSeconds),
            TopologyRecoveryEnabled = true,
        };

        if (_options.Tls is { Enabled: true })
        {
            factory.Ssl.Enabled = true;
            factory.Ssl.ServerName = _options.Tls.ServerName ?? _options.Connections.First().Host;
            factory.Ssl.CertPath = _options.Tls.CertPath;
            factory.Ssl.CertPassphrase = _options.Tls.CertPassphrase;
        }

        var endpoints = _options.Connections
            .Select(c => new AmqpTcpEndpoint(c.Host, c.Port))
            .ToList();

        var connectionName = $"corepulse-{Environment.MachineName}";

        _logger.LogInformation("Connecting to RabbitMQ: {Hosts}", string.Join(",", endpoints.Select(e => $"{e.HostName}:{e.Port}")));

        var connection = await factory.CreateConnectionAsync(
            endpoints: endpoints,
            clientProvidedName: connectionName);

        connection.ConnectionBlockedAsync += OnConnectionBlockedAsync;
        connection.ConnectionUnblockedAsync += OnConnectionUnblockedAsync;

        return connection;
    }

    private Task OnConnectionBlockedAsync(object sender, ConnectionBlockedEventArgs args)
    {
        _logger.LogWarning("RabbitMQ connection blocked: {Reason}", args.Reason);
        return Task.CompletedTask;
    }

    private Task OnConnectionUnblockedAsync(object sender, AsyncEventArgs args)
    {
        _logger.LogInformation("RabbitMQ connection unblocked");
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            try
            {
                await _connection.CloseAsync();
                await _connection.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error disposing RabbitMQ connection");
            }
            _connection = null;
        }
    }
}
