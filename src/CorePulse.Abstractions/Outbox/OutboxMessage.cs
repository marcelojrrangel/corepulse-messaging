using System;
using CorePulse.Primitives;

namespace CorePulse.Outbox
{
    public sealed class OutboxMessage
    {
        public Guid Id { get; init; }
        public string MessageId { get; init; }
        public string? CorrelationId { get; init; }
        public string Endpoint { get; init; }
        public string Type { get; init; }
        public byte[] Payload { get; init; }
        public string? HeadersJson { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset? DispatchedAt { get; set; }
        public int DispatchAttempts { get; set; }
        public string? LastError { get; set; }
        public OutboxState State { get; set; }
        public DateTimeOffset? ScheduledFor { get; init; }

        public OutboxMessage(
            Guid id,
            string messageId,
            string endpoint,
            string type,
            byte[] payload,
            DateTimeOffset createdAt,
            string? correlationId = null,
            string? headersJson = null,
            DateTimeOffset? scheduledFor = null)
        {
            Id = id;
            MessageId = messageId ?? throw new ArgumentNullException(nameof(messageId));
            Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            Type = type ?? throw new ArgumentNullException(nameof(type));
            Payload = payload ?? Array.Empty<byte>();
            CreatedAt = createdAt;
            CorrelationId = correlationId;
            HeadersJson = headersJson;
            ScheduledFor = scheduledFor;
            State = OutboxState.Pending;
        }
    }
}
