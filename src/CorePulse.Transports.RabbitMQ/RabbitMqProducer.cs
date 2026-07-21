using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Exceptions;
using CorePulse.Primitives;
using CorePulse.Serialization;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CorePulse.Transports.RabbitMQ;

public sealed class RabbitMqProducer : IProducer, IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly RabbitMqOptions _options;
    private readonly NamingConvention _naming;
    private readonly ISerializer _serializer;
    private readonly ILogger<RabbitMqProducer> _logger;
    private IChannel? _channel;

    public RabbitMqProducer(IConnection connection, RabbitMqOptions options, NamingConvention naming, ISerializer serializer, ILogger<RabbitMqProducer> logger)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _naming = naming ?? throw new ArgumentNullException(nameof(naming));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken cancellationToken)
        where TEvent : Message, IEvent
    {
        var channel = await GetChannelAsync(cancellationToken);
        var exchange = _naming.ExchangeName(context.Destination.Name);
        var routingKey = context.Destination.Name;

        var body = _serializer.Serialize(context.Message);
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

        var body = _serializer.Serialize(context.Message);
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

    public async Task<DeliveryReceipt> PublishRawAsync(Type messageType, byte[] payload, CorePulse.Primitives.Headers headers, EndpointSpec destination, CancellationToken cancellationToken)
    {
        var channel = await GetChannelAsync(cancellationToken);
        var exchange = _naming.ExchangeName(destination.Name);
        var routingKey = destination.Name;

        var messageId = headers.GetOrNull(HeaderNames.MessageId) ?? Guid.NewGuid().ToString();
        var correlationId = headers.GetOrNull(HeaderNames.CorrelationId) ?? Guid.NewGuid().ToString();

        var props = new BasicProperties
        {
            ContentType = "application/json",
            Type = messageType.FullName,
            MessageId = messageId,
            Persistent = true,
            Headers = new Dictionary<string, object?>
            {
                ["x-correlation-id"] = correlationId,
                ["x-message-type"] = messageType.FullName,
            }
        };

        foreach (var headerKey in headers.Keys)
        {
            var val = headers.GetOrNull(headerKey);
            if (val is not null)
                props.Headers[headerKey] = val;
        }

        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: _options.Mandatory,
            basicProperties: props,
            body: payload,
            cancellationToken: cancellationToken);

        var tag = new DeliveryTag($"{exchange}:{routingKey}:{messageId}");
        return new DeliveryReceipt(tag, confirmed: true);
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        // Cria o canal com publisher confirms ativos via CreateChannelOptions (RMQ 7.x API)
        var channelOpts = new CreateChannelOptions(
            publisherConfirmationsEnabled: _options.PublisherConfirms,
            publisherConfirmationTrackingEnabled: _options.PublisherConfirms);

        _channel = await _connection.CreateChannelAsync(channelOpts, cancellationToken);

        // Handler para BasicReturn (mandatory sem rota)
        _channel.BasicReturnAsync += OnBasicReturnAsync;

        return _channel;
    }

    private Task OnBasicReturnAsync(object sender, BasicReturnEventArgs args)
    {
        // BasicReturn é assíncrono no protocolo AMQP — o broker envia após BasicPublishAsync
        // ter retornado. Logamos o erro em vez de lançar exceção, que não propagaria.
        _logger.LogError(
            "BasicReturn: exchange={Exchange}, routingKey={RoutingKey}, reply={ReplyCode} {ReplyText}",
            args.Exchange, args.RoutingKey, args.ReplyCode, args.ReplyText);

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            try
            {
                _channel.BasicReturnAsync -= OnBasicReturnAsync;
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
