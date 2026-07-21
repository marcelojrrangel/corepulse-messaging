using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Inbox;
using CorePulse.Pipeline;

namespace CorePulse.Inbox
{
    public sealed class InboxFilter<T> : IConsumeFilter<T> where T : Message
    {
        private readonly IInboxStorage _storage;

        public InboxFilter(IInboxStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            var messageId = context.MessageId.ToString();
            var endpoint = context.Endpoint.Name;

            if (await _storage.AlreadyHandledAsync(messageId, endpoint, cancellationToken: cancellationToken))
            {
                context.Acknowledge();
                return;
            }

            try
            {
                await next.Send(context, next, cancellationToken);
                await _storage.MarkHandledAsync(messageId, endpoint, cancellationToken: cancellationToken);
            }
            catch (Exception) when (!context.IsSettled)
            {
                // Não marcar como handled em falha — permite retry/redelivery.
                // A exception propaga para upstream (DlqFilter, RedeliveryFilter).
                throw;
            }
        }
    }
}
