using System;

namespace CorePulse.Inbox
{
    public sealed class InboxMessage
    {
        public string MessageId { get; init; }
        public string Endpoint { get; init; }
        public string? ConsumerId { get; init; }
        public DateTimeOffset ReceivedAt { get; init; }
        public DateTimeOffset? ProcessedAt { get; set; }
        public InboxState State { get; set; }

        public InboxMessage(string messageId, string endpoint, DateTimeOffset receivedAt)
        {
            MessageId = messageId ?? throw new ArgumentNullException(nameof(messageId));
            Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            ReceivedAt = receivedAt;
            State = InboxState.Received;
        }
    }
}
