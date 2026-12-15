using Bookings.Domain;
using Bookings.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bookings.Infrastructure.Persistence.Configurations;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> bookings)
    {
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
    }
}
