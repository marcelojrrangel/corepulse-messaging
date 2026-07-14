using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Diagnostics
{
    public sealed class DefaultMessageEnricher : IMessageEnricher
    {
        public void EnrichPublish<T>(IPublishContext<T> context) where T : Message
        {
            context.SetHeader("x-correlation-id", context.CorrelationId.ToString());
            context.SetHeader("x-message-id", context.MessageId.ToString());
        }

        public void EnrichConsume<T>(IConsumeContext<T> context) where T : Message
        {
            var tenantId = context.Headers.GetOrNull("x-tenant");
            if (tenantId is not null)
            {
                var existing = System.Diagnostics.Activity.Current;
                existing?.SetTag("tenant.id", tenantId);
            }

            var correlationId = context.Headers.GetOrNull("x-correlation-id");
            if (correlationId is not null)
            {
                var existing = System.Diagnostics.Activity.Current;
                existing?.SetTag("messaging.correlation.id", correlationId);
            }
        }
    }
}
