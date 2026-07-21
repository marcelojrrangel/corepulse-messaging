using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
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
    private Channel<DeliveredMessage>? _messageChannel;
    private Task? _processingTask;
    private readonly CancellationTokenSource _stoppingCts = new();
    private int _inflightCount;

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

        // Cria bounded channel interno — capacidade = prefetch, evita OOM em rajadas
        _messageChannel = Channel.CreateBounded<DeliveredMessage>(
            new BoundedChannelOptions(_options.PrefetchCount * 2)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = false,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });

        // Inicia background processing loop
        _processingTask = ProcessMessagesAsync(_stoppingCts.Token);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += OnMessageReceivedAsync;

        _consumerTag = await _channel.BasicConsumeAsync(
            queue: queueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken);

        _logger.LogInformation(
            "Consumer started on queue {Queue} with prefetch={Prefetch}, bounded-capacity={Capacity}",
            queueName, _options.PrefetchCount, _options.PrefetchCount * 2);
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

        // Encaminha para o bounded channel — se estiver completo, aguarda (backpressure)
        if (_messageChannel is not null)
        {
            Interlocked.Increment(ref _inflightCount);
            await _messageChannel.Writer.WriteAsync(message, _stoppingCts.Token);
        }
    }

    private async Task ProcessMessagesAsync(CancellationToken cancellationToken)
    {
        if (_messageChannel is null) return;

        try
        {
            await foreach (var message in _messageChannel.Reader.ReadAllAsync(cancellationToken))
            {
                try
                {
                    await OnMessage.InvokeAsync(message);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Consumer handler threw for message {Tag}", message.Tag.Value);
                }
                finally
                {
                    Interlocked.Decrement(ref _inflightCount);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown normal — drena mensagens restantes
        }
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
        // 1. Para de aceitar novas mensagens do broker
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

        // 2. Completa o bounded channel — sinaliza fim da stream
        if (_messageChannel is not null)
        {
            _messageChannel.Writer.TryComplete();
        }

        // 3. Aguarda o drain das mensagens inflight com timeout (graceful shutdown)
        if (_processingTask is not null)
        {
            var drainTimeout = TimeSpan.FromSeconds(30);
            try
            {
                await _processingTask.WaitAsync(drainTimeout, cancellationToken);
            }
            catch (TimeoutException)
            {
                _logger.LogWarning(
                    "Consumer drain timeout after {Timeout}s — {Inflight} messages still inflight, will be redelivered by broker",
                    drainTimeout.TotalSeconds, Volatile.Read(ref _inflightCount));
            }
        }

        // 4. Nack (requeue=true) das mensagens que ainda estão no channel buffer
        //    (não temos os delivery tags individuais — o broker as redelivera)
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        await _stoppingCts.CancelAsync();
        await StopAsync();
        _stoppingCts.Dispose();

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
