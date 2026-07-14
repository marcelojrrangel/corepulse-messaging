using System;

namespace CorePulse.Diagnostics
{
    public sealed class TelemetryOptions
    {
        public bool EnableMessagingSource { get; set; } = true;
        public bool EnableOutboxSource { get; set; } = true;
        public bool EnableInboxSource { get; set; } = true;
        public bool EnableMetrics { get; set; } = true;

        public string? OtlpEndpoint { get; set; }
        public string? PrometheusEndpoint { get; set; }
    }
}
