using CorePulse.Outbox;
using CorePulse.Inbox;
using Microsoft.EntityFrameworkCore;

namespace CorePulse.Storage.EFCore
{
    public class CorePulseDbContext : DbContext
    {
        public CorePulseDbContext(DbContextOptions<CorePulseDbContext> options) : base(options) { }

        public DbSet<OutboxMessageEntity> OutboxMessages => Set<OutboxMessageEntity>();
        public DbSet<InboxMessageEntity> InboxMessages => Set<InboxMessageEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyCorePulseOutbox();
            modelBuilder.ApplyCorePulseInbox();
        }
    }

    public class OutboxMessageEntity
    {
        public Guid Id { get; set; }
        public string MessageId { get; set; } = string.Empty;
        public string? CorrelationId { get; set; }
        public string Endpoint { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public byte[] Payload { get; set; } = Array.Empty<byte>();
        public string? HeadersJson { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? DispatchedAt { get; set; }
        public int DispatchAttempts { get; set; }
        public string? LastError { get; set; }
        public int State { get; set; }
        public DateTimeOffset? ScheduledFor { get; set; }

        public OutboxMessage ToOutboxMessage() => new OutboxMessage(
            Id, MessageId, Endpoint, Type, Payload, CreatedAt,
            CorrelationId, HeadersJson, ScheduledFor)
        {
            DispatchedAt = DispatchedAt,
            DispatchAttempts = DispatchAttempts,
            LastError = LastError,
            State = (OutboxState)State
        };

        public static OutboxMessageEntity FromOutboxMessage(OutboxMessage msg) => new OutboxMessageEntity
        {
            Id = msg.Id,
            MessageId = msg.MessageId,
            CorrelationId = msg.CorrelationId,
            Endpoint = msg.Endpoint,
            Type = msg.Type,
            Payload = msg.Payload,
            HeadersJson = msg.HeadersJson,
            CreatedAt = msg.CreatedAt,
            DispatchedAt = msg.DispatchedAt,
            DispatchAttempts = msg.DispatchAttempts,
            LastError = msg.LastError,
            State = (int)msg.State,
            ScheduledFor = msg.ScheduledFor
        };
    }

    public class InboxMessageEntity
    {
        public string MessageId { get; set; } = string.Empty;
        public string Endpoint { get; set; } = string.Empty;
        public string ConsumerId { get; set; } = string.Empty;
        public DateTimeOffset ReceivedAt { get; set; }
        public DateTimeOffset? ProcessedAt { get; set; }
        public int State { get; set; }
    }
}
