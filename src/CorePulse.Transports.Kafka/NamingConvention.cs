using System;

namespace CorePulse.Transports.Kafka
{
    public sealed class NamingConvention
    {
        private readonly string _prefix;

        public NamingConvention(string prefix = "cp")
        {
            _prefix = prefix;
        }

        public string TopicName(string endpoint) => $"{_prefix}.{endpoint}";

        public string DlqTopicName(string endpoint) => $"{_prefix}.{endpoint}.dead";

        public string ConsumerGroup(string endpoint, string suffix = "default")
            => $"{_prefix}.{endpoint}.{suffix}";
    }
}
