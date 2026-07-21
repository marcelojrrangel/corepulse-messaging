using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;

namespace CorePulse.Transports.AzureServiceBus
{
    public sealed class AzureSbProducer : IProducer, IAsyncDisposable
    {
        private readonly ServiceBusClient _client;
        private readonly ISerializer _serializer;
        private readonly NamingConvention _naming;
        private readonly ILogger<AzureSbProducer> _logger;

        public AzureSbProducer(ServiceBusClient client, ISerializer serializer, NamingConvention naming, ILogger<AzureSbProducer> logger)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _naming = naming ?? throw new ArgumentNullException(nameof(naming));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken cancellationToken)
            where TEvent : Message, IEvent
        {
            var topicName = _naming.TopicName(context.Destination.Name);
            await using var sender = _client.CreateSender(topicName);
            var body = _serializer.Serialize(context.Message);
            var sbMessage = new ServiceBusMessage(body)
            {
                MessageId = context.MessageId.ToString(),
                CorrelationId = context.CorrelationId.ToString(),
                Subject = typeof(TEvent).FullName,
            };
            AddHeaders(sbMessage, context.Headers);

            await sender.SendMessageAsync(sbMessage, cancellationToken);
            return new DeliveryReceipt(new DeliveryTag(sbMessage.MessageId), confirmed: true);
        }

        public async Task<DeliveryReceipt> PublishRawAsync(Type messageType, byte[] payload, CorePulse.Primitives.Headers headers, EndpointSpec destination, CancellationToken cancellationToken)
        {
            var topicName = _naming.TopicName(destination.Name);
            await using var sender = _client.CreateSender(topicName);
            var sbMessage = new ServiceBusMessage(payload)
            {
                MessageId = Guid.NewGuid().ToString(),
                Subject = messageType.FullName,
            };
            await sender.SendMessageAsync(sbMessage, cancellationToken);
            return new DeliveryReceipt(new DeliveryTag(sbMessage.MessageId), confirmed: true);
        }

        public async Task<DeliveryReceipt> SendAsync<TCommand>(ISendContext<TCommand> context, CancellationToken cancellationToken)
            where TCommand : Message, ICommand
        {
            var queueName = _naming.QueueName(context.Destination.Name);
            await using var sender = _client.CreateSender(queueName);
            var body = _serializer.Serialize(context.Message);
            var sbMessage = new ServiceBusMessage(body)
            {
                MessageId = context.MessageId.ToString(),
                CorrelationId = context.CorrelationId.ToString(),
                Subject = typeof(TCommand).FullName,
            };
            AddHeaders(sbMessage, context.Headers);

            await sender.SendMessageAsync(sbMessage, cancellationToken);
            return new DeliveryReceipt(new DeliveryTag(sbMessage.MessageId), confirmed: true);
        }

        private static void AddHeaders(ServiceBusMessage sbMessage, Headers headers)
        {
            if (headers is null) return;
            foreach (var key in headers.Keys)
            {
                var val = headers.GetOrNull(key);
                if (val is not null)
                    sbMessage.ApplicationProperties[key] = val;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Task.CompletedTask;
        }
    }
}
