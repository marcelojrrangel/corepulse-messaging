using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace CorePulse.Diagnostics
{
    public static class CorePulseDiagnostics
    {
        public const string MessagingSourceName = "CorePulse.Messaging";
        public const string OutboxSourceName = "CorePulse.Outbox";
        public const string InboxSourceName = "CorePulse.Inbox";

        public const string MeterName = "CorePulse.Messaging";
        public const string OutboxMeterName = "CorePulse.Outbox";

        public static readonly ActivitySource Messaging = new ActivitySource(MessagingSourceName);
        public static readonly ActivitySource Outbox = new ActivitySource(OutboxSourceName);
        public static readonly ActivitySource Inbox = new ActivitySource(InboxSourceName);

        public static readonly Meter Meter = new Meter(MeterName);
        public static readonly Meter OutboxMeter = new Meter(OutboxMeterName);

        // Counters
        public static readonly Counter<int> ProducedCount = Meter.CreateCounter<int>("messaging.produced.count");
        public static readonly Counter<int> ConsumedCount = Meter.CreateCounter<int>("messaging.consumed.count");
        public static readonly Counter<int> DlqCount = Meter.CreateCounter<int>("messaging.dlq.count");
        public static readonly Counter<int> RetryCount = Meter.CreateCounter<int>("messaging.retry.count");

        // Histograms
        public static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("messaging.duration", unit: "ms");

        // UpDownCounter
        public static readonly UpDownCounter<long> InflightCount = Meter.CreateUpDownCounter<long>("messaging.inflight.count");

        // Outbox
        public static readonly Counter<int> OutboxDeadCount = OutboxMeter.CreateCounter<int>("cp.outbox.dead.count");
        public static readonly UpDownCounter<long> OutboxBacklog = OutboxMeter.CreateUpDownCounter<long>("cp.outbox.backlog");
        public static readonly Histogram<double> OutboxDispatchDuration = OutboxMeter.CreateHistogram<double>("cp.outbox.dispatch.duration", unit: "ms");
    }
}
