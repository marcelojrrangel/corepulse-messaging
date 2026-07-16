using System;

namespace CorePulse.Transports.AzureServiceBus
{
    public sealed class NamingConvention
    {
        private readonly string _prefix;

        public NamingConvention(string prefix = "cp")
        {
            _prefix = prefix;
        }

        public string TopicName(string endpoint) => $"{_prefix}.{endpoint}";

        public string QueueName(string endpoint) => $"{_prefix}.{endpoint}";

        public string SubscriptionName(string endpoint, string suffix = "default")
            => $"{_prefix}.{endpoint}.{suffix}";

        public string DlqName(string endpoint) => $"{_prefix}.{endpoint}/$DeadLetterQueue";
    }
}
