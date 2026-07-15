using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Events;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CorePulse.Transports.RabbitMQ;

public sealed class RabbitMqConsumerChannel : IConsumerChannel, IAsyncDisposable
{
    public EndpointSpec Endpoint { get; }
    public AsyncEvent<DeliveredMessage> OnMessage { get; } = new();

    private readonly IConnection _connection;
    private readonly RabbitMqOptions _options;
    private readonly NamingConvention _naming;
    private readonly ILogger<RabbitMqConsumerChannel> _logger;

    private IChannel? _channel;
    private string? _consumerTag;
    private bool _disposed;

    public RabbitMqConsumerChannel(
        IConnection connection,
        EndpointSpec endpoint,
        RabbitMqOptions options,
        NamingConvention naming,
        ILogger<RabbitMqConsumerChannel> logger)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _naming = naming ?? throw new ArgumentNullException(nameof(naming));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        var queueName = _naming.QueueName(Endpoint.Name, "default");
        var dlxName = _naming.DlqExchangeName(Endpoint.Name, "default");

        await _channel.QueueDeclareAsync(
            queue: queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = dlxName
            },
            cancellationToken: cancellationToken);

        await _channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: (ushort)_options.PrefetchCount,
            global: false,
            cancellationToken: cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += OnMessageReceivedAsync;

        _consumerTag = await _channel.BasicConsumeAsync(
            queue: queueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken);

        _logger.LogInformation("Consumer started on queue {Queue} with prefetch={Prefetch}", queueName, _options.PrefetchCount);
    }

    private async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs args)
    {
        var headers = args.BasicProperties?.Headers is null
            ? CorePulse.Primitives.Headers.Empty
            : BuildHeaders(args.BasicProperties.Headers);

        var message = new DeliveredMessage(
            body: args.Body.ToArray(),
            headers: headers,
            tag: new DeliveryTag(args.DeliveryTag.ToString(System.Globalization.CultureInfo.InvariantCulture), (long)args.DeliveryTag),
            endpoint: Endpoint,
            redeliveryCount: args.Redelivered ? 1 : 0);

        await OnMessage.InvokeAsync(message);
    }

    private static CorePulse.Primitives.Headers BuildHeaders(System.Collections.Generic.IDictionary<string, object?> source)
    {
        var builder = new CorePulse.Primitives.HeadersBuilder();
        foreach (var (key, value) in source)
        {
            if (value is byte[] bytes)
                builder.Add(key, System.Text.Encoding.UTF8.GetString(bytes));
            else if (value is string s)
                builder.Add(key, s);
        }
        return builder.Build();
    }

    public async Task AcknowledgeAsync(DeliveryTag tag, CancellationToken cancellationToken = default)
    {
        if (_channel is { IsOpen: true } && tag.Sequence.HasValue)
        {
            var deliveryTag = (ulong)tag.Sequence.Value;
            await _channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken: cancellationToken);
        }
    }

    public async Task NackAsync(DeliveryTag tag, bool requeue, string? reason = null, CancellationToken cancellationToken = default)
    {
        if (_channel is { IsOpen: true } && tag.Sequence.HasValue)
        {
            if (!string.IsNullOrEmpty(reason))
                _logger.LogWarning("Nacking delivery {Tag}: {Reason}", tag.Value, reason);

            var deliveryTag = (ulong)tag.Sequence.Value;
            await _channel.BasicNackAsync(deliveryTag, multiple: false, requeue: requeue, cancellationToken: cancellationToken);
        }
    }

    public Task DeliverOnceAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_consumerTag is not null && _channel is { IsOpen: true })
        {
            try
            {
                await _channel.BasicCancelAsync(_consumerTag, false, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error canceling consumer tag {Tag}", _consumerTag);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        await StopAsync();

        if (_channel is not null)
        {
            try
            {
                await _channel.CloseAsync();
                await _channel.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error disposing consumer channel");
            }
            _channel = null;
        }
    }
}
