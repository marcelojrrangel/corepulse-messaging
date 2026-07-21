using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Exceptions;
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

        // Verifica se a exchange já existe via ExchangeDeclarePassive para detectar mismatch de tipo
        bool exists;
        try
        {
            await channel.ExchangeDeclarePassiveAsync(exchangeName, cancellationToken);
            exists = true;
        }
        catch (OperationInterruptedException)
        {
            exists = false;
        }

        if (exists)
        {
            // Tenta declarar — se o tipo for diferente, o broker rejeita com OperationInterruptedException
            try
            {
                var durable = spec.Persistent && !spec.Temporary;
                var autoDelete = spec.Temporary;

                await channel.ExchangeDeclareAsync(
                    exchange: exchangeName,
                    type: exchangeType,
                    durable: durable,
                    autoDelete: autoDelete,
                    cancellationToken: cancellationToken);
            }
            catch (OperationInterruptedException ex)
            {
                throw new TopologyConflictException(
                    exchangeName,
                    $"Exchange '{exchangeName}' already exists with a different type. Expected '{exchangeType}'.",
                    ex);
            }
        }
        else
        {
            var durable = spec.Persistent && !spec.Temporary;
            var autoDelete = spec.Temporary;

            await channel.ExchangeDeclareAsync(
                exchange: exchangeName,
                type: exchangeType,
                durable: durable,
                autoDelete: autoDelete,
                cancellationToken: cancellationToken);
        }

        var consumerId = "default";
        var queueName = _naming.QueueName(spec.Name, consumerId);
        var dlxName = _naming.DlqExchangeName(spec.Name, consumerId);

        var args = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = dlxName
        };

        await channel.QueueDeclareAsync(
            queue: queueName,
            durable: spec.Persistent && !spec.Temporary,
            exclusive: false,
            autoDelete: spec.Temporary,
            arguments: args,
            cancellationToken: cancellationToken);

        var routingKey = spec.Kind is EndpointKind.Event ? $"{exchangeName}.#" : exchangeName;
        await channel.QueueBindAsync(
            queue: queueName,
            exchange: exchangeName,
            routingKey: routingKey,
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
        var consumerId = "default";
        var queueName = _naming.QueueName(spec.Name, consumerId);

        await using var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeleteAsync(queueName, cancellationToken: cancellationToken);
        await channel.ExchangeDeleteAsync(exchangeName, cancellationToken: cancellationToken);

        if (includeDlq)
        {
            var dlxName = _naming.DlqExchangeName(spec.Name, consumerId);
            var dlqQueueName = _naming.DlqQueueName(spec.Name, consumerId);

            await channel.QueueDeleteAsync(dlqQueueName, cancellationToken: cancellationToken);
            await channel.ExchangeDeleteAsync(dlxName, cancellationToken: cancellationToken);
        }
    }
}
