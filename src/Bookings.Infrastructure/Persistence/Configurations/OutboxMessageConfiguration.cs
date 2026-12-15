using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bookings.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> outbox)
    {
        outbox.ToTable("outbox_messages");
        outbox.HasKey(x => x.EventId);
        outbox.Property(x => x.EventId).HasColumnName("event_id").ValueGeneratedNever();
        outbox.Property(x => x.BookingId).HasColumnName("booking_id");
        outbox.Property(x => x.RoutingKey).HasColumnName("routing_key");
        outbox.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb");
        outbox.Property(x => x.CorrelationId).HasColumnName("correlation_id");
        outbox.Property(x => x.TraceParent).HasColumnName("trace_parent");
        outbox.Property(x => x.TraceState).HasColumnName("trace_state");
        outbox.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        outbox.Property(x => x.ProcessedAtUtc).HasColumnName("processed_at_utc");
        outbox.HasIndex(x => new { x.OccurredAtUtc, x.EventId }).HasFilter("processed_at_utc IS NULL");
    }
}
