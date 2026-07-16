using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;

namespace CorePulse.Transports.Kafka
{
    public sealed class KafkaTopologyPlanner : ITopologyPlanner
    {
        private readonly KafkaConnectionManager _connectionManager;
        private readonly NamingConvention _naming;
        private readonly KafkaOptions _options;
        private readonly ILogger<KafkaTopologyPlanner> _logger;
        private readonly HashSet<string> _declared = new(StringComparer.Ordinal);

        public KafkaTopologyPlanner(KafkaConnectionManager connectionManager, NamingConvention naming, KafkaOptions options, ILogger<KafkaTopologyPlanner> logger)
        {
            _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
            _naming = naming ?? throw new ArgumentNullException(nameof(naming));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task DeclareEndpointAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
        {
            var topicName = _naming.TopicName(spec.Name);
            if (_declared.Contains(topicName)) return;

            using var admin = _connectionManager.CreateAdminClient();
            try
            {
                await admin.CreateTopicsAsync(new[]
                {
                    new TopicSpecification
                    {
                        Name = topicName,
                        NumPartitions = _options.TopicNumPartitions ?? 1,
                        ReplicationFactor = _options.TopicReplicationFactor ?? 1,
                    }
                }, new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });
                _declared.Add(topicName);
                _logger.LogInformation("Created topic {Topic}", topicName);
            }
            catch (CreateTopicsException ex) when (ex.Results.Any(r => r.Error.Code == ErrorCode.TopicAlreadyExists))
            {
                _declared.Add(topicName);
                _logger.LogDebug("Topic {Topic} already exists", topicName);
            }
        }

        public async Task DeclareDlqAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
        {
            var dlqName = _naming.DlqTopicName(spec.Name);
            if (_declared.Contains(dlqName)) return;

            using var admin = _connectionManager.CreateAdminClient();
            try
            {
                await admin.CreateTopicsAsync(new[]
                {
                    new TopicSpecification
                    {
                        Name = dlqName,
                        NumPartitions = _options.TopicNumPartitions ?? 1,
                        ReplicationFactor = _options.TopicReplicationFactor ?? 1,
                    }
                }, new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });
                _declared.Add(dlqName);
                _logger.LogInformation("Created DLQ topic {Topic}", dlqName);
            }
            catch (CreateTopicsException ex) when (ex.Results.Any(r => r.Error.Code == ErrorCode.TopicAlreadyExists))
            {
                _declared.Add(dlqName);
                _logger.LogDebug("DLQ topic {Topic} already exists", dlqName);
            }
        }

        public async Task DeleteEndpointAsync(EndpointSpec spec, bool includeDlq = true, CancellationToken cancellationToken = default)
        {
            using var admin = _connectionManager.CreateAdminClient();
            var topics = new List<string> { _naming.TopicName(spec.Name) };
            if (includeDlq) topics.Add(_naming.DlqTopicName(spec.Name));

            await admin.DeleteTopicsAsync(topics, new DeleteTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });
            foreach (var t in topics) _declared.Remove(t);
            _logger.LogInformation("Deleted topics: {Topics}", string.Join(", ", topics));
        }
    }
}
