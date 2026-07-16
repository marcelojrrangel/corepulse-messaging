using System;

namespace CorePulse.Transports.Kafka
{
    public sealed class KafkaOptions
    {
        public string BootstrapServers { get; set; } = "localhost:9092";
        public string ConsumerGroupId { get; set; } = "corepulse-consumer";
        public bool EnableIdempotence { get; set; } = true;
        public int Acks { get; set; } = -1;
        public int MessageTimeoutMs { get; set; } = 5000;
        public int StatisticsIntervalMs { get; set; } = 5000;
        public int MaxPollIntervalMs { get; set; } = 300000;
        public int SessionTimeoutMs { get; set; } = 45000;
        public bool EnableAutoCommit { get; set; }
        public int AutoOffsetReset { get; set; } = 1;
        public int? TopicNumPartitions { get; set; }
        public short? TopicReplicationFactor { get; set; }
    }
}
