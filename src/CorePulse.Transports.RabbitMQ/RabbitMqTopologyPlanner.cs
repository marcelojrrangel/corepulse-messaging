using System;
using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace CorePulse.Transports.RabbitMQ;

public sealed class RabbitMqTopologyPlanner : ITopologyPlanner
{
    private readonly IConnection _connection;
    private readonly NamingConvention _naming;

    public RabbitMqTopologyPlanner(IConnection connection, NamingConvention naming)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _naming = naming ?? throw new ArgumentNullException(nameof(naming));
    }

    public async Task DeclareEndpointAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
    {
        var exchangeName = _naming.ExchangeName(spec.Name);
        var exchangeType = spec.Kind switch
        {
            EndpointKind.Event => "topic",
            EndpointKind.Command => "direct",
            EndpointKind.Request => "direct",
            EndpointKind.Reply => "topic",
            _ => "topic"
        };

        await using var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        try
        {
            await channel.ExchangeDeclarePassiveAsync(exchangeName, cancellationToken);
        }
        catch (OperationInterruptedException ex) when (ex.ShutdownReason?.ReplyCode == 404)
        {
            // Exchange does not exist yet — safe to declare
        }

        var durable = spec.Persistent && !spec.Temporary;
        var autoDelete = spec.Temporary;

        await channel.ExchangeDeclareAsync(
            exchange: exchangeName,
            type: exchangeType,
            durable: durable,
            autoDelete: autoDelete,
            cancellationToken: cancellationToken);
    }

    public async Task DeclareDlqAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
    {
        var consumerId = "default";
        var dlxName = _naming.DlqExchangeName(spec.Name, consumerId);
        var dlqQueueName = _naming.DlqQueueName(spec.Name, consumerId);

        await using var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: dlxName,
            type: "direct",
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: dlqQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: dlqQueueName,
            exchange: dlxName,
            routingKey: dlqQueueName,
            cancellationToken: cancellationToken);
    }

    public async Task DeleteEndpointAsync(EndpointSpec spec, bool includeDlq = true, CancellationToken cancellationToken = default)
    {
        var exchangeName = _naming.ExchangeName(spec.Name);

        await using var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.ExchangeDeleteAsync(exchangeName, cancellationToken: cancellationToken);

        if (includeDlq)
        {
            var consumerId = "default";
            var dlxName = _naming.DlqExchangeName(spec.Name, consumerId);
            var dlqQueueName = _naming.DlqQueueName(spec.Name, consumerId);

            await channel.QueueDeleteAsync(dlqQueueName, cancellationToken: cancellationToken);
            await channel.ExchangeDeleteAsync(dlxName, cancellationToken: cancellationToken);
        }
    }
}
