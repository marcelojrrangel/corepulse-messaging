using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CorePulse.Storage.EFCore
{
    public static class OutboxModelConfiguration
    {
        public static ModelBuilder ApplyCorePulseOutbox(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OutboxMessageEntity>(entity =>
            {
                entity.ToTable("cp_outbox_messages");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MessageId)
                    .IsRequired()
                    .HasMaxLength(255);

                entity.Property(e => e.CorrelationId)
                    .HasMaxLength(255);

                entity.Property(e => e.Endpoint)
                    .IsRequired()
                    .HasMaxLength(255);

                entity.Property(e => e.Type)
                    .IsRequired()
                    .HasMaxLength(1024);

                entity.Property(e => e.Payload)
                    .IsRequired();

                entity.Property(e => e.HeadersJson);

                entity.Property(e => e.LastError)
                    .HasMaxLength(4000);

                entity.HasIndex(e => new { e.State, e.DispatchedAt })
                    .HasDatabaseName("ix_outbox_state_dispatched_at");

                entity.HasIndex(e => e.MessageId)
                    .HasDatabaseName("ix_outbox_message_id");

                entity.HasIndex(e => e.CreatedAt)
                    .HasDatabaseName("ix_outbox_created_at");

                entity.HasIndex(e => e.ScheduledFor)
                    .HasDatabaseName("ix_outbox_scheduled_for");
            });

            return modelBuilder;
        }

        public static ModelBuilder ApplyCorePulseInbox(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<InboxMessageEntity>(entity =>
            {
                entity.ToTable("cp_inbox_messages");

                entity.HasKey(e => new { e.MessageId, e.Endpoint, e.ConsumerId });

                entity.Property(e => e.MessageId)
                    .IsRequired()
                    .HasMaxLength(255);

                entity.Property(e => e.Endpoint)
                    .IsRequired()
                    .HasMaxLength(255);

                entity.Property(e => e.ConsumerId)
                    .IsRequired()
                    .HasMaxLength(255)
                    .HasDefaultValue(string.Empty);

                entity.HasIndex(e => e.ReceivedAt)
                    .HasDatabaseName("ix_inbox_received_at");
            });

            return modelBuilder;
        }
    }
}
