using System;

namespace CorePulse.Transports.AzureServiceBus
{
    public sealed class AzureSbOptions
    {
        public string ConnectionString { get; set; } = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
        public string SubscriptionSuffix { get; set; } = "default";
        public int MaxConcurrentCalls { get; set; } = 10;
        public TimeSpan MaxAutoLockRenewalDuration { get; set; } = TimeSpan.FromMinutes(5);
    }
}
