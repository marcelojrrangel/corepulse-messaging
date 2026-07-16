using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus.Administration;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;

namespace CorePulse.Transports.AzureServiceBus
{
    public sealed class AzureSbTopologyPlanner : ITopologyPlanner
    {
        private readonly ServiceBusAdministrationClient _admin;
        private readonly NamingConvention _naming;
        private readonly AzureSbOptions _options;
        private readonly ILogger<AzureSbTopologyPlanner> _logger;

        public AzureSbTopologyPlanner(ServiceBusAdministrationClient admin, NamingConvention naming, AzureSbOptions options, ILogger<AzureSbTopologyPlanner> logger)
        {
            _admin = admin ?? throw new ArgumentNullException(nameof(admin));
            _naming = naming ?? throw new ArgumentNullException(nameof(naming));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task DeclareEndpointAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
        {
            if (spec.Kind == EndpointKind.Event)
            {
                var topicName = _naming.TopicName(spec.Name);
                try
                {
                    await _admin.CreateTopicAsync(topicName, cancellationToken);
                    _logger.LogInformation("Created topic {Topic}", topicName);
                }
                catch (Azure.Messaging.ServiceBus.ServiceBusException ex) when (ex.Reason == Azure.Messaging.ServiceBus.ServiceBusFailureReason.MessagingEntityAlreadyExists)
                {
                    _logger.LogDebug("Topic {Topic} already exists", topicName);
                }

                var subscriptionName = _naming.SubscriptionName(spec.Name, _options.SubscriptionSuffix);
                try
                {
                    await _admin.CreateSubscriptionAsync(topicName, subscriptionName, cancellationToken);
                    _logger.LogInformation("Created subscription {Sub} on topic {Topic}", subscriptionName, topicName);
                }
                catch (Azure.Messaging.ServiceBus.ServiceBusException ex) when (ex.Reason == Azure.Messaging.ServiceBus.ServiceBusFailureReason.MessagingEntityAlreadyExists) { }
            }
            else
            {
                var queueName = _naming.QueueName(spec.Name);
                try
                {
                    await _admin.CreateQueueAsync(queueName, cancellationToken);
                    _logger.LogInformation("Created queue {Queue}", queueName);
                }
                catch (Azure.Messaging.ServiceBus.ServiceBusException ex) when (ex.Reason == Azure.Messaging.ServiceBus.ServiceBusFailureReason.MessagingEntityAlreadyExists) { }
            }
        }

        public async Task DeclareDlqAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
        {
            // Azure SB has built-in DLQ — no explicit creation needed.
            await Task.CompletedTask;
        }

        public async Task DeleteEndpointAsync(EndpointSpec spec, bool includeDlq = true, CancellationToken cancellationToken = default)
        {
            if (spec.Kind == EndpointKind.Event)
            {
                var topicName = _naming.TopicName(spec.Name);
                await _admin.DeleteTopicAsync(topicName, cancellationToken);
                _logger.LogInformation("Deleted topic {Topic}", topicName);
            }
            else
            {
                var queueName = _naming.QueueName(spec.Name);
                await _admin.DeleteQueueAsync(queueName, cancellationToken);
                _logger.LogInformation("Deleted queue {Queue}", queueName);
            }
        }
    }
}
