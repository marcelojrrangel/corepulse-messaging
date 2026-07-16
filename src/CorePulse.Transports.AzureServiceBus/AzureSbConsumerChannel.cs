using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using CorePulse.Events;
using CorePulse.Primitives;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;

namespace CorePulse.Transports.AzureServiceBus
{
    public sealed class AzureSbConsumerChannel : IConsumerChannel, IAsyncDisposable
    {
        public EndpointSpec Endpoint { get; }
        public AsyncEvent<DeliveredMessage> OnMessage { get; } = new();

        private readonly ServiceBusProcessor _processor;
        private readonly string _topicOrQueueName;
        private readonly ILogger<AzureSbConsumerChannel> _logger;

        public AzureSbConsumerChannel(
            ServiceBusClient client,
            EndpointSpec endpoint,
            NamingConvention naming,
            AzureSbOptions options,
            ILogger<AzureSbConsumerChannel> logger)
        {
            Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _topicOrQueueName = naming.TopicName(endpoint.Name);

            var processorOptions = new ServiceBusProcessorOptions
            {
                MaxConcurrentCalls = options.MaxConcurrentCalls,
                MaxAutoLockRenewalDuration = options.MaxAutoLockRenewalDuration,
                AutoCompleteMessages = false,
            };

            if (endpoint.Kind == EndpointKind.Event)
            {
                var subscription = naming.SubscriptionName(endpoint.Name, options.SubscriptionSuffix);
                _processor = client.CreateProcessor(_topicOrQueueName, subscription, processorOptions);
            }
            else
            {
                _processor = client.CreateProcessor(_topicOrQueueName, processorOptions);
            }

            _processor.ProcessMessageAsync += OnMessageReceivedAsync;
            _processor.ProcessErrorAsync += OnErrorAsync;
        }

        public Task StartAsync(CancellationToken cancellationToken = default)
            => _processor.StartProcessingAsync(cancellationToken);

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.CloseAsync(cancellationToken);
        }

        public async Task AcknowledgeAsync(DeliveryTag tag, CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
        }

        public async Task NackAsync(DeliveryTag tag, bool requeue, string? reason = null, CancellationToken cancellationToken = default)
        {
            if (!requeue)
                _logger.LogWarning("Nacking (DLQ) delivery {Tag}: {Reason}", tag.Value, reason);
            await Task.CompletedTask;
        }

        public Task DeliverOnceAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        private async Task OnMessageReceivedAsync(ProcessMessageEventArgs args)
        {
            var headers = BuildHeaders(args.Message.ApplicationProperties);
            var tag = new DeliveryTag(args.Message.MessageId, sequence: default);

            var delivered = new DeliveredMessage(
                body: args.Message.Body.ToArray(),
                headers: headers,
                tag: tag,
                endpoint: Endpoint);

            await OnMessage.InvokeAsync(delivered);

            var isSettledStr = headers.GetOrNull(HeaderNames.RetryAttempts);
            if (isSettledStr is null)
                await args.CompleteMessageAsync(args.Message);
        }

        private Task OnErrorAsync(ProcessErrorEventArgs args)
        {
            _logger.LogError(args.Exception, "Azure SB consume error on {Path}", args.EntityPath);
            return Task.CompletedTask;
        }

        private static Headers BuildHeaders(System.Collections.Generic.IReadOnlyDictionary<string, object> appProps)
        {
            if (appProps is null || appProps.Count == 0)
                return Headers.Empty;

            var builder = new HeadersBuilder();
            foreach (var (key, value) in appProps)
            {
                if (value is string s)
                    builder.Add(key, s);
            }
            return builder.Build();
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
            await _processor.DisposeAsync();
        }
    }
}
