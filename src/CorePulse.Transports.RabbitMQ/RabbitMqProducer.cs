using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace CorePulse.Transports.RabbitMQ;

public sealed class RabbitMqProducer : IProducer, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly IConnection _connection;
    private readonly RabbitMqOptions _options;
    private readonly NamingConvention _naming;
    private readonly ILogger<RabbitMqProducer> _logger;
    private IChannel? _channel;

    public RabbitMqProducer(IConnection connection, RabbitMqOptions options, NamingConvention naming, ILogger<RabbitMqProducer> logger)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _naming = naming ?? throw new ArgumentNullException(nameof(naming));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken cancellationToken)
        where TEvent : Message, IEvent
    {
        var channel = await GetChannelAsync(cancellationToken);
        var exchange = _naming.ExchangeName(context.Destination.Name);
        var routingKey = context.Destination.Name;

        var body = Serialize(context.Message);
        var props = new BasicProperties
        {
            ContentType = "application/json",
            Type = typeof(TEvent).FullName,
            MessageId = context.MessageId.ToString(),
            Persistent = true,
            Headers = new Dictionary<string, object?>
            {
                ["x-correlation-id"] = context.CorrelationId.ToString(),
                ["x-message-type"] = typeof(TEvent).FullName,
            }
        };

        foreach (var headerKey in context.Headers.Keys)
        {
            var val = context.Headers.GetOrNull(headerKey);
            if (val is not null)
                props.Headers[headerKey] = val;
        }

        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: _options.Mandatory,
            basicProperties: props,
            body: body,
            cancellationToken: cancellationToken);

        var tag = new DeliveryTag($"{exchange}:{routingKey}:{context.MessageId}");
        return new DeliveryReceipt(tag, confirmed: true);
    }

    public async Task<DeliveryReceipt> SendAsync<TCommand>(ISendContext<TCommand> context, CancellationToken cancellationToken)
        where TCommand : Message, ICommand
    {
        var channel = await GetChannelAsync(cancellationToken);
        var exchange = _naming.ExchangeName(context.Destination.Name);
        var routingKey = context.Destination.Name;

        var body = Serialize(context.Message);
        var props = new BasicProperties
        {
            ContentType = "application/json",
            Type = typeof(TCommand).FullName,
            MessageId = context.MessageId.ToString(),
            Persistent = true,
            Headers = new Dictionary<string, object?>
            {
                ["x-correlation-id"] = context.CorrelationId.ToString(),
                ["x-message-type"] = typeof(TCommand).FullName,
            }
        };

        foreach (var headerKey in context.Headers.Keys)
        {
            var val = context.Headers.GetOrNull(headerKey);
            if (val is not null)
                props.Headers[headerKey] = val;
        }

        if (context.ReplyTo is not null)
        {
            props.ReplyTo = _naming.ExchangeName(context.ReplyTo.Name);
        }

        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: _options.Mandatory,
            basicProperties: props,
            body: body,
            cancellationToken: cancellationToken);

        var tag = new DeliveryTag($"{exchange}:{routingKey}:{context.MessageId}");
        return new DeliveryReceipt(tag, confirmed: true);
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        return _channel;
    }

    private static ReadOnlyMemory<byte> Serialize<T>(T message) where T : Message
    {
        return JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            try
            {
                await _channel.CloseAsync();
                await _channel.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error disposing producer channel");
            }
            _channel = null;
        }
    }
}
