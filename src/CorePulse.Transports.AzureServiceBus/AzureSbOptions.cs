using System;

namespace CorePulse.Transports.AzureServiceBus
{
    public sealed class AzureSbOptions
    {
        /// <summary>
        /// Azure Service Bus connection string.
        /// Must be provided via configuration (appsettings.json, environment variable, or Key Vault).
        /// DO NOT hardcode production credentials.
        /// </summary>
        public string ConnectionString { get; set; } = string.Empty;

        /// <summary>Suffix appended to subscription names (default: "default").</summary>
        public string SubscriptionSuffix { get; set; } = "default";

        /// <summary>Max concurrent message processing calls per consumer (default: 10).</summary>
        public int MaxConcurrentCalls { get; set; } = 10;

        /// <summary>Max lock renewal duration for auto-renewal (default: 5 minutes).</summary>
        public TimeSpan MaxAutoLockRenewalDuration { get; set; } = TimeSpan.FromMinutes(5);
    }
}