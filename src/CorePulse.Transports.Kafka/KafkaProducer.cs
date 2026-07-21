using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Serialization;
using CorePulse.Transports;
using Microsoft.Extensions.Logging;
using CKafkaHeaders = Confluent.Kafka.Headers;

namespace CorePulse.Transports.Kafka
{
    public sealed class KafkaProducer : IProducer, IDisposable
    {
        private readonly IProducer<Null, byte[]> _producer;
        private readonly ISerializer _serializer;
        private readonly NamingConvention _naming;
        private readonly ILogger<KafkaProducer> _logger;

        public KafkaProducer(KafkaConnectionManager connectionManager, ISerializer serializer, NamingConvention naming, ILogger<KafkaProducer> logger)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _naming = naming ?? throw new ArgumentNullException(nameof(naming));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            var config = connectionManager.CreateProducerConfig();
            _producer = new ProducerBuilder<Null, byte[]>(config).Build();
        }

        public async Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken cancellationToken)
            where TEvent : Message, IEvent
        {
            var topic = _naming.TopicName(context.Destination.Name);
            var body = _serializer.Serialize(context.Message);
            var kafkaHeaders = ToKafkaHeaders(context.Headers);

            var result = await _producer.ProduceAsync(topic, new Message<Null, byte[]>
            {
                Value = body,
                Headers = kafkaHeaders
            }, cancellationToken);

            var tag = new DeliveryTag($"{result.Topic}:{result.Partition.Value}:{result.Offset.Value}");
            return new DeliveryReceipt(tag, confirmed: true);
        }

        public async Task<DeliveryReceipt> PublishRawAsync(Type messageType, byte[] payload, CorePulse.Primitives.Headers headers, EndpointSpec destination, CancellationToken cancellationToken)
        {
            var topic = _naming.TopicName(destination.Name);
            var result = await _producer.ProduceAsync(topic, new Confluent.Kafka.Message<Null, byte[]>
            {
                Value = payload,
                Headers = new Confluent.Kafka.Headers()
            }, cancellationToken);
            return new DeliveryReceipt(new DeliveryTag($"{topic}:{result.Partition.Value}:{result.Offset.Value}"), confirmed: true);
        }

        public async Task<DeliveryReceipt> SendAsync<TCommand>(ISendContext<TCommand> context, CancellationToken cancellationToken)
            where TCommand : Message, ICommand
        {
            var topic = _naming.TopicName(context.Destination.Name);
            var body = _serializer.Serialize(context.Message);
            var kafkaHeaders = ToKafkaHeaders(context.Headers);

            var result = await _producer.ProduceAsync(topic, new Message<Null, byte[]>
            {
                Value = body,
                Headers = kafkaHeaders
            }, cancellationToken);

            var tag = new DeliveryTag($"{result.Topic}:{result.Partition.Value}:{result.Offset.Value}");
            return new DeliveryReceipt(tag, confirmed: true);
        }

        private static CKafkaHeaders ToKafkaHeaders(CorePulse.Primitives.Headers headers)
        {
            var kafkaHeaders = new CKafkaHeaders();
            if (headers is not null)
            {
                foreach (var key in headers.Keys)
                {
                    var val = headers.GetOrNull(key);
                    if (val is not null)
                        kafkaHeaders.Add(key, Encoding.UTF8.GetBytes(val));
                }
            }
            return kafkaHeaders;
        }

        public void Dispose()
        {
            _producer?.Dispose();
        }
    }
}
