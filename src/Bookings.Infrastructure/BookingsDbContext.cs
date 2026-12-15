using Bookings.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Infrastructure;

public sealed class BookingsDbContext(DbContextOptions<BookingsDbContext> options) : DbContext(options)
{
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var bookings = model.Entity<Booking>();
        bookings.ToTable("bookings");
        bookings.Ignore(x => x.DomainEvents);
        bookings.HasKey(x => x.Id);
        bookings.Property(x => x.Id).HasColumnName("id").HasConversion(x => x.Value, x => new BookingId(x))
            .ValueGeneratedNever();
        bookings.Property(x => x.ResourceId).HasColumnName("resource_id").HasConversion(x => x.Value, x => new ResourceId(x));
        bookings.Property(x => x.Status).HasColumnName("status").HasConversion<string>();
        bookings.Property(x => x.CreatedAt).HasColumnName("created_at");
        bookings.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        bookings.Property(x => x.CancelledAt).HasColumnName("cancelled_at");
        bookings.ComplexProperty(x => x.Range, range =>
        {
            range.Property(x => x.Start).HasColumnName("start_at");
            range.Property(x => x.End).HasColumnName("end_at");
        });
        bookings.ComplexProperty(x => x.Customer, customer =>
        {
            customer.Property(x => x.Name).HasColumnName("customer_name").HasMaxLength(Customer.MaxNameLength);
            customer.Property(x => x.Email).HasColumnName("customer_email").HasConversion(x => x.Value, x => new Email(x));
        });
        bookings.HasIndex(x => x.ResourceId);

        var outbox = model.Entity<OutboxMessage>();
        outbox.ToTable("outbox_messages");
        outbox.HasKey(x => x.EventId);
        outbox.Property(x => x.EventId).HasColumnName("event_id").ValueGeneratedNever();
        outbox.Property(x => x.BookingId).HasColumnName("booking_id");
        outbox.Property(x => x.RoutingKey).HasColumnName("routing_key");
        outbox.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb");
        outbox.Property(x => x.CorrelationId).HasColumnName("correlation_id");
        outbox.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        outbox.Property(x => x.ProcessedAtUtc).HasColumnName("processed_at_utc");
        outbox.HasIndex(x => new { x.OccurredAtUtc, x.EventId }).HasFilter("processed_at_utc IS NULL");
    }
}
